using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Settings;

namespace NervOS.Desktop.Shell;

public sealed class ShellViewModel : INotifyPropertyChanged
{
    private readonly Appearance appearance;

    public string Version { get; } = typeof(ShellViewModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "Unknown";

    public WritingViewModel Writing { get; }

    public ShellViewModel(Appearance appearance, Theme theme, WritingViewModel writing)
    {
        Writing = writing;
        this.appearance = appearance;
        Theme = theme;
        ChangeTheme = new ActionCommand(SwitchTheme);
        ToggleSample = new ActionCommand(() =>
        {
            SampleOpen = !SampleOpen;
            Notify(nameof(SampleOpen));
            Notify(nameof(SampleAction));
        });
    }

    public Theme Theme { get; private set; }
    public string SampleAction => SampleOpen ? "Close sample" : "Try offline sample";
    public bool SampleOpen { get; private set; }
    public bool Busy { get; private set; }
    public string Status { get; private set; } = "";
    public ICommand ChangeTheme { get; }
    public ICommand ToggleSample { get; }
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Notify(string name) => PropertyChanged?.Invoke(this, new(name));

    private async void SwitchTheme()
    {
        if (Busy) return;
        Busy = true;
        Notify(nameof(Busy));
        var next = Theme == Theme.Light ? Theme.Dark : Theme.Light;
        try
        {
            await appearance.SaveAsync(next);
            Theme = next;
            Notify(nameof(Theme));
            Status = "Saved on this PC";
        }
        catch (PreferencesUnavailableException)
        {
            Status = "Couldn’t save. Check free space and folder access, then try again.";
        }
        finally
        {
            Busy = false;
            Notify(nameof(Status));
            Notify(nameof(Busy));
        }
    }

    private sealed class ActionCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
    }
}
