using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Settings;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class McpTests
{
    [Fact]
    public Task ExternalToolDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(engine);
        await vm.InitializeAsync();
        vm.Draft = "private draft";
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 940 };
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
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Phase16"));
            using var file = File.Create(Path.Combine(folder.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();
            window.MyAgents.IsSelected = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Click(window.ExternalShortcut);
            window.ServerInput.Text = Address;
            await Capture("Connect");
            Click(window.LoadExternal);
            await TrayJourneyTests.Until(() => vm.Idle);
            Assert.True(vm.HasServer);
            Click(window.ExternalReview);
            Assert.Contains("title", vm.FieldMessage);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            foreach (var control in Visuals<Control>(window.ExternalForm))
            {
                if (control.DataContext is not WritingViewModel.ExternalField input) continue;
                if (control is TextBox box) box.Text = Values()[input.Field.Name];
                if (control is ComboBox picker) picker.SelectedItem = Values()[input.Field.Name];
            }
            Visuals<ScrollViewer>(window.Tabs).First(v => v.Name == "Page").ScrollToEnd();
            Assert.Empty(vm.FieldMessage);
            await Capture("Inputs");
            Click(window.ExternalReview);
            await Capture("Review");
            Assert.True(window.Activity.IsSelected);
            Assert.Equal("Send to tool once", window.ApproveTool.Content);
            Assert.Equal(0, mock.Calls);
            Assert.DoesNotContain("private draft", vm.PendingTool!.Preview);
            Click(window.ApproveTool);
            await TrayJourneyTests.Until(() => vm.Idle);
            Assert.Equal("WORKSHOP PLANNING", vm.ToolOutput);
            Assert.Equal("private draft", vm.Draft);
            Assert.Equal(1, mock.Calls);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            await Capture("Result");
            Click(Visuals<Button>(window.ApprovalPanel).Single(b => b.Content as string == "Back to external tools"));
            await Capture("Narrow");
            Click(Visuals<Button>(window.ExternalPanel).Single(b => b.Content as string == "Disconnect"));
            Assert.False(vm.HasServer);
            Assert.Empty(vm.ExternalFields);
        }
        finally { window.EndSession(); window.Close(); }
    });
}
