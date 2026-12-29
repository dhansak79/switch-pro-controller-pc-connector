from contextlib import redirect_stdout
import io
import unittest

from scripts import verify_mutation_report as mutation


def report_with(statuses):
    return {"files": {f"src/{project}/Example.cs": {"mutants": [{"status": status} for status in statuses]}
                      for project in mutation.PROJECTS}}


class MutationReportTests(unittest.TestCase):
    def verify(self, report):
        with redirect_stdout(io.StringIO()):
            mutation.verify(report)

    def test_all_three_projects_at_one_hundred_percent(self):
        self.verify(report_with(["Killed", "Timeout", "CompileError", "Ignored"]))

    def test_undetected_or_incomplete_results_block(self):
        for status in ("Survived", "NoCoverage", "Pending", "RuntimeError", "unexpected"):
            with self.subTest(status=status), self.assertRaises(ValueError):
                self.verify(report_with(["Killed", status]))

    def test_no_valid_mutants_cannot_pass(self):
        for statuses in ([], ["Ignored"], ["CompileError"], ["Ignored", "CompileError"]):
            with self.subTest(statuses=statuses), self.assertRaises(ValueError):
                self.verify(report_with(statuses))

    def test_missing_project_cannot_be_hidden_by_an_aggregate_score(self):
        report = report_with(["Killed"])
        del report["files"]["src/ProConReconnect.Windows/Example.cs"]
        with self.assertRaises(ValueError):
            self.verify(report)

    def test_empty_report_does_not_pass(self):
        with self.assertRaises(ValueError):
            self.verify({"files": {}})

    def test_windows_source_paths_are_recognized(self):
        self.assertEqual("ProConReconnect.Core", mutation.project_for(r"C:\repo\src\ProConReconnect.Core\Example.cs"))

    def test_unexpected_source_cannot_pass(self):
        with self.assertRaises(ValueError):
            self.verify({"files": {"unrelated/Example.cs": {"mutants": [{"status": "Killed"}]}}})


if __name__ == "__main__":
    unittest.main()
