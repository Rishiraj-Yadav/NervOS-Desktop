# Install and share a NervOS agent

Use the E6 or later source build. E7 also supports [offline templates, updates and rollback](catalog.md). A `.nervos` file is a text template with instructions and a list of optional abilities. Opening or installing it does not run a task. The publisher label is unverified. Only use templates you trust.

## Try Reading notes

1. Open **My Agents → Install from file**. Choose [reading-notes.nervos](../samples/reading-notes.nervos) in the samples folder on a local drive.
2. Check the publisher, version, original name and requested access. Read all the instructions. When you submit a task, the chosen model receives your instructions along with the reviewed input. Avoid instructions asking for private data.
3. Name this copy and choose a model. Use **Connection settings** if you need to check Ollama. You can save a supported cloud model and connect later. Local-only mode requires a local model.
4. In **Advanced**, choose any optional abilities you need. All start off. Unavailable choices are outside this template's scope. Leave everything off for the first text task. You can also set spending, time and call limits.
5. Check the review box and select **Install agent**. If you change a setting, review the updated choices again. The original definition and your custom settings are saved on this PC.
6. Try a short passage you are comfortable sending. Review the request separately before running. You can install the same file again and select a different model. Each copy has its own name, permissions, limits, usage and history. Shared account and system limits still apply.

Find installed copies using **My Agents → Installed** in the type filter. Choose **Manage** for the package details and current instructions. **More → Remove agent** removes just that copy, including its stored template. The original file, other copies, separately saved library entries, tasks and saved results remain. Backups may still contain earlier copies.

## Share a template

Open a custom or installed agent and choose **Manage → Export package**. Review the publisher label, name, purpose, instructions and optional abilities. Edits on this screen affect only the exported template. Remove personal information, paths and secrets. Some common patterns are blocked, but the text check cannot identify every private value.

Check the confirmation box and select **Save package…**. Choose a new local filename ending in `.nervos`. Existing files are never replaced. Every export is a fresh template at version 1.0.0. It excludes runtime model settings, credentials, selected files, budgets, permission grants, instance IDs, drafts, chats, tasks and results. You decide whether to share the file.

## If something goes wrong

- **No model available** — Check Ollama in Connection settings or return to My Agents and resume setup after connecting a model.
- **Unsupported file** — Use a regular local file of at most 32 KiB. Archives, shortcuts, links, network shares and unsupported fields are refused. Renaming an archive does not convert it.
- **Different template with the same version** — Ask the author for a new version or a separate package ID. Existing copies are unchanged. Versions in the library and rollback copies also reserve their original definitions.
- **Save failed** — Check the folder and filename, choose a new file and retry. If installation failed, keep the original file and check available storage.

## Format for authors

Use a single UTF-8 JSON object. [The sample](../samples/reading-notes.nervos) contains every field. All nine names are required and case-sensitive. Extra or duplicate keys are invalid. Use plain text without hidden format controls. Lengths use UTF-16 units.

| Field | v1 rule |
|---|---|
| `schema` | Integer 1 |
| `publisher` | 1–64 letters, digits, spaces, hyphens, periods or underscores, containing a letter or digit |
| `id` | Nonzero hyphenated UUID |
| `version` | Three decimal components, each 0–999999, without leading zeros |
| `name` | 1–80 characters, single line |
| `purpose` | Up to 240 characters, single line, may be empty |
| `instructions` | 1–4000 characters, nonblank |
| `requires` | Exactly `["text"]` |
| `optional` | Array of distinct supported IDs, may be empty |

Supported optional IDs are `documents` (selected PDF or TXT), `text.statistics`, `files.metadata`, `documents.extract` and `mcp.call`. Metadata and extraction require `documents`. MCP still requires a separate server connection and per-call review. No executable entries, arbitrary paths, endpoint definitions, dependency installation, automatic tool calls or background triggers are supported.
