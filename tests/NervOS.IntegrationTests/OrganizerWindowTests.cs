using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Settings;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class OrganizerTests
{
    [Fact]
    public Task DesktopPreviewMoveAndRestore() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(engine);
        await vm.InitializeAsync();
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 940 };
        static void Click(Button button)
        {
            Assert.True(button.IsEnabled && button.IsVisible, button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
            var tabs = window.Tabs;
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Phase14"));
            using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
            encoder.Save(file);
        }

        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            vm.Draft = "Preserved draft";
            await Capture("Directory");
            window.AgentQuery.Text = "organizer";
            Assert.True(Assert.Single(vm.Search("Organizer")).Organizer);
            Assert.Empty(window.Cards.Items);
            Click(window.OpenFiles);
            Click(window.MovePermission);
            Assert.False(window.PickMoves.IsEnabled);
            Click(window.MovePermission);
            Assert.True(window.PickMoves.IsEnabled);
            await Capture("Organizer");
            var files = new[] { Fixture("Lecture notes.pdf"), Fixture("Mountain.jpg"), Fixture("Budget.xlsx") };
            Assert.True(await vm.PreviewMovesAsync(files));
            window.Activity.IsSelected = true;
            await Capture("Preview");
            Assert.True(files.All(File.Exists));
            Assert.Equal("Approve and move", window.ApproveTool.Content);
            Click(window.ApproveTool);
            await TrayJourneyTests.Until(() => vm.Idle);
            Assert.Contains("Moved 3 of 3", vm.ToolOutput);
            Assert.True(files.All(p => !File.Exists(p)));
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            await Capture("Moved");
            Click(window.ReviewUndoButton);
            await TrayJourneyTests.Until(() => vm.Idle);
            await Capture("Undo");
            Assert.Equal("Move files back", window.ApproveTool.Content);
            Click(window.ApproveTool);
            await TrayJourneyTests.Until(() => vm.Idle);
            Assert.True(files.All(File.Exists));
            Assert.False(vm.CanRestore);
            Assert.Equal("Preserved draft", vm.Draft);
            Assert.Empty(vm.History);
            Assert.Equal(ToolOutcome.Completed, Tools.Decisions[0].Outcome);
        }
        finally { window.EndSession(); window.Close(); }
    });
}
