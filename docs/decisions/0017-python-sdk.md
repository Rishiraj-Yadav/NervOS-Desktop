# 0017 · Python agent integration

Accepted for E4 at the user's request. Extends [0016](0016-local-app.md) with one optional cancellation capability. No decisions superseded.

## Context

Developers need a supported way to connect a Python handler, verify interoperability independently and let a user stop cooperative work.

## Decision

Ship source for a separately started Python package and a model-free example. Use the existing pinned, reviewed text session. Bind cancellation to the advertised scope, live session and accepted task. Preserve completed results when completion wins. Require an explicit acknowledgement for a cancelled outcome. Observe idle disconnects on the existing channel.

## Alternatives and consequences

Embedding Python or running arbitrary scripts from Desktop would grant code execution inside the product boundary. Process termination could destroy unrelated work. The developer owns the external runtime and its permissions. Cancellation is cooperative. Each SDK start has a fresh certificate so a new session cannot inherit history by name. Original v1 companions continue to work with the base scope. Older clients reject the extended scope.

No new desktop runtime dependency, schema migration, worker, discovery or reconnect service. See [E4 tests](../testing.md#e4-python-integration).
