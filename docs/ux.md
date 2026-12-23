# User journeys and interaction contract

~~~text
Setup → Welcome → Choose model or try sample → Home
Home / My Agents → New Task → Review → Run → Activity → Result → Export
Settings → Connections → Test → Choose model → Return to draft
~~~

Keep five primary destinations. New Task is the main action. Users can leave Activity during work. Show labels alongside icons. Never indicate state with color alone.

| Surface | First use | Returning user and failures |
|---|---|---|
| Welcome | Explain local vs cloud, retention and sample mode. | Resume setup. Exit sample without creating history. |
| Home | Connect or try a sample. Offer built-ins as milestones deliver them. | Active and waiting counts, recent outputs, recovery for last failure. |
| My Agents | Start blank or duplicate. Enter name, instructions, model and input types. | Run, edit, duplicate, disable, remove or filter history. Explain missing connections. |
| New Task | Choose profile, enter a task, paste text or add one file. | Preserve draft on validation errors. Clear approval on edits. |
| Review | Show instructions, prompt, extracted text, model, destination and possible cloud charges. | Edit, cancel or explicitly authorize one request. Guard double-clicks. |
| Activity | Empty state links to New Task. | Filter by agent and outcome, inspect timeline, cancel or run again with new input. |
| Results | Explain when results appear. | Open offline, copy, export or delete. Deleted entries have a clear fallback from history. |
| Settings | Connections, privacy, theme, startup, tray, notifications and about. | Mask keys. Disable cloud actions in local-only mode. |

## Walkthroughs for acceptance

**A. Lecture notes.** Connect a model, choose Study Buddy, add a lecture PDF and review extracted content. Ask for notes and ten questions. Close to tray. Open from a generic notification. Check the answer key and export Markdown. Reopen offline.

**B. Project review.** Save a custom reviewer for pasted text. Test through ordinary consent. Change its instructions. Only later submissions use the new version. Remove it and retrieve the original result.

**C. Privacy change.** Hold a task running and queue another cloud task. Enable local-only. Explain uncertainty for a request already sent. No new cloud calls occur. Offer to select a local model and review again.

**D. Interruption.** Restart with unfinished synthetic records. Show “Interrupted — review before running again”. Open a prior completed result offline. No automatic replay.

**E. Writing.** Show original and draft side by side in the active view. Clear the comparison when the user leaves it. Reopening a saved result shows only generated text. Never persist the original separately.

## Source changes after RC2

Choosing or dropping another supported file over a draft asks for confirmation. Declining keeps the current document and edits. Review again to send. When opening a saved result, clear the previous selection before loading. A failed read must leave no previous output available to copy or export.

## Windows interaction

Explain tray behavior on first close. Quit with active work offers Stay in tray or Cancel and quit. A second launch restores the window. Notification activation resolves the opaque ID, with Activity as fallback. Results are discoverable with notifications disabled.

Make every action keyboard accessible, including an alternative to dropping files. Restore focus after dialogs, label icon buttons, announce status changes without stealing focus and support high contrast, scaling and light/dark themes. Confirm destructive actions with the exact data affected.

## Phase 10 desktop interaction

- **Navigation.** Home opens Overview. The left rail expands at compact widths and keeps Settings at the foot. Ctrl+K focuses the local search field. Use Up and Down to move between matches, Enter to open and Escape to clear. Agent names, result assistant names, basenames and model names are searchable. Drafts, file contents, instructions and saved output bodies are excluded.
- **Overview.** First use offers a prerecorded sample and local or cloud setup. Returning users see total assistants including built-ins, running and waiting counts, pending cancellation, queue controls and three recent outputs. Select a count to open its list. The latest finished task can surface an issue for one day. An unsaved response takes priority. Model summaries distinguish stored configuration from a check in this session.
- **My Agents.** Filter by name, type and status. Select an assistant name for details, accepted input and history. More opens management actions. New task, resume and quick actions share the editor. Changing a draft invalidates approval. Review shows the exact outgoing instructions and text and requires a fresh decision. Cancelling a document review warns before clearing the file and edits.
- **Activity.** The list starts with active work and the remaining queue in FIFO order. Inspect recorded events inline. Filter by lifecycle state or profile identity. Reused profile names have distinguishing suffixes. Run again starts with new input. A cancelled request might still be processed remotely.
- **Results.** Filter by metadata, assistant and local calendar dates. Sort either way. A wider window keeps the list beside the reader. Compact layouts open the reader with a Back action. Copy uses the selected output and Export offers text or Markdown. Result deletion retains history. History deletion removes events and any remaining result. Neither affects independent exports.
- **Settings.** Local-only and connection checks appear first, followed by appearance, Windows behavior, storage and About. Theme and system contrast resources cover the WPF workspace. Native picker and confirmation windows follow Windows settings. The tray and short-lived in-app banners retain their existing lifetime.

## Tools and permissions

