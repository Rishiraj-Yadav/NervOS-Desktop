using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NervOS.Application.Settings;
using NervOS.Application.Writing;
using NervOS.Core.Settings;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed class CandidateAccessibilityTests
{
    internal static IEnumerable<T> Visuals<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match) yield return match;
            foreach (var item in Visuals<T>(child)) yield return item;
        }
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public Task RenderFivePagesAndReviewAtCandidateDpi(double scale) => TrayJourneyTests.OnDispatcher(async () =>
    {
        var root = Directory.CreateTempSubdirectory("NervOS-Dpi-").FullName;
        try
        {
            var preferences = new SqlitePreferences(root);
            preferences.Open();
            foreach (var theme in new[] { Theme.Light, Theme.Dark })
            {
                var cloud = new ControlledCloud();
                var vm = new WritingViewModel(new WritingSession(new WritingStore(root), new WindowsCredentials(root), cloud));
                await vm.InitializeAsync();
                await vm.ConnectAsync("synthetic", false);
                vm.Draft = "Synthetic fixture";
                vm.Prepare();
                vm.Consent = true;
                cloud.Response.SetResult(new(Failure.None, "Synthetic output"));
                await vm.SubmitAsync();
                Assert.NotEmpty(vm.Results);
                var window = new MainWindow(new ShellViewModel(new Appearance(preferences), theme, vm));
                try
                {
                    // A detached WPF visual can use an explicit DPI without changing the host display.
                    var tabs = (TabControl)window.Content;
                    window.Content = null;
                    tabs.DataContext = window.DataContext;
                    tabs.Resources = window.Resources;
                    var size = new Size(Math.Min(1000, 1600 / scale), Math.Min(660, 960 / scale));
                    foreach (var contrast in new[] { false, true })
                    {
                        window.ApplyTheme(contrast);
                        if (contrast)
                        {
                            Assert.Same(SystemColors.WindowBrush, tabs.Resources["Canvas"]);
                            Assert.Same(SystemColors.WindowTextBrush, tabs.Resources["Ink"]);
                            Assert.Same(SystemColors.HighlightTextBrush, tabs.Resources["OnAccent"]);
                        }
                        else
                        {
                            var canvas = (SolidColorBrush)tabs.Resources["Canvas"];
                            var ink = (SolidColorBrush)tabs.Resources["Ink"];
                            Assert.Equal(theme == Theme.Light, canvas.Color.R > ink.Color.R);
                        }
                        foreach (TabItem tab in tabs.Items)
                        {
                            tabs.SelectedItem = tab;
                            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Loaded);
                            if (tab == window.MyAgents)
                            {
                                vm.Draft = "Synthetic review";
                                vm.Prepare();
                                Assert.True(vm.Reviewing);
                            }
                            tabs.Measure(size);
                            tabs.Arrange(new Rect(size));
                            VisualTreeHelper.SetRootDpi(tabs, new DpiScale(scale, scale));
                            tabs.Measure(size);
                            tabs.Arrange(new Rect(size));
                            tabs.UpdateLayout();
                            var image = new RenderTargetBitmap((int)(size.Width * scale), (int)(size.Height * scale),
                                96 * scale, 96 * scale, PixelFormats.Pbgra32);
                            image.Render(tabs);
                            Assert.Equal(scale, VisualTreeHelper.GetDpi(tab).DpiScaleX);
                            Assert.Equal(5, Visuals<TabItem>(tabs).Count());
                            Assert.All(Visuals<TabItem>(tabs), t => Assert.True(t.TranslatePoint(new Point(0, t.ActualHeight), tabs).Y <= size.Height));
                            var scroll = Visuals<ScrollViewer>(tabs).First();
                            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
                            Assert.True(Visuals<Button>(tabs).Any(), $"No actions rendered on {tab.Header} at {scale}x in {theme}.");
                            foreach (var control in Visuals<Control>(tabs).Where(c => c is PasswordBox or ComboBox or TextBox))
                                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)), $"{tab.Header} has an unnamed input.");
                            foreach (var button in Visuals<Button>(tabs).Where(b => b.Content is string))
                            {
                                Assert.True(button.Focusable && button.IsTabStop);
                                var text = Visuals<TextBlock>(button).First();
                                Assert.Equal(((SolidColorBrush)tabs.Resources["OnAccent"]).Color, ((SolidColorBrush)text.Foreground).Color);
                                Assert.True(text.ActualWidth <= button.ActualWidth + 1, $"Clipped action on {tab.Header} at scale {scale}");
                            }
                        }
                    }
                }
                finally { window.EndSession(); window.Close(); }
            }
        }
        finally { Directory.Delete(root, true); }
    });
}
