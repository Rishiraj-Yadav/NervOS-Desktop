# Architecture decision log

The [approved plan](../../MVP-PLAN.md) sets product requirements. These decisions describe the Phase 2 design baseline. Their presence does not establish that code ships.

| ID | Decision | Consequence |
|---|---|---|
| [0001](0001-platform.md) | Windows C# and WPF | One native UI and installer |
| [0002](0002-execution.md) | One process, one consumer | Background work depends on the Windows session |
| [0003](0003-data.md) | Local metadata and reviewed input | Recovery never resends a request |
| [0004](0004-cloud.md) | OpenAI or Gemini for M2 | One verified cloud connection and one destination per review |
| [0005](0005-local-models.md) | Local profiles and Ollama | Verify locality and model identity before submitting reviewed text |
| [0006](0006-documents.md) | Bounded document review and export | Keep source content transient and protect the original file |
| [0007](0007-lifecycle.md) | Queue capacity and Windows lifetime | Four admitted tasks, single consumer and in-process notifications |
| [0008](0008-engine.md) | In-process agent engine | One admission gate, one native host and ordered lifecycle updates |
| [0009](0009-tools.md) | Local tools and approval | Bind a single decision to a versioned agent, registered tool and frozen input |
| [0010](0010-organizer.md) | File Organizer | Review an explicit batch, move without replacement and approve undo separately |
| [0011](0011-guided-steps.md) | Multi-step runs | One agent, three separately reviewed tasks, shared queue and related saved results |
| [0012](0012-mcp.md) | External MCP tools | User-selected local server, typed inputs and one reviewed call at a time |
| [0013](0013-monitor.md) | Task Manager | Bound reviewed model work, aggregate usage and sample Windows counters |
| [0014](0014-registry.md) | Native agent registry | Stable identity across history, profiles and management |
| [0015](0015-create.md) | Guided setup | Keep tool availability separate from grants and enforce per-agent limits at dispatch |
| [0016](0016-local-app.md) | Local text companion | One explicitly paired TLS channel, fresh approval and no replay |
| [0017](0017-python-sdk.md) | Python SDK | User-started app and session-bound cooperative cancellation |
| [0018](0018-local-discovery.md) | Local discovery | Explicit session listings and developer-run text adapters |
| [0019](0019-agent-packages.md) | Declarative agent packages | Reviewed local templates with independent native instances |
| [0020](0020-template-catalog.md) | Offline catalog and updates | Pin each copy independently and review every version change |
| [0021](0021-workflows.md) | Guided workflows | Separate local change review from user-defined model steps |
| [0022](0022-remote-agents.md) | Remote agents | Explicit network approval and a temporary pinned text session |
| [0023](0023-plugins.md) | Plugins and Gmail | Browser sign-in and deliberate transfer of read-only excerpts |

For a material change, add a numbered record with context, decision, alternatives, consequences, affected checks and superseded IDs. Keep the prior reasoning discoverable. Update the affected design documents and record user approval for scope changes.