Open My Agents, select an agent by name and choose **Tools and permissions**. Select Text statistics, File details or Extract text. Access is shown for that agent and tool. The default is **Ask every time**. **Deny access** blocks requests. **Allow this session** skips the approval prompt for text statistics or file details on each explicitly supplied input. Agent edits, sleep and exit reset the settings. Disabled agents and profiles without document access cannot use the corresponding tools.

Type text or select a local file. A selected document is imported locally before review. Activity opens the **Approval Center** with the agent, tool, scope and exact text when applicable. **Approve once** shows local output. **Deny** discards the request. Closing the panel leaves an undecided request pending and clears any displayed result. Reopen it from Activity. Only one request can wait at a time. The last 20 decisions stay in memory for the session. Existing task drafts, model review and result storage are separate.

## File Organizer

1. Go to **My Agents** and select **Open organizer**, or search for **File Organizer**.
2. Select **Choose files to preview**. Hold Ctrl to choose up to 25 supported files from one local folder.
3. In **Activity → Approval Center**, check the folder path, any new folders and every move. Each arrow goes from the current name to the proposed location. For example, Notes.pdf goes into Documents with its original name.
4. Choose **Cancel move** to leave everything in place or **Approve and move** to apply the preview once. Closing the panel leaves the request waiting. If a name is taken, leave that file out or resolve the conflict yourself and start a fresh preview.
5. Check the report for moved and remaining files. To return the last batch, select **Review undo**, check the reverse moves and select **Move files back**. This option lasts until another batch moves files, sleep or exit. Created folders remain. A file already at an original location blocks undo.

**Block file moves** cancels a waiting move. **Ask before each move** restores review. These settings reset on sleep or exit. Organizing uses names, extensions and local metadata. It works without a model and never submits file contents.

## Multi-step runs

Open **My Agents → New task** and choose a built-in text agent and verified model. Type a draft or import a supported document. **Review request** still starts a single task. Use **Preview steps** for a guided run.

| Agent | Step 1 | Step 2 | Step 3 |
|---|---|---|---|
| Writing Assistant | Rewrite the draft | Tighten the wording | Proofread |
| Study Buddy | Make study notes | Build flashcards | Create a practice test |
| Document Assistant | Summarize the document | List next steps | Draft a follow-up |

The preview uses a copy of the draft. Check the instructions, destination and text. Approve only the displayed step. Each step is a separate request and cloud providers may charge for each one. The next step waits for another approval and uses only the saved output of the previous step. To edit the source, stop and close the run, then preview a fresh copy.

Use **Activity** to return during the session. **Stop run** cancels only this run. An already submitted request may still be billed. Sleep or exit ends the run. **Close run** keeps its saved results. Open an individual result to see the other saved steps in that run, including after restart. Search Results by step name. Deleting an intermediate result that is waiting for review stops the run.

Custom agents keep their existing single-request instructions. File Organizer still uses the Approval Center for each move or undo.

## External tools

1. Start a trusted MCP server on this PC using its own instructions. Check that it offers Streamable HTTP without sign-in. For example, its address might be `http://127.0.0.1:8000/mcp`. The example only works if your server actually uses that address.
2. Open **My Agents → External tools** or **Settings → External tools (MCP)**. Paste the address. Leave the protocol option unchecked for 2025 servers. Select it for MCP 2026-07-28. Choose **Connect and list tools**. Local-only mode blocks the connection.
3. Choose an enabled assistant and a tool. The server supplies the description. Only use tools you trust. **Block for this agent** prevents further requests for this agent during the session. **Ask every time** restores review.
4. Enter required inputs. Leave optional fields blank to omit them. Select **Review inputs**. In Activity, verify the agent, exact server address, tool name and values. Select **Deny** to discard them or **Send to tool once** to proceed. Closing the panel leaves the request waiting.
5. Read the response in Activity. Closing the panel clears the displayed response. **Back to external tools** returns to the form. **Disconnect** clears the local connection and cancels pending external approval. Reconnect to refresh available tools.

If there are no compatible tools, check that the server offers tools with simple text, number, whole number, true or false, or text choice fields. Nested objects, arrays and additional validation rules may be unsupported. If a connection fails, check the server address, protocol and server status. If the result is uncertain, check the server for completed work before starting another request. Stopping the wait cannot reverse work that already started.

## Task Manager and System Monitor

From Home, My Agents or Activity, open Task Manager. Choose an agent to see its profile. Use right-click, Shift+F10 or the actions button for commands. Built-in definitions are fixed. Duplicate one to customize it. View current task opens its timeline, pending tool approval or guided review. The Tasks section also lets you cancel individual queued tasks. File Organizer has a local decision history. Chat shows up to five replies until you leave. Each message is independent and needs review. Open output folder selects the latest successful export for that agent during this session.

In System Monitor, a dash or Unavailable means no reliable measurement. Resource warnings appear here at the selected percentage. Battery saver changes sampling from two to ten seconds. Pause on battery holds local model requests until AC returns. Pause for gaming applies to the selected agent while Windows reports a full-screen Direct3D game. For windowed games use Pause queue, then Resume queue. These session controls leave running calls alone.

