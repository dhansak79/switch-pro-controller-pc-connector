"""Run CodeScene, unit coverage and Stryker against the complete staged snapshot."""

import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

try:
    from . import check_code_health as health
except ImportError:
    import check_code_health as health


def run_quality(snapshot, repository):
    shell = shutil.which("pwsh") or shutil.which("powershell")
    if not shell:
        raise health.GateError("PowerShell is required for unit coverage and Stryker.")
    reports = repository / ".artifacts" / "pre-commit" / snapshot.name
    command = [shell, "-NoProfile", "-NonInteractive", "-File", str(snapshot / "scripts/quality.ps1"),
               "-ToolRoot", str(repository / ".tools"), "-ReportDirectory", str(reports)]
    try:
        result = subprocess.run(command, cwd=snapshot, env=health.snapshot_environment(),
                                timeout=3600, check=False)
    except (OSError, subprocess.TimeoutExpired) as error:
        raise health.GateError(f"Unit coverage or mutation testing did not complete: {error}") from error
    return result.returncode


def check(repository):
    paths = health.source_paths(repository)
    if not paths:
        print("No supported source files in the proposed commit.")
        return 0
    cli = health.find_cli(repository)
    scratch = repository / ".tools"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="pre-commit-index-", dir=scratch) as directory:
        snapshot = Path(directory).resolve()
        if snapshot.parent != scratch.resolve():
            raise health.GateError("Staged snapshot is outside the expected directory.")
        health.git(repository, "checkout-index", "--all", f"--prefix={snapshot.as_posix()}/")
        health.run(["git", "init", "--quiet", str(snapshot)], cwd=snapshot, env=health.snapshot_environment())
        code_health_result = health.evaluate(cli, paths, snapshot)
        if code_health_result:
            return code_health_result
        return run_quality(snapshot, repository)


def main():
    try:
        return check(Path(__file__).resolve().parent.parent)
    except (health.GateError, OSError, UnicodeError) as error:
        print(f"Pre-commit quality gate blocked the commit: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
