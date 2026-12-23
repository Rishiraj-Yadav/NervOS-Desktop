using System.Net;
using System.Text.Json;
using NervOS.Core.Writing;
using NervOS.Infrastructure.Providers;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed class CloudClientTests
{
    private sealed class Transport(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task OnlyChosenServiceReceivesExactReview(int index)
    {
        var model = Destination.Supported[index];
        var review = new Review(new Connection(Guid.NewGuid(), model, false), "A paragraph.\nLine 2.");
        var gemini = model.Provider == Provider.Gemini;
        var url = gemini ? "https://generativelanguage.googleapis.com/v1beta/models/" : "https://api.openai.com/v1/models/";
        var transport = new Transport(async request =>
        {
            Assert.Equal("synthetic", gemini ? request.Headers.GetValues("x-goog-api-key").Single() :
                request.Headers.Authorization!.Parameter);
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal(url + model.Model, request.RequestUri!.AbsoluteUri);
                Assert.Null(request.Content);
                return Json(gemini
                    ? JsonSerializer.Serialize(new { name = "models/" + model.Model, supportedGenerationMethods = new[] { "generateContent" } })
                    : JsonSerializer.Serialize(new { id = model.Model }));
            }

            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(gemini ? url + model.Model + ":generateContent" : "https://api.openai.com/v1/responses",
                request.RequestUri!.AbsoluteUri);
            var body = await request.Content!.ReadAsStringAsync();
            Assert.DoesNotContain("synthetic", body);
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (gemini)
            {
                Assert.Equal(review.Text, root.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
                Assert.Equal(Review.Instructions, root.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
                Assert.Equal(Review.MaxOutputTokens, root.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
                Assert.Equal("MINIMAL", root.GetProperty("generationConfig").GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString());
                return Json("""{"usageMetadata":{"promptTokenCount":20,"candidatesTokenCount":8,"thoughtsTokenCount":3},"candidates":[{"finishReason":"STOP","content":{"parts":[{"thought":true,"text":"hidden"},{"text":"Rewrite"}]}}]}""");
            }
            Assert.False(root.GetProperty("store").GetBoolean());
            Assert.Equal(model.Model, root.GetProperty("model").GetString());
            Assert.Equal(review.Text, root.GetProperty("input").GetString());
            Assert.Equal(Review.Instructions, root.GetProperty("instructions").GetString());
            Assert.Equal(Review.MaxOutputTokens, root.GetProperty("max_output_tokens").GetInt32());
            return Json("""{"usage":{"input_tokens":20,"output_tokens":11},"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Rewrite"}]}]}""");
        });
        using var client = new CloudClient(transport);
        Assert.Equal(Failure.None, await client.TestAsync("synthetic", model, default));
        var reply = await client.WriteAsync("synthetic", review, default);
        Assert.Equal(Failure.None, reply.Failure);
        Assert.Equal("Rewrite", reply.Text);
        Assert.Equal(new Tokens(20, 11), reply.Usage);
        Assert.Equal(2, transport.Count);
    }

    [Theory]
    [InlineData(401, Failure.AccessDenied)]
    [InlineData(429, Failure.RateLimited)]
    [InlineData(307, Failure.Uncertain)]
    [InlineData(500, Failure.Server)]
    [InlineData(503, Failure.Overloaded)]
    [InlineData(200, Failure.Malformed)]
    [InlineData(-1, Failure.Timeout)]
    [InlineData(-2, Failure.Network)]
    public async Task NoRetryOrRawError(int code, Failure expected)
    {
        var transport = new Transport(_ => code switch
        {
            -1 => throw new TaskCanceledException("sensitive"),
            -2 => throw new HttpRequestException("sensitive"),
            _ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent("sensitive") })
        });
        using var client = new CloudClient(transport);
        var review = new Review(new Connection(Guid.NewGuid(), Destination.Supported[2], false), "Text");
        var reply = await client.WriteAsync("synthetic", review, default);
        Assert.Equal(expected, reply.Failure);
        Assert.Null(reply.Text);
        Assert.Equal(1, transport.Count);
    }
}
