using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Agents;
using NervOS.Core.Writing;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Providers;
using NervOS.Infrastructure.Security;
using Xunit;
using static NervOS.IntegrationTests.CandidateAccessibilityTests;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{

    private sealed class FakeMail : IGmail, IGmailLogin
    {
        public void Configure(string path) => throw new InvalidOperationException();
        public bool Configured => true;
        public string? Account { get; private set; }
        public int Calls;
        public TaskCompletionSource<string>? Response;
        public TaskCompletionSource<IGmailLogin>? Login;
        public Task<IGmailLogin> ConnectAsync(CancellationToken token) => Login?.Task ?? Task.FromResult<IGmailLogin>(this);
        public void Save() => Account = "demo@example.test";
        public void Forget() => Account = null;
        public Task<string> SearchAsync(string query, CancellationToken token)
        {
            Calls++;
            return Response?.Task ?? Task.FromResult("1. Project review\nFrom: Taylor <demo@example.test>\nPlease review the notes before Friday.\n\n2. Meeting moved\nFrom: Sam <sam@example.test>\nThe meeting starts at 10 on Monday.");
        }
    }

    [Fact]
    public async Task PluginChecksConsentAndRejectsLateResponses()
    {
        var mail = new FakeMail { Login = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var engine = new AgentEngine(store, new WindowsCredentials(root), cloud, gmail: mail);
        engine.Restore();
        var plugins = engine.Plugins;
        var agent = new ToolAgent(Template.Document);
        await plugins.ConnectAsync(false);
        Assert.Null(plugins.Account);
        var connect = plugins.ConnectAsync(true);
        engine.Models.SetLocalOnly(true);
        mail.Login.SetResult(mail);
        await connect;
        Assert.Null(plugins.Account);
        await plugins.ConnectAsync(true);
        Assert.Null(plugins.Account);
        engine.Models.SetLocalOnly(false);
        await plugins.ConnectAsync(true);
        var account = Assert.IsType<string>(plugins.Account);
        await plugins.SearchAsync(agent, account, "in:inbox", false);
        await plugins.SearchAsync(agent, "other", "in:inbox", true);
        await plugins.SearchAsync(agent, account, " ", true);
        await plugins.SearchAsync(ToolAgent.Organizer, account, "in:inbox", true);
        Assert.Equal(0, mail.Calls);
        foreach (var action in new Action[] { () => engine.Tasks.Suspend(), () => engine.Models.SetLocalOnly(true),
            () => engine.Tools.SetPermission(agent, ToolRegistry.External, ToolPermission.Denied), () => plugins.Disconnect() })
        {
            mail.Response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var run = plugins.SearchAsync(agent, account, "in:inbox", true);
            Assert.True(plugins.Working);
            action();
            mail.Response.SetResult("private");
            await run;
            Assert.Empty(plugins.Preview(agent));
            engine.Models.SetLocalOnly(false);
            engine.Tools.SetPermission(agent, ToolRegistry.External, ToolPermission.Ask);
        }
        Assert.Equal(4, mail.Calls);
        Assert.Null(plugins.Account);
        Assert.Equal(0, cloud.Submissions);
    }

    [Fact]
    public Task PluginDesktopJourney() => TrayJourneyTests.OnDispatcher(async () =>
    {
        var mail = new FakeMail();
        var engine = new AgentEngine(store, new WindowsCredentials(root), cloud, gmail: mail);
        var appearance = new Appearance(new SqlitePreferences(root));
        var vm = new WritingViewModel(engine);
        await vm.InitializeAsync();
        vm.Draft = "Native draft must stay private";
        var shell = new ShellViewModel(appearance, await appearance.LoadAsync(), vm);
        var window = new MainWindow(shell) { Height = 830 };
        static void Click(Button button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Capture(string name)
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            var tabs = window.Tabs;
            var scroll = Visuals<ScrollViewer>(tabs).First(v => v.Name == "Page");
            window.UpdateLayout();
            Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
            var image = new RenderTargetBitmap((int)tabs.ActualWidth, (int)tabs.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(tabs);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "E10"));
            using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
            encoder.Save(file);
        }
        try
        {
            window.Show();

            await vm.ConnectAsync("synthetic", false);
            window.Plugins.IsSelected = true;
            await Capture("Directory");
            Assert.False(vm.MailLinked);
            Click(window.GmailConnect);
            await Capture("Connected");
            Assert.True(vm.MailLinked);
            vm.ConnectedOnly = true;
            Assert.False(vm.ShowMcp);
            Assert.True(vm.ShowMail);
            vm.ConnectedOnly = false;
            vm.PluginFilter = "gmail";
            Assert.False(vm.ShowMcp);
            Assert.True(vm.ShowMail);
            vm.PluginFilter = "";
            Click(window.GmailSearchButton);
            await Capture("Preview");
            Assert.True(vm.HasMail);
            vm.MailAgent = vm.Choices.First(x => x.Template == Template.Writing);
            Assert.False(vm.HasMail);
            vm.MailAgent = vm.Choices.First(x => x.Template == Template.Document);
            Click(window.GmailSearchButton);
            Assert.True(vm.HasMail);
            vm.MailQuery = "is:unread";
            Assert.False(vm.HasMail);
            Click(window.GmailSearchButton);
            shell.ChangeTheme.Execute(null);
            await TrayJourneyTests.Until(() => !shell.Busy);
            window.Width = 700;
            window.UpdateLayout();
            window.GmailImport.BringIntoView();
            await Capture("Compact");
            window.ApplyTheme(true);
            await Capture("Contrast");
            window.ApplyTheme(false);
            Assert.Equal(0, cloud.Submissions);
            Assert.False(vm.UseMailPreview());
            Assert.Equal("Native draft must stay private", vm.Draft);
            vm.RemoveDocument();
            Assert.False(vm.HasDraft);
            Click(window.GmailImport);
            await Capture("Review");
            Assert.True(vm.Reviewing, vm.Message);
            Assert.False(vm.HasMail);
            Assert.Equal(Template.Document, vm.Current.Template);
            Assert.Contains("Project review", vm.ReviewedText);
            Assert.False(vm.CanSubmit);
            var input = vm.ReviewedText;
            vm.Consent = true;
            var submit = vm.SubmitAsync();
            var call = await cloud.Next();
            Assert.Equal(input, call.Input);
            call.Finish();
            await submit;
            Assert.Equal(1, cloud.Submissions);
            window.Plugins.IsSelected = true;
            vm.DisconnectMail();
            Assert.False(vm.MailLinked);
        }
        finally { window.EndSession(); window.Close(); await vm.Reload(); }
    });
}
