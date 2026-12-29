# Diagnostic spike

The current CLI performs read-only Windows observations. It does not implement repair, automatic detection, pairing consent or input capture. Completing the M0 pairing feasibility gate still requires a separately authorized hardware experiment. No existing pairing was changed during development.

## Commands

| Command | Behaviour |
|---|---|
| `discover` | Observe Classic association endpoints for ten seconds and list paired devices, with masked addresses. |
| `discover --include-unpaired --seconds 30` | Include unpaired endpoints from a bounded active discovery window. Reports whether initial enumeration completed. |
| `discover --show-addresses` | Explicitly display full addresses for local device selection; do not share that output as a redacted diagnostic export. |
| `enroll` | Select a corroborated Nintendo controller interactively and save its address in app configuration. |
| `enroll --device <address>` | Enrol exactly that address after checking its pairing and Bluetooth HID identity. |
| `unenroll` | Delete app enrolment without changing Windows pairings. |
| `status [--device <address>]` | Collect a fresh snapshot for the selected identity. |
| `monitor` / `diagnose` | Emit a session header, periodic snapshots and a final result as JSONL. |

Configuration lives at `%LOCALAPPDATA%\ProConReconnect\controller.json`. It contains the full enrolled address because recovery must target the exact identity. Normal command output masks it. Names in discovery output are display-only and are not used to authorize enrolment.

Capture a normal shutdown, attempted wake and failed reconnect:

```powershell
New-Item -ItemType Directory -Force .artifacts | Out-Null
$cli = 'src/ProConReconnect.Cli/bin/Release/net10.0-windows10.0.26100.0/procon.dll'
dotnet $cli diagnose --seconds 120 | Set-Content -Encoding UTF8 .artifacts/reconnect.jsonl
```

`--seconds` is 1–60 for discovery and 1–3600 for capture. Ctrl+C cancels. Each read-only API has its own timeout; a slow snapshot can extend the requested capture duration. Output is not written to an unbounded background log.

## Interpretation and limitations

- Pairing, transport connection and HID presence/status are separate nullable observations. API errors produce unknown values and diagnostic notes.
- `HidAvailable` requires corroborated Bluetooth connection and a matching, present, healthy HID devnode. `inputVerified` remains false; verify buttons in an external application.
- HID identity requires `057E:2009`, a Generic Desktop joystick/gamepad collection and a `BTHENUM\DEV_<address>` ancestor. USB and virtual interfaces cannot establish Bluetooth availability. Different Windows ancestry layouts remain a hardware compatibility question.
- Observations are sequential, not an atomic Windows snapshot. Polling starts approximately every two seconds, but a slow observation can delay later polls. Brief connection transitions can be missed. No suspected-failure classification or repair is triggered.
- Only one accessible Bluetooth radio is supported. Ambiguous radio topology is reported rather than silently choosing an adapter.
- No HID input reports are read. Metadata handles use zero requested data access and share read/write access.
- The initial `FindAllAsync` Classic endpoint experiment failed in the sandbox and exceeded its timeout outside it. Bounded `DeviceWatcher` discovery successfully listed the paired controller outside the sandbox, so the spike uses watcher-based endpoint discovery. This establishes discovery only; it does not prove reliable HID correlation or guided re-pairing.

Exit codes: `0` successful observation/configuration, `20` partial or incomplete evidence, `30` cancelled, `40` timed out, `50` failed, `60` invalid request. Exit zero does not certify functional input.

The remaining hardware work is to capture corroborated healthy and failed HID states, then explicitly test exact-address rediscovery and Windows consent after a selected-controller unpair. Five consecutive guided repairs are required later for M1; none are claimed by this spike.
