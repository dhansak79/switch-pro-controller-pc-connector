import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from scripts import pre_commit


class QualityInvocationTests(unittest.TestCase):
    def test_test_or_mutation_failure_blocks(self):
        result = subprocess.CompletedProcess([], 1)
        with patch.object(pre_commit.shutil, "which", return_value="powershell"):
            with patch.object(pre_commit.subprocess, "run", return_value=result):
                self.assertEqual(1, pre_commit.run_quality(Path("snapshot"), Path("repository")))

    def test_missing_powershell_blocks(self):
        with patch.object(pre_commit.shutil, "which", return_value=None):
            with self.assertRaises(pre_commit.health.GateError):
                pre_commit.run_quality(Path("snapshot"), Path("repository"))

    def test_reports_survive_the_disposable_snapshot(self):
        result = subprocess.CompletedProcess([], 0)
        with patch.object(pre_commit.shutil, "which", return_value="powershell"):
            with patch.object(pre_commit.subprocess, "run", return_value=result) as run:
                self.assertEqual(0, pre_commit.run_quality(Path("temporary/snapshot"), Path("repository")))
        command = run.call_args.args[0]
        self.assertIn(str(Path("repository/.artifacts/pre-commit/snapshot")), command)
        self.assertEqual(Path("temporary/snapshot"), run.call_args.kwargs["cwd"])

    def test_quality_process_does_not_inherit_the_real_git_index(self):
        with patch.dict(os.environ, {"GIT_INDEX_FILE": "private-index"}):
            environment = pre_commit.health.snapshot_environment()
        self.assertNotIn("GIT_INDEX_FILE", environment)


class StagedPipelineTests(unittest.TestCase):
    def test_quality_checks_use_staged_test_configuration(self):
        scratch = Path(__file__).resolve().parents[2] / ".tools"
        with tempfile.TemporaryDirectory(prefix="pipeline-test-", dir=scratch) as directory:
            repository = Path(directory).resolve()
            self.assertEqual(scratch.resolve(), repository.parent)
            self.prepare(repository)
            (repository / "stryker-config.json").write_text("unstaged weakened threshold")

            def inspect(snapshot, original):
                self.assertEqual(repository, original)
                self.assertEqual("staged strict threshold", (snapshot / "stryker-config.json").read_text())
                return 1

            with patch.object(pre_commit.health, "find_cli", return_value="unused"):
                with patch.object(pre_commit.health, "evaluate", return_value=0):
                    with patch.object(pre_commit, "run_quality", side_effect=inspect):
                        self.assertEqual(1, pre_commit.check(repository))

    @staticmethod
    def prepare(repository):
        pre_commit.health.run(["git", "init", "--quiet", str(repository)], cwd=repository)
        (repository / "example.cs").write_text("source")
        (repository / "stryker-config.json").write_text("staged strict threshold")
        pre_commit.health.git(repository, "add", ".")


if __name__ == "__main__":
    unittest.main()
