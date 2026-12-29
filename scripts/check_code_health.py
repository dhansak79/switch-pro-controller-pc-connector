"""Require CodeScene Code Health 10.0 for all scorable files in the Git index."""

import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


try:
    from .code_health_scores import GateError, MINIMUM, parse_score
except ImportError:  # Direct invocation from Git.
    from code_health_scores import GateError, MINIMUM, parse_score
# From cs 1.0.68: cs docs file-name. Non-source files have no Code Health score.
EXTENSIONS = frozenset("""
    .cls .tgr .trigger .brs .bs .c .h .cs .cc .cpp .ipp .cxx .hh .hpp .hxx
    .clj .cljs .cljc .dart .ex .exs .erl .go .groovy .sj .java .js .mjs .kt
    .m .mm .php .pl .pm .ps1 .psm1 .psd1 .py .pyi .efx .emx .jsx .tsx .rb
    .rs .scala .swift .tcl .ts .vb .vue
""".split())

REFACTOR_GUIDANCE = """Agent refactoring instructions:
1. Use CodeScene MCP code_health_review with the absolute file_path of each
   file scoring below 10.0 to get code smell findings and refactoring guidance.
2. Refactor the findings and rerun the MCP review until every scored file is 10.0.
3. Run the relevant tests, stage the corrected files, and retry the commit.
Keep the 10.0 minimum; do not disable rules or suppress findings to pass the gate.
"""


def run(command, *, cwd, env=None, content=None):
    try:
        result = subprocess.run(command, cwd=cwd, env=env, input=content,
                                capture_output=True, timeout=120, check=False)
    except (OSError, subprocess.TimeoutExpired) as error:
        raise GateError(f"Could not run {command[0]}: {error}") from error
    if result.returncode:
        detail = result.stderr.decode("utf-8", errors="replace").strip()
        raise GateError(f"{command[0]} exited {result.returncode}. {detail}")
    return result.stdout


def git(repository, *arguments):
    return run(["git", "-c", f"safe.directory={repository}", *arguments], cwd=repository)


def find_cli(repository):
    override = os.environ.get("CS_CLI")
    candidate = override or shutil.which("cs")
    if candidate:
        return str(Path(candidate).resolve())
    local = repository / ".tools" / "codescene" / "cs.exe"
    if local.is_file():
        return str(local)
    raise GateError("CodeScene CLI is missing. Install cs or set CS_CLI to its executable path.")


def review_file(cli, path, snapshot, environment):
    output = run([cli, "review", "--output-format", "json", "--file-name", path],
                 cwd=snapshot, env=environment, content=(snapshot / path).read_bytes())
    return parse_score(output)


def source_paths(repository):
    entries = git(repository, "ls-files", "--stage", "-z").split(b"\0")
    paths = []
    for entry in filter(None, entries):
        metadata, encoded_path = entry.split(b"\t", 1)
        mode, _, stage = metadata.split()
        path = encoded_path.decode("utf-8")
        if stage != b"0":
            raise GateError("Unmerged files remain in the index.")
        if Path(path).suffix.lower() not in EXTENSIONS:
            continue
        if mode not in (b"100644", b"100755"):
            raise GateError(f"Cannot score a non-regular source file: {path}")
        paths.append(path)
    return paths


def snapshot_environment():
    # A temporary Git repository must not inherit the real hook's index/worktree.
    environment = {key: value for key, value in os.environ.items()
                   if not key.startswith("GIT_")}
    environment["CS_DISABLE_VERSION_CHECK"] = "1"
    return environment


def evaluate(cli, paths, snapshot, reviewer=review_file):
    failed = False
    scored = 0
    environment = snapshot_environment()
    for path in paths:
        score = reviewer(cli, path, snapshot, environment)
        if score is None:
            print(f"CodeScene: {path}: no scorable code")
            continue
        scored += 1
        print(f"CodeScene: {path}: {score}")
        if score < MINIMUM:
            failed = True
    if failed:
        print("Commit blocked: every scored file must have Code Health 10.0.", file=sys.stderr)
        print(REFACTOR_GUIDANCE, file=sys.stderr)
        return 1
    print(f"CodeScene gate passed: {scored} scored file(s), minimum 10.0.")
    return 0


def check(repository):
    paths = source_paths(repository)
    if not paths:
        print("CodeScene: no supported source files in the proposed commit.")
        return 0
    cli = find_cli(repository)
    scratch = repository / ".tools"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="code-health-index-", dir=scratch) as directory:
        snapshot = Path(directory).resolve()
        if snapshot.parent != scratch.resolve():
            raise GateError("Temporary index snapshot is outside the expected directory.")
        # Export the entire index, including staged CodeScene rules. Working-tree
        # fixes and unstaged rule changes cannot hide unhealthy staged content.
        git(repository, "checkout-index", "--all", f"--prefix={snapshot.as_posix()}/")
        run(["git", "init", "--quiet", str(snapshot)], cwd=snapshot, env=snapshot_environment())
        return evaluate(cli, paths, snapshot)


def main():
    try:
        repository = Path(__file__).resolve().parent.parent
        return check(repository)
    except (GateError, OSError, UnicodeError) as error:
        print(f"CodeScene gate blocked the commit: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
