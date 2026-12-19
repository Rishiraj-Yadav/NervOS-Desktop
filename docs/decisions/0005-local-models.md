# 0005 · Local profiles and Ollama

M3 · Supersedes none. The single cloud connection from [0004](0004-cloud.md) remains optional.

## Context and alternatives

An Ollama server on loopback can route work to a hosted model. A loopback address or a model name alone gives insufficient evidence for local-only operation. A configurable provider URL would also expand the network boundary.

## Decision

Core validates text profiles. Application binds a review to instructions, profile version and destination. It checks privacy before cloud tests and dispatch, and cancels outstanding cloud work when local-only is enabled. Infrastructure stores profile versions and historical labels separately. Local discovery produces a session revision and requires no credential.

Use a fixed IPv4 loopback client with redirects and proxies disabled. Require cloud-disabled status, local model metadata and a matching digest. Request the explicit local source. See the [provider contract](../providers.md#local-ollama), Ollama [status client](https://github.com/ollama/ollama/blob/v0.40.24/api/client.go), [model listing](https://github.com/ollama/ollama/blob/v0.40.24/server/model_list.go) and [source selection](https://github.com/ollama/ollama/blob/v0.40.24/internal/modelref/modelref.go).

## Consequences

Missing metadata or a changed digest blocks the task. Older runtimes may be incompatible. The app trusts the separate local process to report accurately and cannot control its network access or recall a request already sent. [T09–T11](../testing.md) cover profile lifecycle, offline execution and privacy. [Status](../status.md) tracks the outstanding live check.
