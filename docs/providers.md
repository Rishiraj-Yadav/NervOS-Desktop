# Provider boundary

The user chooses OpenAI or Google Gemini for the single active cloud connection. Local Ollama operates independently. No bundled model, implicit failover, model download or arbitrary remote endpoint.

## Local Ollama

Use a separately installed Ollama runtime with [cloud features disabled](https://docs.ollama.com/faq) (`OLLAMA_NO_CLOUD=1`, then restart Ollama) and an installed GGUF text model. In Settings, Check Ollama queries only `http://127.0.0.1:11434/`. The client disables redirects, proxies and cookies. Discovery requires cloud-disabled status and [installed model metadata](https://docs.ollama.com/api/tags) including a digest and completion capability. Each session needs a fresh check. Missing evidence blocks use, including on older runtimes.

Before submission the adapter repeats discovery, matches the selected digest, checks model details and context, then rechecks cloud status. One [chat request](https://docs.ollama.com/api/chat) uses the explicit local selector, disabled streaming and truncation, and a 1,024-token output budget. No cloud credentials participate. See [decision 0005](decisions/0005-local-models.md) for trust limits.

Local-only persists across restarts. It blocks cloud probes and generation, clears pending approval and requests cancellation of active cloud calls. An already dispatched request may still complete externally. Cloud choices come from a fixed catalog and require no network listing.

## M2 cloud contracts

Settings lists a curated set of text models. Test and connect makes one authenticated model metadata GET. It never submits a paragraph. A successful replacement creates a fresh revision and invalidates previous reviews. Access can change after testing.

- OpenAI uses [model retrieval](https://developers.openai.com/api/reference/resources/models/methods/retrieve/) at api.openai.com and the [Responses API](https://developers.openai.com/api/docs/guides/text) with storage disabled. The supported models are GPT-5.4 mini and nano. See [data controls](https://developers.openai.com/api/docs/guides/your-data).
- Gemini uses [model retrieval](https://ai.google.dev/api/models) at generativelanguage.googleapis.com, checks generateContent support and sends one [generateContent](https://ai.google.dev/api/generate-content) POST. The supported models are Gemini 3.1 Flash-Lite and 3.6 Flash. Google’s [terms](https://ai.google.dev/gemini-api/terms) describe unpaid service data use.

Each cloud submission accepts a maximum of 20,000 UTF-16 code units with the reviewed assistant instructions and a 4,096-token output budget. Model checks time out at 30 seconds and generation at 150 seconds. Responses are limited to 1 MiB. Gemini uses [minimal thinking](https://ai.google.dev/gemini-api/docs/thinking). Only final text is displayed. No tool calls, response continuation, automatic retries or fallback. Local deletion does not remove copies kept by a provider.

| Operation | Required contract |
|---|---|
| Check connection | User initiated. Disclose any billable probe. Confirm the provider responds and report the selected model's availability. |
| Select model | Persist provider and model identity. Increment the relevant connection revision when destination or authorization changes. |
| Prepare | Check ability to handle text, input budget, output reserve and connection policy. Display the exact content and model. |
| Submit | One bounded generation request per admitted task, with cancellation and timeout. No tool calls, hidden retry, redirects or fallback. |
| Normalize | Return inert text and optional reported usage, or a stable failure category. Never propagate raw response bodies to logs or UI errors. |

Cloud uses the official provider endpoint with platform certificate validation. Keep credentials at the adapter boundary. Local calls use a fixed loopback address with redirects and proxies disabled. A locally running service can itself communicate externally. Explain this limitation and restrict local-only usage to locally hosted models. Recheck provider-specific model identity support before claiming a model runs offline.

## Failure behavior

| Category | Visible recovery |
|---|---|
| Missing key, access refused or model unavailable | Reconnect or choose a model, then review again |
| Local service unavailable | Start local runtime, check installed model and retest |
| Limit exceeded | Shorten the input or select a compatible model |
| Rate limited | State the refusal and let the user initiate a new request later |
| Timeout, lost response or malformed success after dispatch | Warn the request may have been processed. No automatic repeat |
| Empty output | Explain there was no usable output. Offer a fresh reviewed run |

Before integration, verify current official provider contracts, SDK default retry behavior, model eligibility and data policies. Prefer a minimal typed adapter. Select package versions when the adapter is implemented. Fake providers must expose call counts and controlled completion to tests. Real credentials and paid traffic require separate authorization.
