# Browse templates and update an agent

**My Agents → Browse templates** opens the offline library. No account or model connection is needed to browse, install or review a package. You need a working model for a task. Running a task can use the network and incur charges when you select a cloud model.

## Choose a template

Search by name, purpose, category or publisher. Use **Clear filters** to see everything again. Each card shows the template version, requested access and installed copies. **Review template** always starts a separate installation.

| Category | Template | Useful for |
|---|---|---|
| Study | Reading notes | Summarize a passage and make review questions with answers |
| Study | Practice quiz | Test yourself on a short lesson |
| Writing | Clear reply | Draft an email from rough notes |
| Writing | Plain language | Explain technical material to a new reader |
| Work | Meeting follow-up | Organize decisions and actions |
| Work | Project planner | Turn a brief into milestones |

Read the full instructions, name the copy and choose a model. Optional access starts off. Leave it off for a text-only task. Choose **Connection settings** to check Ollama if local-only mode leaves the model list empty. Confirm your choices and select **Install agent**. You can finish model setup later. Nothing runs until you review a task.

## Update just one copy

1. In **My Agents**, choose **Installed** and find the copy you want to change. Select **Manage → Versions**.
2. Select **Review v…** for the newest compatible version already in the library. Or select **Update from file…** and choose a trusted local [package](packages.md). NervOS checks the package ID, publisher label and version. A matching publisher label is not proof of authorship.
3. Check what access was added or removed. Open **Compare instructions** to read the current and incoming text. If you previously edited the instructions, your text stays selected. Choose **Use incoming instructions** to replace that draft, or edit it yourself. Check the final text below before confirming.
4. Review the model, optional tools and limits. Newly requested abilities start off. Removed abilities become unavailable. Review again after any change. Choose **Update agent** to save.

Your agent keeps its identity, usage and history. Other copies keep their versions. A package update cannot grant a tool permission. Review tool access again for the changed instance. Cancel before saving to leave the installed copy unchanged.

## Try an update offline

Install [Reading notes 1.0.0](../samples/reading-notes.nervos) twice. On one copy, select **Manage → Versions → Review v1.1.0**. The bundled version drops the file details request. After updating, check both versions in **Browse templates**. To try a file update, select [Reading notes 1.2.0](../samples/reading-notes-1.2.0.nervos) through **Update from file…**. It requests file details again. Check that this option starts off.

## Restore a previous version

Choose **Manage → Versions → Restore v…**. Compare the instructions and review the choices before saving. There is one rollback point per copy. Each update replaces it and each successful restore uses it. Restoring brings back the earlier template, purpose and instructions. The current name, model and limits are retained by default when available. Previous grants do not return. Review the settings before saving, especially if you have edited the agent since the update.

## Keep or remove a local template

Choose **Manage → Versions → Save to library** when a file-based template is missing from the library. This keeps its original definition locally, including the original instructions. Your edited prompts, account details and usage stay with your instance. Find the retained template under **Browse templates → Saved**.

**Remove from library** requires confirmation and is unavailable while an agent uses that definition or needs it for rollback. The card lists affected copies. You can leave the template in place. Removing an agent separately keeps its prior tasks and results. Removing a library entry leaves the original file untouched. Bundled templates stay with the app.

If a version is refused, check the file and publisher with its source. A changed definition requires a new version. If storage fails, check the installed version before trying again. There are no background update checks or downloads.
