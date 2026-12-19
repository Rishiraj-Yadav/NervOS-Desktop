# 0004 | Cloud provider choice

On 2026-12-19 the user approved adding Google Gemini alongside OpenAI after the M2 brief diverged from the OpenAI-only product plan. This extends the cloud provider list in the original scope. Decisions 0001–0003 remain in force.

Keep a single active connection. A successful model check replaces its revision and key. Credentials are bound to the provider, model and revision. Switching the selector clears the password field. Review and submission use exactly the active destination. An unavailable model requires explicit user action.

Use a small HTTP adapter with fixed endpoints. The [OpenAI .NET SDK](https://github.com/openai/openai-dotnet#automatically-retrying-errors) defaults to retries on some failures. The direct transport lets both providers share the same timeout, size limits and no-retry policy. Automatic fallback and simultaneous cloud profiles are excluded.

T05–T08 cover this decision. A live test on one provider does not qualify the other for release.
