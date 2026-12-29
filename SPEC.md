# Switch Pro Controller Reconnect Repair

**Status:** Draft for implementation

**Working name:** ProConReconnect

**Platform:** Windows 11, original Nintendo Switch Pro Controller (HAC-013)

## 1. Problem statement

The original Nintendo Switch Pro Controller can pair successfully with Windows and work normally over Bluetooth, but may fail to reconnect after it is powered off or goes to sleep.

Observed sequence:

1. Pair the controller with Windows; gamepad input works.
2. Turn the controller off.
3. Press a normal controller button to wake it.
4. Windows briefly reports **Connected**.
5. The controller's player LEDs continue scanning left to right.
6. The controller powers off; Windows retains the pairing.
7. No usable input device is restored.
8. Removing the controller from Windows Bluetooth devices and pairing it again restores operation.

During troubleshooting, the underlying Windows HID-compliant game controller was reported disconnected despite the Bluetooth device association briefly appearing connected.

The failure persisted after updating the Bluetooth driver, disabling adapter power saving, enabling Steam Input for Switch Pro controllers and performing Nintendo's documented controller reset.

### Reference environment

| Component | Configuration |
|---|---|
| OS | Windows 11, build 26300.10253 |
| Motherboard | ASUS TUF Gaming B650-PLUS WIFI |
| Bluetooth radio | Realtek RTL8852BE |
| Radio hardware ID | USB VID 13D3, PID 3571 |
| Previous driver | 16.4013.2401.503 |
| Updated driver | 18.4032.2509.1900 |
| Controller | Original Nintendo Switch Pro Controller |
| HID vendor/product | 057E:2009 |
| Transport | Bluetooth Classic (BR/EDR), HID |
| Comparison devices | Xbox and DualSense controllers also paired |

**The root cause is not established.** The symptoms suggest an interoperability, association or Classic HID reconnection issue, rather than proving a particular fault in the Realtek chipset, Windows Bluetooth stack or controller firmware.

## 2. Objective

Develop a lightweight Windows utility that restores a usable connection to a particular Switch Pro Controller without navigating Bluetooth Settings.

The ideal outcome is normal reconnection using the existing bond. Until a non-destructive solution has been discovered and validated, provide the known-working unpair/re-pair sequence as a reliable, guided workaround.

The project is about **connection recovery**, not gamepad emulation or input mapping.

### Goals

- Find and explicitly enrol the affected controller.
- Independently observe Bluetooth pairing, transport connection and HID availability.
- Capture sufficient diagnostics to investigate the root cause.
- Provide a single, predictable repair operation for the selected controller.
- Detect likely reconnection failures conservatively.
- Optionally offer assisted recovery through a notification-area application.
- Leave all other Bluetooth pairings and controllers untouched.

### Non-goals

- Replacing or modifying the Windows Bluetooth stack.
- Controller firmware modification or arbitrary HID report injection.
- Kernel-mode Bluetooth profile drivers in the MVP.
- Virtual gamepads, XInput translation, button remapping or gyro handling.
- Original Switch 2 Pro Controller support; its BLE protocol differs from the original controller.
- Generic repair of all Bluetooth devices.
- Unconditional background unpairing or unsolicited pairing acceptance.

## 3. Architecture

Proposed implementation: C# on a supported .NET LTS release, targeting Windows, with a small WinForms notification-area application and a diagnostic CLI. Build and prove the platform integration in the CLI first.

Both interfaces must use the same underlying recovery coordinator.

| Component | Responsibility |
|---|---|
| Device discovery | Enumerate Bluetooth Classic devices and identify supported controllers. |
| Identity resolver | Match the enrolled Bluetooth MAC address to its current Windows device association and HID interfaces. |
| Bluetooth monitor | Observe pairing and transport connection changes. |
| HID monitor | Observe the associated local HID interfaces and PnP devnode status. |
| Recovery coordinator | Classify failures and execute serialized, bounded recovery operations. |
| Windows adapter | Encapsulate Windows Bluetooth, pairing and device-enumeration APIs. |
| Configuration store | Persist managed device identities and user preferences locally. |
| Diagnostics | Record structured observations, transitions and recovery results. |
| CLI | Discover, inspect, monitor, diagnose and repair. |
| Tray application | Present controller status, guided repair and notifications. |

