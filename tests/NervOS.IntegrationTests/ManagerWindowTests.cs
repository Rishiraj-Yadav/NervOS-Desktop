using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Settings;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using NervOS.Infrastructure.Persistence;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    [Fact]
    public Task ManagerDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(session);
        session.Agents.SaveProfile(null, "Research Assistant", "Prepare a structured summary of supplied notes.", "Summarize", Model);
        await vm.InitializeAsync();
        await vm.ConnectAsync("synthetic", false);
        session.SetLimits(new(InputRate: 2, OutputRate: 6, MonthlyUsd: 50, DailyUsd: 3));
        var job = Submit("Synthetic input");
        (await cloud.Next()).Response.SetResult(new(Failure.None, "Synthetic result", usage: new(1300, 400)));
        await job;
        await vm.Reload();
        vm.Draft = "private draft";
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell, new WindowsMonitor()) { Height = 940 };
        static void Click(Button button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
            var tabs = window.Tabs;
            var scroll = Visuals<ScrollViewer>(tabs).First(v => v.Name == "Page");
            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Monitor"));
            using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            await Capture("Overview");
            Click(Visuals<Button>(window.Tabs).Single(b => b.Tag as string == "Completed today"));
            Assert.True(window.Activity.IsSelected);
            Assert.Single(vm.Filtered);
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.AgentQuery.Text = "Writing";
            window.AgentKind.SelectedIndex = 1;
            await Capture("Directory");
            Assert.Single(window.Cards.Items.Cast<object>());
            var fromCard = Visuals<Button>(window.Cards).Single(b => b.Tag as string == "Profile");
            Click(fromCard);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var profile = Assert.IsType<WritingViewModel.AgentRow>(window.ProfilePanel.DataContext);
            Assert.Equal(Core.Agents.AgentKeys.Writing, profile.Id);
            Click(window.ProfileBack);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal("Writing", window.AgentQuery.Text);
            Assert.Equal(1, window.AgentKind.SelectedIndex);
            Assert.True(Visuals<Button>(window.Cards).Single(b => b.Tag as string == "Profile").IsKeyboardFocused);
            Assert.Equal("private draft", vm.Draft);
            window.AgentQuery.Clear();
            window.AgentKind.SelectedIndex = 0;
            Click(window.OrganizerProfile);
            await Capture("OrganizerProfile");
            Assert.True(Assert.IsType<WritingViewModel.AgentRow>(window.ProfilePanel.DataContext).Organizer);
            Assert.False(window.ChatLink.IsVisible);
            Assert.Equal("Ready", ((WritingViewModel.AgentRow)window.ProfilePanel.DataContext).Readiness);
            Click(window.ProfileBack);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, cloud.Submissions);
            Click(window.ManagerLink);
            await Capture("Manager");
            Assert.Equal(vm.AgentCount, window.ManagerRows.Items.Count);
            Assert.Equal("1", vm.CallsToday);
            Assert.Equal("$" + .005m.ToString("0.00####"), vm.EstimateToday);
            var first = Visuals<Button>(window.ManagerRows).First(b => b.Tag as string == "Profile");
            Click(first);
            await Capture("Profile");
            Assert.Equal(profile.Id, Assert.IsType<WritingViewModel.AgentRow>(window.ProfilePanel.DataContext).Id);
            Assert.Equal(1, cloud.Submissions);
            foreach (RadioButton radio in window.ProfileTabs.Children)
            {
                radio.RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.True(window.Sections.Children[int.Parse((string)radio.Tag)].IsVisible);
            }
            Click(Visuals<Button>(window.ProfilePanel).First(b => b.Content as string == "← Task Manager"));
            Click(window.MonitorLink);
            await Task.Delay(2500);
            await Capture("Monitor");
            window.Limit0.Text = "0";
            Click(window.ApplyLimits);
            Assert.Equal(4, session.Tasks.Capacity);
            window.Limit0.Text = "2";
            window.Limit2.Text = "12";
            Click(window.ApplyLimits);
            await TrayJourneyTests.Until(() => window.ApplyLimits.IsEnabled);
            Assert.Equal(2, session.Tasks.Capacity);
            Assert.Equal(12, session.Limits().DailyCalls);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.Height = 540;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Visuals<ScrollViewer>(window.Tabs).First(v => v.Name == "Page").ScrollToEnd();
            await Capture("Limits");
            Click(Visuals<Button>(window.MonitorPanel).First(b => b.Content as string == "Task Manager →"));
            await Capture("Narrow");
            Assert.Equal("private draft", vm.Draft);
            vm.Draft = "";
            Click(Visuals<Button>(window.ManagerRows).First(b => b.Tag as string == "Profile"));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Capture("NarrowProfile");
            Click(window.ChatLink);
            Assert.True(window.ChatPanel.IsVisible);
            vm.Draft = "Synthetic chat";
            vm.Prepare();
            await vm.SendChatAsync();
            Assert.Equal(1, cloud.Submissions);
            vm.Consent = true;
            var reply = vm.SendChatAsync();
            var sent = await cloud.Next();
            Assert.Equal("Synthetic chat", sent.Input);
            sent.Response.SetResult(new(Failure.None, "A concise reply.", usage: new(50, 8)));
            await reply;
            Assert.Single(vm.Conversation);
            window.Height = 920;
            await Capture("Chat");
            window.Activity.IsSelected = true;
            Assert.Empty(vm.Conversation);
            window.Width = 1040;
            var jobInFlight = Submit("running", session.Agents.Profiles.Single());
            var running = await cloud.Next();
            var queued = Submit("waiting");
            await vm.Reload();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(Visuals<Button>(window.ChatPanel).First(b => b.Content as string == "← Task Manager"));
            await Capture("Active");
            Assert.Contains(vm.Managed(), r => r.Custom && r.State == "Running");
            var actions = Visuals<Button>(window.ManagerRows).Single(b =>
                b.Content as string == "•••" && b.DataContext is WritingViewModel.AgentRow { State: "Queued" });
            Click(actions);
            var menu = actions.ContextMenu!;
            Assert.True(menu.IsOpen);
            var cancel = menu.Items.Cast<MenuItem>().Single(i => (string)i.Header == "Cancel task");
            Assert.True(cancel.IsEnabled);
            cancel.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.IsOpen = false;
            Assert.Equal(Failure.Cancelled, (await queued.WaitAsync(Wait)).Failure);
            Assert.False(running.Token.IsCancellationRequested);
            running.Finish();
            await jobInFlight;
            await vm.Reload();
        }
        finally { window.EndSession(); window.Close(); }
    });
}
