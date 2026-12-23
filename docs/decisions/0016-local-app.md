# 0016 · Pair one local text agent

The user explicitly requested E3 after the E2 handoff identified its new connection boundary. This extends the original external control exclusion only for one user-entered local text companion. No discovery, process launch, remote endpoint, SDK or general plugin execution. Supersedes no earlier decision.

## Threat model and decision

A process can replace a listener, lie about its name or capabilities, request a redirect or lose a submission acknowledgement. Accept only a literal loopback pairing address copied from a trusted app. Pin its certificate before sending any application bytes. Use one TLS stream, an expiring challenge, a code shown in that app and explicit confirmation. Reject changed identities, versions and capabilities. The channel is the grant. Disconnect, suspension, local-only and exit invalidate it. Never send model keys or existing drafts. The other app can retain text, use the network or incur charges independently.

## Alternatives and consequences

Plain loopback HTTP cannot authenticate a replacement listener. A persistent bearer token would require long-lived secret storage. A dedicated TLS session avoids redirects, automatic reconnection and HTTP retries. Require fresh review and use a single attempt with distinct local and external IDs. Persist only task metadata including public certificate fingerprint, session and correlation IDs, status and successful plain text result. An interrupted attempt stays uncertain. Never replay. E3 supports text, progress and results. Cancellation and recovery queries after disconnect are outside v1.

Verify with synthetic loopback and lifecycle tests in [testing](../testing.md#e3-local-application).
