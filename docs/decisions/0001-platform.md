# 0001 | Windows application boundary

**Context.** v0.1.0 targets Windows 11 x64 users who expect an ordinary installer, native window, notifications and a tray.

**Decision.** Use C# and .NET 10, WPF with XAML and MVVM. Separate Core, Application, Infrastructure and Desktop through project references. Publish self-contained for Windows. Prefer an Inno Setup executable after the initial packaging trial.

**Alternatives.** A browser UI or embedded web shell adds a second UI stack to maintain. A cross-platform layer offers no current user journey. Retain a Windows-independent Core and Application so domain tests stay simple.

**Consequences.** Qualify packaged activation, single-instance behavior, accessibility and clean installation on Windows. Bundled runtime updates require a new release. Revisit if another operating system becomes a requirement. See T01, T04, T18 and T21–T23.