Suggested repository layout:

```text
src/
  ProConReconnect.Core/
  ProConReconnect.Windows/
  ProConReconnect.Cli/
  ProConReconnect.Tray/
tests/
  ProConReconnect.Core.Tests/
  ProConReconnect.Windows.Tests/
docs/
  diagnostics.md
  troubleshooting.md
  compatibility.md
README.md
SPEC.md
LICENSE
```

The core must be isolated from Windows-specific UI and platform APIs. Implement platform operations behind interfaces so simulated Bluetooth/HID events and a controllable clock can be used in unit tests.

C# and WinForms are proposed choices, not hard requirements.

## 4. Device discovery and identity

Use Windows Bluetooth Classic discovery and device enumeration. Initially list paired devices, show their names, masked addresses and observable status, and let the user enrol exactly one controller.

Where available, corroborate the friendly name with Nintendo's original Pro Controller HID identity: vendor ID `0x057E`, product ID `0x2009`.

Persist the controller's Bluetooth MAC address as its stable identity. The friendly name is display-only. Windows device instance IDs may change following re-pairing and must be re-resolved.

Initial enrolment requires an exact address match to a Bluetooth HID interface with vendor/product `057E:2009`. If that evidence cannot be obtained, explain the missing evidence and ask the user to connect the controller successfully first; do not enrol by friendly name alone. Persist the corroborated identity, not transient interface paths. MVP support is limited to one local Bluetooth radio; report an unsupported or ambiguous topology instead of choosing an adapter implicitly.

A device called “Pro Controller” is not necessarily an authentic Nintendo controller. Never target an unpairing operation solely by name. If identity is ambiguous, fail safely and ask the user to select the device.

Retain the enrolled address after unpairing so that the subsequent discovery session can find the same controller. Allow unenrolling the controller from the application without altering its Windows pairing.

## 5. Connection state model

Bluetooth pairing, Bluetooth connection and usable HID input are independent observations. A paired device that is powered off is healthy, whereas a reported Bluetooth connection without an available gamepad may indicate the observed failure.

Record independent signals:

| Signal | Interpretation |
|---|---|
| Association resolved | The enrolled Bluetooth identity is known to Windows. |
| IsPaired | Windows reports a stored device pairing. |
| Bluetooth connection status | The transport reports connected or disconnected. |
| HID presence | A present HID interface associated with the selected controller is observable. |
| HID status | The matching devnode is available or reports disconnection or a problem. |
| Functional input | Optional confirmation that actual input can be received. |

A PnP devnode marked Started is not sufficient evidence of a live Bluetooth link. HID interface presence alone is not proof that buttons work. An inactive controller is not necessarily broken.

Use these evidence levels consistently in CLI results, UI and tests:

- **HID available:** a fresh observation of a connected Bluetooth transport and a present, matching HID game controller whose devnode is started without a reported problem. This is sufficient for `AlreadyAvailable` and `RecoveredHidAvailable`, but is not functional input verification.
- **Input verified:** actual input has been confirmed by a deliberate temporary test or by the user in an external application. Only this level may be described as functionally usable or working.
- **Partial:** pairing succeeded, but transport/HID evidence is missing, contradictory or unavailable. Preserve each observation and its reason; do not infer absence from an API error.

Replace generic `usable` checks in the coordinator with `hidAvailable` checks unless functional verification is explicitly required. Store observation timestamps and invalidate evidence when the watcher generation, device association, radio or suspend/resume baseline changes. USB HID interfaces must not satisfy Bluetooth recovery verification.

