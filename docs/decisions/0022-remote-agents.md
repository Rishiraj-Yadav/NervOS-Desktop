# 0022 | Temporary remote text agents

**Context.** The user explicitly requested E9 after E3–E8. This extends the original MVP exclusion only for an outbound, user-approved remote text session. Each network test needs separate approval in the UI. The implementation and tests do not authorize a live operator trial, a service or a public SDK listener.

**Decision.** Keep one gateway and the existing v1 task frames. Local registration and the local parser accept loopback addresses only. A distinct remote action accepts an operator-provided public IPv4 literal on port 443 with a full certificate pin. The client uses one direct TLS connection. Only the exact reviewed endpoint and pin identify a remote agent. Authenticate the server before any application data. Require a separate one-time pairing secret on the channel, grant only reviewed text, progress, result and optional cooperative cancellation, and expire access after ten minutes.

**Threats.** A pasted address can point to a hostile operator. An attacker can copy a display name. Check the pin through an independent channel. Reject special-use addresses and alternate spellings. No DNS lookup or redirect can change the destination. Pinning checks key possession and validity dates. It cannot attest to operator behavior or check for a compromised pin through PKI revocation. Require a fresh check for any change. Retain no credential for later use.

**Alternatives.** Exposing the loopback SDK would carry over its short code and local trust assumptions. Supporting generic HTTP URLs would introduce routing and redirect decisions. Long-lived bearer tokens would require persistent credential management. A dedicated short-lived channel fits the existing single-agent model.

**Consequences.** A compatible external operator must implement [the remote requirements](../remote-agents.md). Remote billing, tools and retention are outside desktop enforcement. Persist a distinct digest of the endpoint and pin with the local task metadata and successful output. Disconnect, timeout, privacy changes and late completion follow the existing uncertain-outcome policy. Never reconnect, replay or route elsewhere. No new dependency, migration or executable host.

**Checks.** [E9-01–06](../testing.md#e9-remote-agents). Extends 0016–0018. No earlier decision is superseded.
