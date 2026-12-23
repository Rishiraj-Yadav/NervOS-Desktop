using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using NervOS.Application.Ports;
using NervOS.Infrastructure.Providers;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    private sealed class GoogleFixture : HttpMessageHandler
    {
        public int Calls;
        public string Email = "demo@example.test";
        public string Scope = GoogleSignIn.Scope;
        public string? Challenge;
        public bool WrongState;
        public bool Denied;
        public bool Redirect;
        public string? Query;
        public Task Callback = Task.CompletedTask;

        public void Open(Uri url)
        {
            Assert.Equal("accounts.google.com", url.Host);
            var query = HttpUtility.ParseQueryString(url.Query);
            Assert.Equal("S256", query["code_challenge_method"]);
            Assert.Equal(GoogleSignIn.Scope, query["scope"]);
            Challenge = query["code_challenge"];
            var redirect = new Uri(query["redirect_uri"]!);
            Assert.Equal("127.0.0.1", redirect.Host);
            var state = WrongState ? "wrong" : query["state"];
            Callback = ReturnAsync(new Uri(redirect, "?state=" + state + (Denied ? "&error=access_denied" : "&code=temporary")));
        }

        private static async Task ReturnAsync(Uri redirect)
        {
            using var browser = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
            var page = await browser.GetStringAsync(redirect);
            Assert.DoesNotContain("temporary", page);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            var url = request.RequestUri!;
            Assert.Equal("https", url.Scheme);
            static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value)) };
            if (url.Host == "oauth2.googleapis.com")
            {
                Assert.Null(request.Headers.Authorization);
                var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(token));
                if (form["grant_type"] == "authorization_code")
                {
                    Assert.Equal("temporary", form["code"]);
                    var hash = SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]!));
                    Assert.Equal(Challenge, Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
                }
                else Assert.Equal("fake-refresh", form["refresh_token"]);
                return Json(new { scope = Scope, access_token = "fake-access", token_type = "Bearer", refresh_token = "fake-refresh" });
            }
            Assert.Equal("gmail.googleapis.com", url.Host);
            Assert.Equal("Bearer fake-access", request.Headers.Authorization!.ToString());
            Assert.Equal(HttpMethod.Get, request.Method);
            if (Redirect) return new(HttpStatusCode.Found);
            switch (url.Segments.Last())
            {
                case "profile": return Json(new { emailAddress = Email });
                case "messages":
                    Query = HttpUtility.ParseQueryString(url.Query)["q"];
                    return Json(new { messages = Enumerable.Range(1, 7).Select(id => new { id = id.ToString() }) });
                default:
                    Assert.DoesNotContain("body", url.Query);
                    return Json(new { snippet = "Sample &amp; Test\nText", payload = new { headers = new[] { new { name = "subject", value = "Test" } } } });
            }
        }
    }

    [Fact]
    public void GmailSetupAcceptsDesktopOnlyAndProtectsRegistration()
    {
        var path = Path.Combine(root, "demo.json");
        using var client = new GmailClient(root, "", "", _ => throw new InvalidOperationException(), new GoogleFixture());
        File.WriteAllText(path, """{"web":{"client_id":"invalid"}}""");
        Assert.Throws<KeyNotFoundException>(() => client.Configure(path));
        Assert.False(client.Configured);
        File.WriteAllText(path, """{"installed":{"client_id":"123-test.apps.googleusercontent.com","client_secret":"demo-key","token_uri":"https://invalid.example"}}""");
        client.Configure(path);
        Assert.True(client.Configured);
        Assert.Null(client.Account);
        var saved = File.ReadAllBytes(Path.Combine(root, "Credentials", "gmail.bin.app"));
        Assert.DoesNotContain("demo-key", Encoding.UTF8.GetString(saved));
        Assert.Throws<InvalidDataException>(() => client.Configure(path));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task GmailRejectsWrongStateDenialOrExtraScopes(bool wrongState, bool denied)
    {
        var google = new GoogleFixture { WrongState = wrongState, Denied = denied, Scope = GoogleSignIn.Scope + " other" };
        using var mail = new GmailClient(root, "test", "", google.Open, google);
        await Assert.ThrowsAsync<GmailAuthorizationException>(() => mail.ConnectAsync(default).WaitAsync(Wait));
        await google.Callback;
        Assert.Equal(wrongState || denied ? 0 : 1, google.Calls);
        Assert.Null(mail.Account);
    }

    [Fact]
    public async Task GmailUsesProtectedGrantAndVerifiesIdentityBeforeSearch()
    {
        var google = new GoogleFixture();
        using (var mail = new GmailClient(root, "test", "", google.Open, google))
        {
            var pending = await mail.ConnectAsync(default).WaitAsync(Wait);
            await google.Callback;
            Assert.Null(mail.Account);
            pending.Save();
            var bytes = File.ReadAllBytes(Path.Combine(root, "Credentials", "gmail.bin"));
            Assert.DoesNotContain("fake-refresh", Encoding.UTF8.GetString(bytes));
            Assert.DoesNotContain(google.Email, Encoding.UTF8.GetString(bytes));
        }
        using var other = new GmailClient(root, "different", "", _ => throw new InvalidOperationException(), new GoogleFixture());
        Assert.Null(other.Account);
        var next = new GoogleFixture();
        using var restored = new GmailClient(root, "test", "", next.Open, next);
        Assert.Equal(next.Email, restored.Account);
        const string query = "is:unread & test+#";
        var preview = await restored.SearchAsync(query, default);
        Assert.Equal(query, next.Query);
        Assert.Contains("Sample & Test Text", preview);
        Assert.Equal(8, next.Calls);
        next.Email = "other@example.test";
        await Assert.ThrowsAsync<GmailAuthorizationException>(() => restored.SearchAsync(query, default));
        Assert.Equal(10, next.Calls);
        next.Redirect = true;
        await Assert.ThrowsAsync<InvalidDataException>(() => restored.SearchAsync(query, default));
        restored.Forget();
        Assert.False(File.Exists(Path.Combine(root, "Credentials", "gmail.bin")));
    }
}