### Logical states

| State | Meaning |
|---|---|
| Unmanaged | No device enrolled. |
| Radio unavailable | Bluetooth is absent, disabled or inaccessible. |
| Unpaired | Enrolled controller has no known pairing. |
| Paired / idle | Controller is paired but disconnected; this is normal. |
| Connecting | A connection attempt is observed; allow HID initialization time. |
| Connected / HID available | Connection and matching HID availability are corroborated. |
| Suspected failed reconnect | A connection attempt times out or terminates before HID becomes available. |
| Recovering | A serialized repair operation is active. |
| Awaiting pairing mode | The controller needs to enter discoverable pairing mode. |
| Recovery unsuccessful | The repair session ended without verified restoration. |
| Unknown | Observations are incomplete, inaccessible or contradictory. |

Illustrative failure sequence:

```text
Paired / idle
  -> Connecting
  -> Bluetooth connected
  -> HID initialization timeout
  -> Bluetooth disconnected
  -> Suspected failed reconnect
```

A healthy sequence reaches Connected / HID available and returns to Paired / idle on normal shutdown.

## 6. Failure detection

Only classify a suspected failure when:

- The device is explicitly enrolled.
- There is positive evidence of a connection attempt rather than merely inactivity.
- Bluetooth reports a connection, or a brief connection followed by disconnection, without expected HID availability.
- A grace period has elapsed or the attempted link terminated before successful HID initialization.
- The observations are not explained by radio shutdown, system sleep/resume, cancellation or an active repair session.

Initial timings, subject to validation:

| Parameter | Initial value |
|---|---|
| HID initialization grace period | 10 seconds |
| Device-event debounce | 500 ms |
| Post-pair verification timeout | 20 seconds |
| Guided pairing-mode wait | 60 seconds |
| Automatic recovery attempts | At most one per positively identified failure episode |

Use monotonic time for elapsed durations. Re-establish baseline state after sleep/resume, watcher restart or radio transitions. Represent unknown states explicitly instead of treating missing data as failure.

**Normal power-off must never trigger unpairing.**

If reliable failure detection is impossible with documented Windows APIs, retain user-initiated repair rather than introducing dangerous false-positive heuristics.

## 7. Recovery strategy

### 7.1 Phase A — Non-destructive investigation

Before assuming re-pairing is the only solution:

1. Capture device association, Bluetooth link status and HID state while working.
2. Capture the same observations across controller shutdown, wake, failed reconnect and successful re-pair.
3. Compare against a machine or adapter where reconnect works.
4. Investigate documented, device-scoped re-enumeration or recovery operations.
5. Determine whether any supported Windows API can recover the existing Classic Bluetooth HID connection.
6. Optionally test a targeted HID devnode restart under explicit authorization if relevant. This is an experiment, not an MVP requirement.

Do not assume that opening a BluetoothDevice object, opening an RFCOMM socket or establishing a BLE connection will re-establish a Bluetooth Classic HID profile connection.

If a non-destructive recovery proves repeatable, use it first. Otherwise implement the known workaround.

### 7.2 Phase B — Guided unpair/re-pair (MVP)

The user selects **Repair connection**:

1. Resolve and verify the enrolled controller's current device association.
2. If Bluetooth HID is already available at the evidence level defined in section 5, do nothing unless forced repair is explicitly requested.
3. Unpair the selected controller only, using the Windows pairing API.
4. Check the API result and verify that the association is no longer paired.
5. Prompt the user to hold the physical SYNC button beside the USB-C port until the player LEDs scan.
6. Await discovery of the controller's exact enrolled Bluetooth address.
7. Request pairing through the documented Windows API.
8. Allow the user to complete any required Windows confirmation.
9. Verify pairing, connection and associated HID availability.
10. Report the result, elapsed time, any incomplete observations and recommended next action.

The controller may need physical interaction to become discoverable. Silent or genuinely automatic re-pairing must not be promised until it is proven on physical hardware.

