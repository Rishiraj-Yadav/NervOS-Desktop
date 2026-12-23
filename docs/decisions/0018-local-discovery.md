# 0018 · Local discovery and adapters

Accepted for E5 at the user's request. Extends decisions 0016 and 0017. No decisions superseded.

## Context

A user wants to find a cooperating app without guessing a URL or granting access. The original MVP excluded discovery. E5 authorizes explicit local listings and individual adapters. It leaves remote agents, packages, automatic launch and unattended work outside scope.

## Decision

Read at most sixteen named, bounded Windows session mappings when the user refreshes. Treat names and addresses as untrusted suggestions. Keep the approved text protocol and the manual path. Compare the listing name again at test time. Separate Ollama and MCP setup from pairing. No new desktop dependency, SQLite changes, network discovery or persistent registry.

Use the existing Python SDK for framework and local HTTPS adaptation. Provide a Node implementation of the documented local text endpoint. The developer runs these outside Desktop. The HTTPS credential stays between the operator, API and bridge. No additional authority passes via discovery.

## Alternatives and consequences

Scanning ports or processes reveals unrelated applications. Persistent address files can become stale and require filesystem trust decisions. Session mappings disappear when the last handle closes. Slots can be occupied or spoofed by another local process. Users must compare the entire address with their trusted application. Manual paste remains available. JavaScript needs a separate bridge and external apps retain their own permissions. See [E5-01–05](../testing.md#e5-local-discovery).
