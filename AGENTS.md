# Repository guidance

This is a Windows 11, .NET 10 utility for diagnosing original Switch Pro Controller Bluetooth reconnect failures. Read SPEC.md before extending the recovery workflow.

- Keep platform-independent observations and state classification in Core; Windows integration belongs in Windows and CLI presentation belongs in Cli.
- Use CodeScene MCP `code_health_review` when changing code, or the CodeScene CLI when MCP is unavailable. Every scored source file must have Code Health **10.0**. Refactor findings; do not lower the threshold, disable rules or add suppression directives to pass the gate.
- Run `scripts/test.ps1` for the build, core scenarios, Windows identity scenarios and CLI validation. Run `python -m unittest discover -s tests/hooks -v` when changing the Git gate.
- The pre-commit hook reviews the complete Git index, including unchanged source files and staged CodeScene rules. Do not substitute working-tree content for staged content.
- Run `scripts/quality.ps1` for HTML unit coverage and Stryker.NET mutation reports. The pre-commit hook runs these against the same staged snapshot after CodeScene passes. Every production C# project (Core, Windows and Cli) must have a nonempty **100% mutation score**; missing reports, surviving/uncovered mutants and analyzer failures block commits. Do not narrow the mutation scope, suppress mutants or lower thresholds to pass.
- Never print, commit or copy `CS_ACCESS_TOKEN` into configuration. CodeScene MCP receives it from the user environment.
- The current CLI is read-only with respect to Windows pairing. Hardware-changing experiments require explicit opt-in and an exactly identified controller as described in SPEC.md.
