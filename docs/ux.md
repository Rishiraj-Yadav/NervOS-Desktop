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
