using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Providers;

public sealed class OllamaClient : ILocalModels, IDisposable
{
    private static readonly Uri Loopback = new("http://127.0.0.1:11434/");
    private readonly HttpClient client;

    public OllamaClient() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ActivityHeadersPropagator = null,
        PooledConnectionLifetime = TimeSpan.Zero,
        ConnectTimeout = TimeSpan.FromSeconds(3)
    }, Loopback)
    { }

    internal OllamaClient(HttpMessageHandler handler, Uri endpoint)
    {
        if (endpoint.OriginalString != Loopback.AbsoluteUri) throw new ArgumentException("Only the fixed Ollama endpoint is allowed.");
        client = new HttpClient(handler) { BaseAddress = Loopback, Timeout = TimeSpan.FromSeconds(150), MaxResponseContentBufferSize = 4_194_304 };
    }

    public void Dispose() => client.Dispose();

    private sealed class Blocked(Failure failure) : Exception
    {
        public Failure Failure { get; } = failure;
    }

    private async Task<JsonElement> Send(string path, object? body, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, new Uri(Loopback, path));
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
            await request.Content.LoadIntoBufferAsync(256_000, token).ConfigureAwait(false);
        }
        using var response = await client.SendAsync(request, token).ConfigureAwait(false);
        if ((int)response.StatusCode is >= 300 and < 400) throw new Blocked(Failure.LocalUnverified);
        if (!response.IsSuccessStatusCode) throw new Blocked(path switch
        {
            "api/status" => Failure.LocalUnverified,
            "api/chat" => Failure.Uncertain,
            _ => Failure.LocalUnavailable
        });
        var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        return JsonSerializer.Deserialize<JsonElement>(bytes);
    }

    private static bool IsLocal(JsonElement item) =>
        !item.TryGetProperty("remote_host", out _) && !item.TryGetProperty("remote_model", out _) &&
        !item.TryGetProperty("error", out _);

    private static bool CanComplete(JsonElement item) =>
        item.TryGetProperty("capabilities", out var caps) &&
        caps.EnumerateArray().Any(c => c.GetString() == "completion");

    private async Task CheckServer(CancellationToken token)
    {
        var status = await Send("api/status", null, token).ConfigureAwait(false);
        if (!status.GetProperty("cloud").GetProperty("disabled").GetBoolean())
            throw new Blocked(Failure.LocalUnverified);
    }

    private async Task<LocalCatalog> List(CancellationToken token)
    {
        await CheckServer(token).ConfigureAwait(false);
        var tags = await Send("api/tags", null, token).ConfigureAwait(false);
        var entries = tags.GetProperty("models");
        if (entries.GetArrayLength() == 0) return new(Failure.NoModels, []);
        var models = new List<Destination>();
        foreach (var item in entries.EnumerateArray())
        {
            if (!IsLocal(item) || !CanComplete(item) ||
                !item.TryGetProperty("details", out var details) ||
                !details.TryGetProperty("format", out var format) || format.GetString() != "gguf" ||
                !item.TryGetProperty("digest", out var digest) ||
                !item.TryGetProperty("name", out var name) || name.GetString() != item.GetProperty("model").GetString())
                continue;
            var model = new Destination(Provider.Ollama, name.GetString() ?? "", digest.GetString());
            if (model.IsSupported) models.Add(model);
        }
        return models.Count == 0 ? new(Failure.LocalUnverified, []) : new(Failure.None, models.AsReadOnly());
    }

    private static bool InvalidMetadata(Exception e) => e is JsonException or InvalidOperationException
        or KeyNotFoundException or FormatException or OverflowException;

    public async Task<LocalCatalog> DiscoverAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try { return await List(deadline.Token).ConfigureAwait(false); }
        catch (Blocked e) { return new(e.Failure, []); }
        catch (OperationCanceledException) { return new(token.IsCancellationRequested ? Failure.Cancelled : Failure.LocalUnavailable, []); }
        catch (Exception e) when (InvalidMetadata(e)) { return new(Failure.LocalUnverified, []); }
        catch (Exception e) when (e is HttpRequestException or IOException) { return new(Failure.LocalUnavailable, []); }
    }

    public async Task<Reply> GenerateAsync(Review review, CancellationToken token)
    {
        var target = review.Connection.Target;
        if (!target.Local || !target.IsSupported) return new(Failure.LocalUnverified);
        var catalog = await DiscoverAsync(token).ConfigureAwait(false);
        if (catalog.Failure != Failure.None) return new(catalog.Failure);
        if (!catalog.Models.Contains(target)) return new(Failure.LocalUnverified);

        var model = target.Model + ":local";
        bool submitted = false;
        try
        {
            var info = await Send("api/show", new { model }, token).ConfigureAwait(false);
            if (!IsLocal(info) || !CanComplete(info) || info.GetProperty("details").GetProperty("format").GetString() != "gguf")
                return new(Failure.LocalUnverified);

            var metadata = info.GetProperty("model_info");
            var architecture = metadata.GetProperty("general.architecture").GetString();
            var max = metadata.GetProperty(architecture + ".context_length").GetInt32();
            if (info.TryGetProperty("serving_context_length", out var serving)) max = Math.Min(max, serving.GetInt32());
            // Reserve space for the chat template and output. Never ask Ollama to truncate the reviewed input.
            const int output = 1024;
            var needed = Encoding.UTF8.GetByteCount(review.Prompt) + Encoding.UTF8.GetByteCount(review.Text) + 512 + output;
            if (needed > max) return new(Failure.Limit);

            await CheckServer(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            submitted = true;
            var answer = await Send("api/chat", new
            {
                model,
                stream = false,
                truncate = false,
                options = new { num_ctx = Math.Min(max, Math.Max(4096, needed)), num_predict = output },
                messages = new[] { new { role = "system", content = review.Prompt }, new { role = "user", content = review.Text } }
            }, token).ConfigureAwait(false);
            if (!IsLocal(answer) || !answer.GetProperty("done").GetBoolean()) return new(Failure.Uncertain);
            if (answer.GetProperty("done_reason").GetString() != "stop") return new(Failure.Limit);
            var message = answer.GetProperty("message");
            if (message.GetProperty("role").GetString() != "assistant" || message.TryGetProperty("tool_calls", out _))
                return new(Failure.Malformed);
            var text = message.GetProperty("content").GetString();
            var usage = new Tokens(CloudClient.Count(answer, "prompt_eval_count"), CloudClient.Count(answer, "eval_count"));
            return string.IsNullOrWhiteSpace(text) ? new(Failure.Empty, usage: usage) : new(Failure.None, text, usage: usage);
        }
        catch (Blocked e) { return new(e.Failure); }
        catch (OperationCanceledException) { return new(token.IsCancellationRequested ? Failure.Cancelled : Failure.Timeout); }
        catch (Exception e) when (InvalidMetadata(e)) { return new(submitted ? Failure.Malformed : Failure.LocalUnverified); }
        catch (Exception e) when (e is HttpRequestException or IOException) { return new(submitted ? Failure.Network : Failure.LocalUnavailable); }
    }
}
