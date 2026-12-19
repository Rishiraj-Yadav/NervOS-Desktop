# 0007 | Queue capacity and Windows lifetime

M5 implements [0002](0002-execution.md) and extends [0003](0003-data.md). No decision is superseded.

## Decision

Admit four tasks including the running request. This allows three waiting reviews and bounds input retained in memory. A full queue leaves the draft available for a fresh review. Commit the order and Queued event before publishing the immutable request to one in-memory consumer. FIFO order applies to remaining tasks after cancellations.

One gate serializes admission, dispatch, changes to authority, cancellation and saving. Provider waits happen outside the gate. Remove affected waiting tasks before signalling the running call because a cancellation callback may complete immediately. A committed result wins over a later cancellation. Otherwise reject late output. Never persist the original request to recover work after exit.

The WPF dispatcher owns a [Windows Forms NotifyIcon](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.notifyicon?view=windowsdesktop-10.0) from the Windows Desktop shared framework. The existing per-user launch signal restores the same window. Sign-in is opt-in through a [Windows shortcut](https://learn.microsoft.com/en-us/troubleshoot/windows-client/admin-development/create-desktop-shortcut-with-wsh) in the current user's Startup folder. The app checks the shortcut target and arguments before removing it. Test profiles redirect this operation to temporary storage.

## Alternatives and consequences

Use a short-lived WPF banner with a captured task ID. This avoids routing a delayed notification click through a shared latest-result ID. A newer banner replaces the previous one. Banners show generic text, expire after 12 seconds and have no Action Center history or activation after exit. A missing result opens Activity. Results remain available if alerts are disabled. The existing M1 installer predates this feature. Verify tray visibility, activation and shortcut cleanup separately on a future packaged build.

On a [suspend event](https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.powermodechanged?view=windowsdesktop-10.0) revoke waiting work and treat the active response as uncertain. Confirm explicit quit with the active count and a billing warning. Allow five seconds to drain after cancellation, or two seconds at session end. If Windows terminates the process first, startup interrupts remaining records. No service, scheduling or automatic retry. See [T16–T20](../testing.md).
