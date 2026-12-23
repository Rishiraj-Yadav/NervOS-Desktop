# Build a guided workflow

Use a built-in text assistant to turn a draft into a summary, then a checklist or report. You decide whether to run each step. Each approved step can be billed separately.

1. Open **My Agents → New task**. Choose a built-in text assistant and a verified model. Type a draft or import a PDF or TXT document. For a code change, use the local review below.
2. Under **Suggested workflow**, expand **Build your own workflow**. Edit the two example instructions. Use **Add step** or **Remove step** to keep between two and five. Each instruction can use up to 1,000 characters. Restore the example to start over.
3. Choose **Preview my workflow**. Check the model, instructions and full text. Remove any sensitive information before approving. To revise the plan, stop and close the run, then edit your draft or instructions.
4. Check the approval box and choose **Run step 1 only**. The next step gets just the previous saved result as its input. Check the new preview before approving again. You can stop here or return through Activity while the session remains open.
5. Choose **Open result** to read a saved step. Use the existing export action to save a report as text or Markdown. Closing a run keeps saved results. After sleep or exit you must start a fresh run.

Example instructions for meeting notes

- “List each decision with its owner and deadline. Mark missing details as unknown.”
- “Turn the decisions into a follow-up message. End with questions for any missing owners or dates.”

## Review a local code change

A unified diff is a text file that shows which lines changed. You can try [workshop.diff](../samples/workshop.diff) without a model connection.

1. In the workflow builder, choose **Review a .diff or .patch file**. Or open the tools for a built-in text assistant and select **Review a code change**.
2. **Choose file** imports a single local UTF-8 file for preview. Use up to 20,000 characters. Avoid binary changes, email patch wrappers, combined diffs and incomplete excerpts. NervOS reads the text without opening the files it mentions.
3. Check the file name and contents in **Approval Center**. **Deny** discards the request. **Approve once** counts text changes locally. The example has one file section, two added lines and one removed line.
4. To continue, choose **Copy to workflow draft**. You can decline replacement of an existing draft. Remove private details, credentials and internal paths from the text. The selected file name stays local, but paths inside the diff are part of the draft. Check the model preview carefully.
5. Follow the workflow steps above. NervOS never applies the patch or posts a comment.

Instructions are reusable during this session. The ordinary task draft, including a copied diff, remains editable until cleared or replaced or the app exits. Closing Approval Center clears its copy. Results and source names are saved locally and can contain private information.
