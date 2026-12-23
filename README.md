# NervOS Desktop

A Windows 11 x64 MVP for creating reusable assistants, reviewing what goes to a model and managing the resulting tasks and outputs.

**Source build · Plugins.** [Connect Gmail and review excerpts with an agent](docs/plugins.md). Requires a registered Google Desktop client.

**Source build · Remote agents.** [Connect a compatible remote text agent and revoke access](docs/remote-agents.md).

**Source build · Guided workflows.** [Build your own steps or review a local code change](docs/workflows.md).

**Source build · Offline templates.** [Browse six templates, update one copy or restore a previous version](docs/catalog.md).

**Source build · Agent packages.** [Install or export a .nervos template](docs/packages.md). Try [Reading notes](samples/reading-notes.nervos) in My Agents → Install from file.

**Source build · Local discovery.** [Find a compatible app or try JavaScript, LangChain and local HTTPS](docs/local-discovery.md).

**Source build · Python agents.** [Run the Python Reading Helper or build your own agent](sdk/python/README.md). Pair it under My Agents → Connect app.

**Phase 8 · Internal candidate 0.1.0-rc.2.** The [unsigned Windows installer](docs/release.md) includes the Phase 7 interface. See [current status](docs/status.md) for the verified installer path, hash and test results. Live offline Ollama verification remains pending. Private testing only.

On Home, try the offline sample or open cloud or Ollama setup. Return to My Agents to resume a draft. Each built-in offers a default output and a shorter option. Customize a copy to save your own instructions. Settings shows local storage counts, management links and the running version.

NervOS accepts up to four active tasks and runs them one at a time in submission order. Use Activity to filter tasks, inspect the timeline, cancel work or start a fresh review. Closing the window keeps work running in the tray by default. Double-click the tray icon or launch NervOS again to reopen. Use Quit NervOS in the tray menu or Settings to exit.

Settings controls closing behavior, completion alerts and optional start at sign-in. Click a completion alert to open its saved result. If an alert disappears, open Results. After an unexpected exit, unfinished tasks show as Interrupted and require fresh input and approval. A request already sent may still be processed or billed.

In My Agents, choose Study Buddy for lecture notes and a quiz, Document Assistant for summaries and action items, or Writing Assistant for a rewrite. Drop or choose one local text PDF or UTF-8 TXT file. Check the extracted text and destination before approving a request. Limits are 10 MB, 50 PDF pages and 20,000 characters. The result and source filename stay available offline. Export as TXT or Markdown. Use a fresh filename for document results reopened after restart.

In My Agents, create a profile or duplicate Writing Assistant. Choose the instructions and model, then review them with your text before each run. Editing or removing a profile preserves the labels on earlier results.

For local tasks, enable local-only mode in Settings to block cloud calls. Choose Check Ollama each session with an installed text model and Ollama cloud features disabled. See [local requirements](docs/providers.md#local-ollama). NervOS never downloads a model or switches a failed task to another provider.

In Settings, select a model, enter its API key and choose Test and connect. Leave Remember unchecked for session-only access. Open My Agents, paste a paragraph, review the exact text and destination, approve the request and select Run once. Cloud use can incur charges. Leaving the comparison clears the original. Reopen saved rewrites in Results without a model connection.

## Where to start

| Goal | Read |
|---|---|
| Understand the demo or see what is excluded | [Product plan](MVP-PLAN.md) and [screen flows](docs/ux.md) |
| Start the next phase | [Roadmap](docs/roadmap.md), [development](docs/development.md) and [folder layout](docs/layout.md) |
| Check a design decision | [Architecture](docs/architecture.md) and [decision log](docs/decisions/README.md) |
| Follow private data through a task | [Security](docs/security.md), [database](docs/database.md) and [providers](docs/providers.md) |
| Judge readiness | [Verification matrix](docs/testing.md) and [installer checklist](docs/release.md) |
| Work with Codex | [AGENTS.md](AGENTS.md) and [project setup](docs/codex.md) |

Open this directory as the project root. The older self-hosting repository has independent history, architecture and release status.
