using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private void ScrollSample(object sender, RoutedEventArgs e) => Dispatcher.InvokeAsync(() =>
    {
        if (SamplePanel.IsVisible) SamplePanel.BringIntoView();
    }, DispatcherPriority.Loaded);

    private void ArrangeOverview(object sender, SizeChangedEventArgs e)
    {
        var stack = e.NewSize.Width < 670;
        ActivityCard.Width = stack ? double.NaN : e.NewSize.Width * .62 - 8;
        ActivityCard.Margin = stack ? new Thickness(0, 0, 0, 16) : new Thickness(16, 0, 0, 0);
        DockPanel.SetDock(ActivityCard, stack ? Dock.Top : Dock.Right);
    }
    private void RelativeTime(object sender, RoutedEventArgs e)
    {
        if (sender is TextBlock { DataContext: Entry entry } text) text.Text = WritingViewModel.Relative(entry);
    }
    private void ClockLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock { DataContext: Entry { Stage: Stage.Running } entry } text) return;
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        void Tick() => text.Text = $"Running · {(DateTime.UtcNow - entry.UpdatedUtc):hh\\:mm\\:ss}";
        clock.Tick += (_, _) => Tick();
        text.Tag = clock;
        Tick();
        clock.Start();
    }
    private void ClockUnloaded(object sender, RoutedEventArgs e) => ((sender as TextBlock)?.Tag as DispatcherTimer)?.Stop();
    private void Metric(object sender, RoutedEventArgs e)
    {
        var filter = (string)((Button)sender).Tag;
        if (filter == "Agents") { ClearCards(sender, e); DirectoryBack(sender, e); MyAgents.IsSelected = true; return; }
        ShowActivity(sender, e);
        Writing.StageFilter = filter;
    }
    private async void IssueClick(object sender, RoutedEventArgs e)
    {
        if (Writing.Issue is not { } entry) return;
        ShowActivity(sender, e);
        Writing.StageFilter = entry.Stage.ToString();
        await Writing.InspectAsync(entry);
    }
    private bool CanSwitch()
    {
        if (Writing.HasDraft && Writing.Managing &&
            Confirm("Discard the current draft, including any file and edits, and switch tasks?"))
        {
            Writing.RemoveDocument();
            Writing.Concise = false;
        }
        if (!Writing.Managing || Writing.HasDraft)
        {
            StartWriting(this, new());
            return false;
        }
        return true;
    }
    private void Analyze(object sender, RoutedEventArgs e)
    {
        if (!CanSwitch()) return;
        Writing.Current = Writing.Choices.First(c => c.Agent == null && c.Template == Core.Agents.Template.Document);
        StartWriting(sender, e);
        ChooseDocument(PickFile, e);
    }
    private void Study(object sender, RoutedEventArgs e)
    {
        if (!CanSwitch()) return;
        Writing.Current = Writing.Choices.First(c => c.Agent == null && c.Template == Core.Agents.Template.Study);
        StartWriting(sender, e);
    }
}
