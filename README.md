[![CodeScene Average Code Health](https://codescene.io/projects/89861/status-badges/average-code-health)](https://codescene.io/projects/89861) [![CodeScene Hotspot Code Health](https://codescene.io/projects/89861/status-badges/hotspot-code-health)](https://codescene.io/projects/89861) [![CodeScene System Mastery](https://codescene.io/projects/89861/status-badges/system-mastery)](https://codescene.io/projects/89861)

# ProConReconnect

A Windows 11 utility for investigating Bluetooth reconnect failures with the original Nintendo Switch Pro Controller (HAC-013). See [SPEC.md](SPEC.md) for the recovery design and acceptance criteria.

The current implementation is an **M0 diagnostic spike**. It can discover Bluetooth Classic association endpoints, corroborate a controller's address against a Nintendo Bluetooth HID game controller, enrol one controller, and capture pairing, transport and HID observations. It does not yet change Windows pairings, repair connections or provide a tray UI. The underlying reconnect fault remains unproven.

## Build and verify

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows 11, then run:

```powershell
.\scripts\test.ps1
python -m unittest discover -s tests/hooks -v
```

The test script uses `.tools/dotnet/dotnet.exe` if a repository-local SDK is present, otherwise the SDK on PATH. Build outputs, downloaded tools and package caches are ignored by Git. The xUnit projects are discoverable with `dotnet test`; the script also runs CLI process validation.

For unit test coverage and mutation testing:

```powershell
.\scripts\quality.ps1
```

This restores pinned local Stryker.NET and ReportGenerator tools, runs all three xUnit projects, prints line/branch coverage, writes an HTML coverage report, and runs Stryker against all three production C# projects. Report paths are printed and persist under `.artifacts/quality/`. See [quality gate details and measured baseline](docs/quality.md).

```powershell
dotnet build ProConReconnect.sln -c Release
$cli = 'src/ProConReconnect.Cli/bin/Release/net10.0-windows10.0.26100.0/procon.dll'
dotnet $cli discover
dotnet $cli enroll
dotnet $cli status
dotnet $cli diagnose --seconds 60
```

If using the repository-local SDK, substitute `.\.tools\dotnet\dotnet.exe` for `dotnet`. Enrolment requires the controller to be paired and its matching Bluetooth HID interface present. `unenroll` removes only the app preference. Observations can also use `--device <bluetooth-address>` without enrolment.

See [diagnostic capture instructions](docs/diagnostics.md) for limitations and hardware validation still needed.

## CodeScene commit gate

Install Python 3 and the [CodeScene CLI](https://www.codescene.io/docs/cli/index.html), authenticate with `cs auth login` or a `CS_ACCESS_TOKEN` user environment variable, then enable the versioned hook for each clone:

```powershell
.\scripts\install-hooks.ps1
```

The hook checks **every supported source file in the proposed commit**, including unchanged files. It reviews an isolated copy of the complete Git index with staged CodeScene rules, test configuration and source. Unstaged fixes cannot hide unhealthy staged code. Any numeric Code Health below **10.0** blocks the commit; scores are never rounded up. Missing tools, authentication failures, timeouts, malformed output and missing score fields also block the commit. An explicit `score: null` means CodeScene found no scorable code and is reported separately.

After CodeScene passes, the same staged snapshot must pass the unit tests and **100% Stryker mutation score in each of Core, Windows and Cli**. It produces HTML coverage/mutation reports under `.artifacts/pre-commit/`, outside the disposable snapshot. Each project is checked independently; an empty or missing mutation report cannot pass. Python hook tests are a separate unit suite; Stryker.NET measures C# only.

The gate finds `cs` on PATH or `.tools/codescene/cs.exe`; `CS_CLI` can specify another executable. It uses the language extensions documented by CodeScene CLI 1.0.68. Non-source files have no Code Health score. No quality rules are relaxed or suppressed by this repository.

When a score blocks a commit, the hook directs the agent to use CodeScene MCP `code_health_review` for each failing file, refactor the reported findings, verify a 10.0 score, run tests, stage the fixes and retry.

CodeScene MCP is optional developer tooling. On this machine it is installed for the Windows user and registered as `codescene` in Codex, forwarding `CS_ACCESS_TOKEN` by name. Credentials stay in the user environment and are never stored in this repository. Restart the Codex host after adding an MCP server so the new tools can be discovered.
