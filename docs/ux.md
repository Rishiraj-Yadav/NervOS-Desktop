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

## Windows interaction

Explain tray behavior on first close. Quit with active work offers Stay in tray or Cancel and quit. A second launch restores the window. Notification activation resolves the opaque ID, with Activity as fallback. Results are discoverable with notifications disabled.

Make every action keyboard accessible, including an alternative to dropping files. Restore focus after dialogs, label icon buttons, announce status changes without stealing focus and support high contrast, scaling and light/dark themes. Confirm destructive actions with the exact data affected.