Enter both cloud rates before setting a budget. Use a conservative pair if you switch models. Estimates use the rates at dispatch and any reported usage. Missing costs stay unknown even after you add a price. Review your provider dashboard for billing. A budget can stop new requests before the amount is exhausted because the check includes an allowance for the entire reply. Zero turns off a cap. One worker executes tasks sequentially, including guided steps and chat.

## E1 agent management

Open a profile from My Agents, global search or Task Manager. Back returns to the originating view. Use the three-dot button, right-click or Shift+F10 for more actions. Unavailable actions explain why. Overview shows setup and recent outputs. Tasks, Tools, Usage and Permissions group the details. File Organizer uses selected files and a separate review.

Read Ready or Needs setup as connection availability. Idle means no work is active. A previous failure remains visible separately. A paused task shows its reason and only receives a queue position when eligible. On Home, open Needs attention or Completed today to see matching activity. Estimated today opens the monitor. Costs are estimates.

## E2 guided setup

1. Open **My Agents → Create agent**. Start blank or choose Improve writing, Study notes or Summarize meetings. Give the agent a name and check the optional purpose.
2. Choose a model and describe the desired output. The editor suggests an available model when possible. Connection settings opens setup. Return to My Agents resumes the form. A supported cloud model can be saved before connecting. Local models must first be discovered in Ollama.
3. Open **Advanced** to choose an icon, allow document input, restrict tool requests or set tighter limits. Leave fields empty to use shared settings. Calls count per day, duration is seconds per task and daily and monthly budgets are estimated USD. Set both cloud rates in System Monitor before using a cloud budget.
4. Check the name, model and instructions. **Save agent** opens the task form. Enter a small example and review the request before sending. To change settings later, open the profile and choose Edit configuration. The Usage section shows agent limits.

From the task form you can open a copy while keeping a draft. Cancelling the editor keeps the draft. Saving the copy asks before clearing it. Duplicating copies configuration. It creates a new agent with independent permissions, usage and task history.

## E3 connected app

Follow [Connect an app](local-app.md) from My Agents. Test and pairing are separate from reviewing and sending a task. The connected profile is available in search, My Agents and Task Manager during the session. Paired indicates a session, with availability checked again on send. The app controls its own tools and billing. Saving and reopening results works offline. Disconnect removes the session. A lost acknowledgement shows Outcome unknown and offers no automatic retry.

## E4 Python integration

Start the [Python Reading Helper](../sdk/python/README.md) separately. In **My Agents → Connect app**, test its address and verify the displayed identity before entering the code. Review the text for each send. **Cancel task** becomes available after a supporting app accepts work. Wait for confirmation or a final result. If the app stops, the next visible refresh can show **Offline**. Restart the script and pair again with its new address. Earlier outputs remain in **Results**.

## E5 local discovery

**My Agents → Connect app → Refresh list** lists unverified addresses only on request. **Use address** fills the comparison field and moves focus there. Verify the full address before testing. If a listing is unavailable, paste a trusted v1 address. Separate links open Ollama model settings and MCP tool setup. [Try the examples](local-discovery.md).

## E6 agent packages

Use **My Agents → Install from file**. Review publisher, version, name, purpose, required text, optional tools and complete instructions. Select a model and optional access, then confirm installation. Changed choices require fresh review. A duplicate gets a suggested name such as Reading notes (2). The **Installed** filter opens the list of installed copies. **Manage** shows origin and version. **Export package** opens a separate editable preview. **More → Remove agent** retains other copies and prior results. [Walkthrough and format](packages.md).

## E7 template catalog

Open **My Agents → Browse templates** to search or filter by Study, Work, Writing or Saved. Each card shows its requirements, installed copies and versions. Review template creates a new copy. **Manage → Versions** changes just the selected copy, previews added and removed access and compares instructions. Locally edited instructions are retained unless replaced. Restoring a previous version requires fresh review. The saved library lists affected agents when removal is unavailable. See the [walkthrough](catalog.md).

## E8 guided workflows

[Build a workflow](workflows.md) from the built-in task screen. Keep the suggested plan available alongside the editable plan. Local review, copying to a draft and each model submission are separate choices. Cancel replacement to keep the old draft. Stop and close a preview to revise the plan. Use Results for saved steps and exports.

## E9 remote agents

In **My Agents → Connect app**, local remains the default. **Connect to a remote agent** replaces discovery with explicit destination and network approval. Verify the full pin, enter a masked one-time secret, check expiry and approve the exact text. Show data transfer, operator billing and retention before pairing and submission. Keep unsupported cancellation disabled. Remote profiles identify their source and preserve the existing Activity and Results links. See [the walkthrough](remote-agents.md).

## E10 plugins

The sixth sidebar tab groups plugin discovery and connected accounts. [Use Gmail](plugins.md) explains the distinction between signing in, searching once and sending reviewed text. A Plugins shortcut in the task editor selects the current agent. Leaving the tab clears the preview. MCP remains available from its existing entry points.
