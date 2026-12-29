"""Exercise the quality gate without contacting CodeScene or changing the real index."""

from contextlib import redirect_stdout, redirect_stderr
from decimal import Decimal
import io
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from scripts import check_code_health as gate


class ScoreTests(unittest.TestCase):
    def test_perfect_numeric_score(self):
        self.assertEqual(Decimal("10.0"), gate.parse_score(b'{"score":10.0,"review":[]}'))

    def test_single_file_array(self):
        self.assertEqual(Decimal("9.99"), gate.parse_score(b'[{"score":9.99}]'))

    def test_explicit_unscorable_result(self):
        self.assertIsNone(gate.parse_score(b'{"score":null,"review":[]}'))

    def test_invalid_results_fail_closed(self):
        for report in (b"", b"not JSON", b"[]", b"{}", b'{"score":"10.0"}',
                       b'{"score":true}', b'{"score":NaN}', b'{"score":Infinity}',
                       b'{"score":11}', b'{"score":0}', b'[{"score":10},{"score":10}]'):
            with self.subTest(report=report), self.assertRaises(gate.GateError):
                gate.parse_score(report)

    def test_no_rounding_up_to_ten(self):
        self.assertLess(gate.parse_score(b'{"score":9.999999999999999999}'), gate.MINIMUM)


class EvaluationTests(unittest.TestCase):
    def evaluate(self, scores):
        with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
            return gate.evaluate("unused", list(scores), Path.cwd(),
                                 reviewer=lambda _, path, *__: scores[path])

    def test_all_files_must_pass(self):
        self.assertEqual(1, self.evaluate({"unchanged.cs": Decimal("9.9"), "new.cs": Decimal(10)}))

    def test_failure_directs_agent_to_mcp_refactoring_guidance(self):
        output, errors = io.StringIO(), io.StringIO()
        with redirect_stdout(output), redirect_stderr(errors):
            result = gate.evaluate("unused", ["unhealthy.cs"], Path.cwd(),
                                   reviewer=lambda *_: Decimal("9.9"))
        self.assertEqual(1, result)
        self.assertIn("unhealthy.cs: 9.9", output.getvalue())
        self.assertIn("CodeScene MCP code_health_review", errors.getvalue())
        self.assertIn("absolute file_path", errors.getvalue())
        self.assertIn("stage the corrected files", errors.getvalue())
        self.assertIn("do not disable rules or suppress findings", errors.getvalue())

    def test_perfect_and_unscorable_files_pass(self):
        self.assertEqual(0, self.evaluate({"source.cs": Decimal(10), "interface.cs": None}))

    def test_cli_failure_is_not_a_passing_score(self):
        result = subprocess.CompletedProcess([], 1, b'{"score":10}', b"authentication required")
        with patch.object(subprocess, "run", return_value=result), self.assertRaises(gate.GateError):
            gate.run(["cs"], cwd=Path.cwd())

    def test_cli_timeout_blocks(self):
        with patch.object(subprocess, "run", side_effect=subprocess.TimeoutExpired("cs", 120)):
            with self.assertRaises(gate.GateError):
                gate.run(["cs"], cwd=Path.cwd())

    def test_missing_cli_blocks(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            self.assertEqual(root.parent, Path(tempfile.gettempdir()).resolve())
            with patch.dict(os.environ, {"CS_CLI": ""}), patch.object(gate.shutil, "which", return_value=None):
                with self.assertRaises(gate.GateError):
                    gate.find_cli(root)


class StagedSnapshotTests(unittest.TestCase):
    def test_worktree_cannot_hide_staged_code_or_rules(self):
        scratch = Path(__file__).resolve().parents[2] / ".tools"
        scratch.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="hook-test-", dir=scratch) as directory:
            repository = Path(directory).resolve()
            self.assertEqual(scratch.resolve(), repository.parent)
            gate.run(["git", "init", "--quiet", str(repository)], cwd=repository)
            self.write(repository, "source with spaces.cs", "staged unhealthy source")
            self.write(repository, ".codescene/code-health-rules.json", "staged rules")
            self.write(repository, "unchanged.py", "unchanged source")
            gate.git(repository, "add", ".")
            self.write(repository, "source with spaces.cs", "unstaged healthy source")
            self.write(repository, ".codescene/code-health-rules.json", "unstaged weakened rules")
            self.write(repository, "untracked.cs", "not part of the commit")

            def inspect_snapshot(_, paths, snapshot):
                self.assertEqual(["source with spaces.cs", "unchanged.py"], paths)
                self.assertEqual("staged unhealthy source", (snapshot / paths[0]).read_text())
                self.assertEqual("staged rules", (snapshot / ".codescene/code-health-rules.json").read_text())
                self.assertFalse((snapshot / "untracked.cs").exists())
                environment = gate.snapshot_environment()
                actual_root = gate.run(["git", "rev-parse", "--show-toplevel"], cwd=snapshot, env=environment)
                self.assertEqual(snapshot, Path(actual_root.decode().strip()).resolve())
                return 1

            with patch.object(gate, "find_cli", return_value="unused"):
                with patch.object(gate, "evaluate", side_effect=inspect_snapshot):
                    self.assertEqual(1, gate.check(repository))

    @staticmethod
    def write(repository, name, content):
        path = repository / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")


if __name__ == "__main__":
    unittest.main()
