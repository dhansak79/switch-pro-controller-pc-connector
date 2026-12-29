# Coverage and mutation gates

Run `.\scripts\test.ps1` for the normal build, xUnit tests and CLI process checks. Run `python -m unittest discover -s tests/hooks -v` for the Python hook tests. Run `.\scripts\quality.ps1` for a full C# unit coverage and mutation session.

The quality script restores repository-local versions of Stryker.NET 5.2.0 and ReportGenerator 5.6.5 from `.config/dotnet-tools.json`. It runs the three xUnit projects with Coverlet, produces merged HTML/Cobertura coverage and a text summary, and then mutates all three production projects from the solution. It reads no gamepad input and changes no Bluetooth pairing.

The printed report directory contains:

- `coverage/index.html`: navigable line and branch coverage by project, file and method.
- `coverage/Summary.txt` and `coverage/Cobertura.xml`: text and machine-readable coverage.
- `mutation/reports/mutation-report.html`: individual mutants, status, locations and covering tests.
- `mutation/reports/mutation-report.json`: machine-readable mutation results.
- `test-results/`: test results and individual coverage reports.

## Commit behaviour

The versioned hook runs `scripts/pre_commit.py`. It exports the complete Git index into an isolated temporary repository. CodeScene, tests, coverage collection and Stryker all use that same staged snapshot, including staged rules, tool versions and test configuration. Unstaged source/test changes cannot turn a failing proposed commit into a passing one. Reports live outside the temporary repository and survive cleanup. SDK and package caches are reused from the original repository's `.tools/` directory.

The hook requires:

1. CodeScene 10.0 for every scorable file.
2. Successful unit tests and coverage report generation.
3. Stryker's configured 100% break threshold.
4. A fresh, complete solution report containing at least one detected mutant in **each** production project, with no surviving, uncovered, pending, errored or unknown-status mutants.

Stryker normally counts killed and timed-out mutants as detected. Its built-in compile-error and automatic ignored-mutant statuses are reported separately and are not scored; this repository does not configure exclusions or suppression directives. An empty/no-valid-mutants report cannot pass. There is no incremental/diff-only mutation mode or reduced project scope in the hook. The unit coverage percentage is shown without claiming it is a mutation score or enforcing an unspecified line-coverage threshold.

Failures below Code Health 10.0 direct an agent to CodeScene MCP `code_health_review` for refactoring guidance. Mutation failures direct it to the Stryker report: improve tests for the reported behaviour, rerun the suite, stage the fixes and retry. Do not lower thresholds or hide mutants to pass.

## Measured results

The complete run on 2026-12-29 passed **205 xUnit tests** (28 Core, 95 Windows, 82 CLI) and produced these results:

| Production project | Unit line coverage | Mutation score |
|---|---:|---:|
| Core | 100.0% | 100.00% |
| Windows | 92.7% | 100.00% |
| CLI | 100.0% | 100.00% |
| Combined | 96.2% | 100.00% |

Combined branch coverage was 92.7%. Stryker generated 513 mutants: 400 killed, 10 detected by timeout, 40 compile errors and 63 automatically ignored by Stryker. All 410 scored mutants were detected, with zero surviving or uncovered mutants. Both Stryker and the additional per-project validator passed at 100% without narrowing the scope or adding exclusions.

The Windows suites inject platform queries, watcher events and native HID function bindings. CLI suites inject controller observations, enrolment storage, console streams and a clock. Tests cover identity correlation, error/unknown states, cancellation, event cleanup, native handle cleanup, persistent configuration, command output and polling boundaries without requiring a physical controller or changing Windows pairing.

The remaining uncovered lines are thin WinRT bridge calls and event projections that require a live Windows device-enumeration environment. They remain included in the coverage report. A 100% mutation score does not certify the external Windows stack or replace the hardware acceptance criteria in SPEC.md.