If repair fails after unpairing, communicate that the old pairing has been removed and the controller must be paired again. Offer a retry or manual Windows pairing. Do not attempt to restore stored Bluetooth link keys.

### 7.3 Phase C — Assisted recovery

After the manual procedure is proven:

- Watch enrolled controller state in the background.
- Offer **Repair connection** via a tray notification when a failure is suspected.
- Permit optional, explicit per-controller automatic recovery only once detection and safety tests pass.
- Limit attempts and require physical SYNC when needed.
- Do not restart Bluetooth globally or repeatedly unpair a device.
- Allow users to pause monitoring, cancel repair and disable automation.

Automatic recovery is off by default.

### Recovery pseudocode

```text
onObservationChanged:
    updateIndependentSignals()
    publishDiagnosticSnapshot()
    deriveLogicalState()

    if positivelyDetectedFailure:
        offerRepair()

repair(selectedController, cancellationToken):
    acquirePerControllerLock()
    resolveAndValidateIdentity()
    recheckCurrentState()

    if hidAvailable and not explicitlyForced:
        return AlreadyAvailable

    attemptProvenNonDestructiveRecoveryIfAvailable()

    if hidAvailable:
        return RecoveredHidAvailableWithoutUnpairing

    requireExplicitRepairAuthorization()
    unpairSelectedDeviceOnlyIfPaired()
    verifyUnpaired()
    waitForSelectedDeviceInPairingMode()
    requestPairing()
    verifyBluetoothAndHid()
    return Result
```

All operations must be bounded, serialised and cancellable where supported. Never launch overlapping repairs against the same controller. Serialization must apply across CLI and tray processes, not just coordinator instances: use a named, machine-wide per-controller mutex or an equivalent single coordinator host. Failure to acquire or access it must prevent repair. Do not hold a thread-affine mutex across asynchronous continuations without a dedicated owning thread.

Cancellation stops scheduling subsequent operations; it does not imply that an already submitted Windows operation has stopped or been rolled back. A UI timeout must not release serialization while a mutating platform operation remains unresolved. Continue observing its completion and reconcile pairing, transport and HID state from fresh device objects before permitting another repair. Stale completions must not advance a newer session, but their operating-system effects must still be reconciled.

Persist a minimal in-flight repair marker before submitting a mutation, including selected identity, operation and attempt ID. Following a crash or restart, reconcile that marker before accepting another repair. If an operation's outcome remains indeterminate, report `Unknown` and block further mutations rather than automatically retrying. Report cancellation with the latest known pairing state, explicitly stating if the old pairing was removed or its state is unknown. Reconciliation may continue after cancellation; new pairing attempts must not.

## 8. Windows API integration

### 8.1 Bluetooth and pairing

Investigate these documented Windows APIs:

- `Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelector()`
- `DeviceInformation.FindAllAsync()` and `DeviceWatcher`
- `BluetoothDevice.FromIdAsync()` and `FromBluetoothAddressAsync()`
- `BluetoothDevice.ConnectionStatus` and `ConnectionStatusChanged`
- `DeviceInformation.Pairing.IsPaired` and `CanPair`
- `DeviceInformation.Pairing.PairAsync()` and `UnpairAsync()`

Use basic pairing first. Consider custom pairing only if necessary and scoped to an explicit repair session for the selected controller. Never register blanket automatic acceptance for all nearby devices.

Verify desktop app packaging, SDK, permissions and API availability in the diagnostic spike. Routine recovery should run under a standard user account where Windows permits.

Paired-device enumeration and post-unpair discovery are separate paths. The latter must explicitly enumerate Bluetooth Classic `DeviceInformationKind.AssociationEndpoint` objects, including unpaired endpoints, with the properties needed to match the exact enrolled address. A cached device object or a general PnP device interface is not sufficient evidence of a discoverable, pairing-capable endpoint. Re-resolve and check `CanPair`/`IsPaired` before pairing.

