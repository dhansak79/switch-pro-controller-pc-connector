"""Reject incomplete Stryker results or a mutation score below 100% in any project."""

from collections import Counter
import json
from pathlib import Path
import sys


PROJECTS = ("ProConReconnect.Core", "ProConReconnect.Windows", "ProConReconnect.Cli")
DETECTED = frozenset(("Killed", "Timeout"))
UNSCORABLE = frozenset(("CompileError", "Ignored"))


def project_for(path):
    components = path.replace("\\", "/").split("/")
    return next((project for project in PROJECTS if project in components), None)


def source_results(report):
    files = report.get("files")
    if not isinstance(files, dict) or not files:
        raise ValueError("Stryker produced no source-file results.")
    return files


def count_mutants(report):
    files = source_results(report)
    counts = {project: Counter() for project in PROJECTS}
    for path, result in files.items():
        project = project_for(path)
        if project is None:
            raise ValueError(f"Unexpected mutation report source: {path}")
        counts[project].update(mutant["status"] for mutant in result["mutants"])
    return counts


def passing_project(counts):
    detected = sum(counts[status] for status in DETECTED)
    unexpected = set(counts) - DETECTED - UNSCORABLE
    return detected > 0 and not unexpected


def verify(report):
    counts = count_mutants(report)
    for project, statuses in counts.items():
        print(f"{project}: {dict(statuses)}")
    failed = [project for project, statuses in counts.items() if not passing_project(statuses)]
    if failed:
        raise ValueError("A nonempty 100% mutation score is required for: " + ", ".join(failed))
    print("Verified 100% mutation score in all three C# projects.")


def main(directory):
    try:
        reports = list(Path(directory).rglob("mutation-report.json"))
        if len(reports) != 1:
            raise ValueError("Expected exactly one fresh, complete solution mutation report.")
        verify(json.loads(reports[0].read_text(encoding="utf-8")))
        return 0
    except (ValueError, OSError, KeyError, TypeError) as error:
        print(f"Mutation gate blocked the commit: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
