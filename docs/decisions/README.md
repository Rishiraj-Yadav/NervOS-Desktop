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

For a material change, add a numbered record with context, decision, alternatives, consequences, affected checks and superseded IDs. Keep the prior reasoning discoverable. Update the affected design documents and record user approval for scope changes.