Re-resolve device objects after unpairing and re-pairing. Cached handles and association IDs can become obsolete.

### 8.2 HID and device status

Investigate SetupAPI and Configuration Manager APIs for:

- Enumerating present `GUID_DEVINTERFACE_HID` interfaces.
- Device-interface arrival and removal notifications.
- HID vendor/product attributes.
- Correlating the HID parent, ancestor or device container to the enrolled Bluetooth address.
- Devnode status and problem codes.

Determine experimentally whether failed reconnects produce absent, stale, disconnected or failed HID interfaces. The initial observation of a disconnected HID devnode is evidence to investigate, not a complete detection algorithm.

Avoid exclusive device access or continuous recording of input. An optional functional input test must be deliberate, temporary and non-interfering with Steam and emulators.

### 8.3 Related software

| Project | Relevance |
|---|---|
| [PolarGoose/BluetoothDevicePairing](https://github.com/PolarGoose/BluetoothDevicePairing) | Open-source CLI for targeted Classic Bluetooth and BLE pairing/unpairing. Useful API reference and independent validation of the workaround. |
| [Davidobot/BetterJoy](https://github.com/Davidobot/BetterJoy) | Translates Nintendo controller input. Relies on Windows pairing for the original Pro Controller, so it is not evidence of a reconnection fix. |
| [undecimer/BetterJoy2](https://github.com/undecimer/BetterJoy2) | Supports both generations of controller. Its direct BLE approach for Switch 2 does not directly apply to the original Classic Bluetooth controller. |

The standalone utility should use native Windows API integration rather than require virtual controller drivers. Review upstream licences before incorporating third-party source code.

## 9. User experience

### Tray menu

- Controller status
- Repair connection
- Select controller
- Settings
- View/copy diagnostics
- Pause monitoring
- Exit

Normal controller power-off should not generate notifications. Show the selected controller's status without misleadingly equating a Windows Bluetooth device record with a functional input device.

A repair dialog should disclose that repair removes and recreates **only the selected controller's** pairing.

During pairing mode:

> Hold SYNC beside the USB-C port until the player LEDs begin scanning. Keep the controller nearby.

If pairing completes but HID verification is inconclusive, report partial success and offer a functional input test. Do not promise the controller works until that can be established.

### CLI

Proposed commands:

```text
procon discover
procon enroll --device <bluetooth-address>
procon unenroll
procon status
procon monitor --device <bluetooth-address>
procon diagnose --device <bluetooth-address>
procon repair --device <bluetooth-address>
```

Provide stable exit codes distinguishing completed, already available, partial, cancelled, timed-out and failed operations. No all-devices repair command is needed.

`enroll` records one corroborated controller and `unenroll` only removes application enrolment. `status` uses the enrolled identity; explicit `--device` on observation commands may inspect an unenrolled address without enrolling it. `repair --device` must exactly match the enrolled address; it never implicitly enrols or switches targets.

Interactive repair shows the masked selected identity and explains unpair/re-pair before requesting confirmation. In non-interactive sessions, repair requires `--yes` as explicit authorization for that invocation; otherwise return an invalid-request result without changing Windows state. `--force` bypasses the already-available check only and never grants authorization or bypasses identity validation. No command accepts an all-devices target.

Exit code contract: `0` completed with HID available (or a successful observation/configuration command), `10` already available, `20` partial, `30` cancelled, `40` timed out, `50` failed, `60` invalid request and `70` busy or unresolved prior mutation. Preserve these distinctions in structured output. Observation success does not mean input has been verified.

### Configuration

Persist preferences per user:

- Single enrolled controller for the MVP.
- Monitor while running.
- Notify on suspected failure.
- Automatic unpair/re-pair disabled.
- Start with Windows disabled until opted in.
- Bounded local diagnostic logging.

Resetting app preferences must not remove any operating system pairings.

## 10. Safety and operational constraints

- Only act on an explicitly identified Nintendo controller.
- Never delete all Bluetooth device records, reset the Bluetooth radio globally, edit Bluetooth registry keys or manipulate link keys.
- Do not change unrelated controller pairings, input drivers, OS settings or security protections.
- No network dependency, account, analytics or cloud service.
- Do not require administrative privileges for normal operation unless proven necessary and documented.
- Default to non-destructive observation; destructive recovery must be explicitly initiated or separately opted into.
- Keep the application lightweight, with a single-instance tray process and low idle CPU usage.

## 11. Diagnostics

Record structured, local, rotating logs. The diagnostic payload should include:

- Wall-clock timestamp and monotonic elapsed time.
- Application version, session ID and recovery attempt ID.
- OS build, Bluetooth radio hardware ID and driver version, when available.
- Masked selected controller identity.
- Separate pairing, transport and HID observations.
- Logical state transitions, confidence and reason.
- API operation, result/status, elapsed duration and exceptions.
- User versus automatic origin of repair.
- Radio and suspend/resume events.

Provide a human-readable summary and JSON/JSONL export. Do not capture credentials, link keys, raw controller inputs or unrelated nearby peripheral identities. Exports should redact identifying addresses by default.

Illustrative trace (not a real capture):

```text
14:41:10.000  PairedIdle
14:41:15.400  BluetoothConnected
14:41:25.400  HidInitializationTimeout
14:41:26.010  BluetoothDisconnected
14:41:26.015  SuspectedFailedReconnect
14:41:40.000  RepairRequestedByUser
14:41:41.002  UnpairSucceeded
14:41:52.230  PairSucceeded
14:41:53.480  BluetoothConnected
14:41:54.100  HidPresent
14:41:54.105  RecoverySucceeded
```

## 12. Test strategy

### Automated unit tests

Use fake Bluetooth/HID platform adapters and a controllable clock to cover:

- Paired/off remains healthy and never triggers repair.
- Connection plus timely healthy HID arrival reaches HID-available state without claiming functional input verification.
- Brief Bluetooth connection without HID is classified conservatively.
- HID arrives at grace timeout boundaries.
- Missing/unknown observations are not treated as definitive failures.
- Duplicate friendly names and stale device IDs cannot target another controller.
- Unrelated devices connect/disconnect without triggering repair.
- Radio disabled and system sleep/resume suppress false positives.
- User cancellation before unpairing and during pairing wait.
- Unpair failure, missing controller, pairing failure and HID verification failure.
- Repeated device events or overlapping requests cannot cause repeated unpairing.
- No unpair if a late successful connection has already resolved the failure.
- Concurrent CLI and tray requests serialize across processes; inaccessible locks fail closed.
- Cancellation or timeout during a submitted mutation, late completion and process restart reconcile actual pairing state before another mutation.
- A USB interface or stale HID observation cannot establish Bluetooth HID availability.
- Enrolment and explicit non-interactive repair authorization cannot be bypassed by an address argument or `--force`.

### Integration and hardware tests

Hardware-changing tests must be explicit opt-in and target a named test controller.

| Scenario | Expected result |
|---|---|
| Initial pairing | Controller usable without recovery. |
| Normal wake/reconnect | Monitored as successful, no repair. |
| Scanning LEDs then shutdown | Suspected failure if corroborated by observations. |
| Manual repair | Selected controller alone unpaired and prompted for SYNC. |
| Pairing succeeds | Confirm Bluetooth and corresponding HID availability. |
| Controller left off | No notification or repair. |
| Cancel repair after unpairing | State accurately reported; no background retry loop. |
| Bluetooth disabled | Radio unavailable; no recovery attempts. |
| Steam running and closed | No conflict or dependency on Steam Input. |
| Xbox/DualSense connected | Their state, pairing and input remain unaffected. |
| Windows restart and sleep/resume | Re-establish baseline and classify correctly. |

Repeat on the reference Realtek hardware, an alternative Bluetooth adapter when available, and ideally a machine on which normal reconnection already works. Capture chipset, driver and OS version for reproducibility.

## 13. MVP acceptance criteria

1. Discover and enrol an original Switch Pro Controller by stable identity.
2. Independently observe and report device pairing, Bluetooth connection and HID availability.
3. Execute a user-initiated unpair/re-pair for exactly the selected controller.
4. Complete at least five consecutive guided repairs on the reference machine, including functional input validation outside the utility.
5. Report partial, cancelled and unsuccessful recoveries accurately.
6. Never unpair a normally powered-off controller.
7. Preserve Xbox, DualSense and all other Bluetooth pairings.
8. Perform routine repair without elevation where supported; document any actual Windows limitations.
9. Export logs adequate to reconstruct observed failures and recoveries.
10. Pass automated state-machine, device identity, timeout and concurrency tests.
11. Provide a reproducible command-line build, a minimal tray UI and setup instructions.

A permanent non-destructive reconnect fix and automated classification are subsequent goals, not requirements to claim that the guided MVP works.

## 14. Milestones

| Milestone | Deliverable | Exit criterion |
|---|---|---|
| M0 — Diagnostic spike | Observable Bluetooth and HID state via CLI, plus an explicitly authorized pairing feasibility experiment | Correlate the exact address to Bluetooth HID, document healthy/failed observations, and prove that the intended desktop deployment can rediscover that address after unpairing, obtain a pairing-capable Classic association endpoint and complete Windows consent under a standard account. Record limitations; do not claim the guided workaround is feasible until this gate passes. |
| M1 — Recovery CLI | Targeted unpair/discover/pair sequence | Five consecutive successful manual repairs. |
| M2 — Reliability | State machine, locking, cancellations, diagnostics | Automated tests pass. |
| M3 — Tray application | Status and guided repair | Recovery no longer requires Windows Settings. |
| M4 — Assisted recovery | Detection, notifications and opt-in automation | No false repairs during normal power cycling and sleep/resume. |
| M5 — Root-cause research | Reproducible healthy/failed connection comparison | Validate non-destructive recovery if possible; otherwise document evidence and limitations. |

## 15. Open research questions

- Does Windows restore the ACL connection but fail to re-establish the Classic HID Control/Interrupt channels?
- Is the HID child absent, stale or merely marked disconnected during failure?
- Does the same controller reconnect reliably on another Bluetooth adapter with the same Windows build?
- Does a different Windows build or Realtek driver alter the result?
- Does updating the controller firmware on a Switch change behaviour?
- Is there a supported device-scoped recovery operation that preserves the existing link key?
- Can the original controller be discovered by address after unpairing, and what user confirmation does Windows require?
- Which observations reliably identify an attempted wake instead of ordinary inactivity?
- How reliably can detection timeouts be applied across hardware variants?

Treat these as hypotheses for experiments, not established causes.

## 16. Technical references

- [Microsoft: BluetoothDevice class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothdevice)
- [Microsoft: DeviceInformationPairing class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.enumeration.deviceinformationpairing)
- [Microsoft: pair and unpair devices](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/pair-devices)
- [Nintendo UK: unable to pair or sync the original Switch Pro Controller](https://www.nintendo.com/en-gb/Support/Troubleshooting/Unable-to-Pair-or-Sync-Nintendo-Switch-Pro-Controller-1778946.html)
- [PCGamingWiki: original Switch Pro Controller connectivity](https://www.pcgamingwiki.com/wiki/Controller:Switch_Pro_Controller)
- [GBATemp: reports of the same reconnection symptoms across Windows Bluetooth adapters](https://gbatemp.net/threads/cant-reconnect-my-switch-pro-controller-in-windows-10.479435/)

The third-party reports establish that similar symptoms have been reported, not their root cause. Base implementation decisions on the project's own reproducible evidence.
