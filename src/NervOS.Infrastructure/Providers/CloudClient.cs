using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Providers;

public sealed class CloudClient : ICloud, IDisposable
{
    private readonly HttpClient client;

    public CloudClient() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.Zero,
        ActivityHeadersPropagator = null
    })
    { }

    internal CloudClient(HttpMessageHandler handler)
    {
        client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(150),
            MaxResponseContentBufferSize = 1_048_576
        };
    }

    public void Dispose() => client.Dispose();

    public async Task<Failure> TestAsync(string key, Destination target, CancellationToken token) =>
        (await Send(key, target, null, token).ConfigureAwait(false)).Failure;

    public Task<Reply> WriteAsync(string key, Review review, CancellationToken token) =>
        Send(key, review.Connection.Target, review, token);

    private async Task<Reply> Send(string key, Destination target, Review? review, CancellationToken token)
    {
        if (!Destination.Supported.Contains(target)) return new(Failure.ModelUnavailable);
        bool gemini = target.Provider == Provider.Gemini;
        bool check = review == null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (check) deadline.CancelAfter(TimeSpan.FromSeconds(30));
        string endpoint = gemini
            ? $"https://generativelanguage.googleapis.com/v1beta/models/{target.Model}" + (check ? "" : ":generateContent")
            : "https://api.openai.com/v1/" + (check ? $"models/{target.Model}" : "responses");

        try
        {
            using var request = new HttpRequestMessage(check ? HttpMethod.Get : HttpMethod.Post, endpoint);
            if (gemini) request.Headers.Add("x-goog-api-key", key);
            else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);

            if (review != null)
            {
                request.Content = gemini ? JsonContent.Create(new
                {
                    systemInstruction = new { parts = new[] { new { text = review.Prompt } } },
                    contents = new[] { new { role = "user", parts = new[] { new { text = review.Text } } } },
                    generationConfig = new
                    {
                        maxOutputTokens = Review.MaxOutputTokens,
                        candidateCount = 1,
                        thinkingConfig = new { thinkingLevel = "MINIMAL" }
                    }
                }) : JsonContent.Create(new
                {
                    model = target.Model,
                    instructions = review.Prompt,
                    input = review.Text,
                    max_output_tokens = Review.MaxOutputTokens,
                    store = false
                });
                await request.Content.LoadIntoBufferAsync(200_000, token).ConfigureAwait(false);
            }

            using var response = await client.SendAsync(request, deadline.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return new(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => Failure.AccessDenied,
                    HttpStatusCode.NotFound => Failure.ModelUnavailable,
                    HttpStatusCode.TooManyRequests => Failure.RateLimited,
                    HttpStatusCode.RequestEntityTooLarge => Failure.Limit,
                    HttpStatusCode.BadRequest => check ? Failure.AccessDenied : Failure.Refused,
                    HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => Failure.Timeout,
                    HttpStatusCode.ServiceUnavailable => Failure.Overloaded,
                    _ when (int)response.StatusCode >= 500 => Failure.Server,
                    _ => check ? Failure.Unavailable : Failure.Uncertain
                });

            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
            var root = doc.RootElement;
            if (check)
            {
                var available = gemini
                    ? root.GetProperty("name").GetString() == "models/" + target.Model &&
                      root.GetProperty("supportedGenerationMethods").EnumerateArray().Any(m => m.GetString() == "generateContent")
                    : root.GetProperty("id").GetString() == target.Model;
                return new(available ? Failure.None : Failure.ModelUnavailable);
            }
            var reply = gemini ? Gemini(root) : OpenAI(root);
            if (!root.TryGetProperty(gemini ? "usageMetadata" : "usage", out var usage)) return reply;
            var input = Count(usage, gemini ? "promptTokenCount" : "input_tokens");
            var output = Count(usage, gemini ? "candidatesTokenCount" : "output_tokens");
            if (gemini && usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("thoughtsTokenCount", out _))
            {
                var total = (long?)output + Count(usage, "thoughtsTokenCount");
                output = total <= int.MaxValue ? (int?)total : null;
            }
            return new(reply.Failure, reply.Text, usage: new(input, output));
        }
        catch (OperationCanceledException) { return new(token.IsCancellationRequested ? Failure.Cancelled : Failure.Timeout); }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            return new(check ? Failure.Unavailable : Failure.Network);
        }
        catch (Exception e) when (e is JsonException or
            KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            return new(check ? Failure.Unavailable : Failure.Malformed);
        }
    }

    internal static int? Count(JsonElement usage, string name) =>
        usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count >= 0 ? count : null;

    private static Reply Gemini(JsonElement root)
    {
        if (root.TryGetProperty("promptFeedback", out var feedback) && feedback.TryGetProperty("blockReason", out _))
            return new(Failure.Refused);
        var candidates = root.GetProperty("candidates");
        if (candidates.GetArrayLength() == 0) return new(Failure.Empty);
        var candidate = candidates[0];
        var reason = candidate.GetProperty("finishReason").GetString();
        if (reason != "STOP") return new(reason == "MAX_TOKENS" ? Failure.Limit : Failure.Refused);
        var parts = candidate.GetProperty("content").GetProperty("parts").EnumerateArray();
        return Output(string.Concat(parts.Where(p => !p.TryGetProperty("thought", out var hidden) || !hidden.GetBoolean())
            .Select(p => p.GetProperty("text").GetString())));
    }

    private static Reply OpenAI(JsonElement root)
    {
        var status = root.GetProperty("status").GetString();
        if (status != "completed") return new(status == "incomplete" ? Failure.Limit : Failure.Uncertain);
        var blocks = root.GetProperty("output").EnumerateArray()
            .Where(item => item.GetProperty("type").GetString() == "message")
            .SelectMany(message => message.GetProperty("content").EnumerateArray()).ToArray();
        if (blocks.Any(b => b.GetProperty("type").GetString() == "refusal")) return new(Failure.Refused);
        return Output(string.Concat(blocks.Where(b => b.GetProperty("type").GetString() == "output_text")
            .Select(b => b.GetProperty("text").GetString())));
    }

    private static Reply Output(string text) =>
        string.IsNullOrWhiteSpace(text) ? new(Failure.Empty) : new(Failure.None, text);
}
