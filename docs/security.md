# Trust boundaries and privacy

Assume one signed-in Windows user. NervOS manages its own work. It cannot protect against a compromised account or revoke work already accepted by a provider.

| Boundary | Required control | Negative check |
|---|---|---|
| Picker or drop | Accept one selected local PDF or TXT. Validate format and bounded extraction. No adjacent reads or external resources. | Mismatched type, protected PDF, oversized stream, image-only input, remote path |
| Document | Treat instructions inside content as data. No executable actions. | Embedded commands cannot trigger another request or write |
| File Organizer | Only selected local files can move into fixed category subfolders. Review every batch and undo. Check file and folder identities, lock source handles and refuse replacement. | Denial, replay, changed file, new destination, hard link, blocked permission, interruption and occupied undo target |
| Local tools | Validate the registry, agent version, access and single-use request ID. The user imports locally before tool approval. File details use extension and size without parsing content. | Unknown tool, mismatched agent, revoked grant, edited source, repeated decision, suspend during import |
| Multi-step runs | Require fresh consent for the exact prompt, previous output and pinned connection at each step. Prior text cannot start actions. | Stale or replayed review, missing result, connection or digest change, cancellation, interruption, oversized input and failed save |
| External tools | Require an explicit loopback server, per-agent access, reviewed arguments and one-use consent. Check the session and tool definition again. Treat all server strings as untrusted. | Redirect, duplicate response keys, unknown IDs, changed catalog, revoked profile, disconnect, local-only, late response, repeated approval |
| Cloud | Bind consent to the exact task, content, provider, model and connection revision | Edit after approval or remove a connection while queued |
| Local-only | Block cloud discovery, testing and generation. Limit local calls to loopback without redirects or proxies. | Cloud transport receives zero calls, even on local failure |
| Credentials | Current-user DPAPI for remembered keys. Temporary keys stay in memory. Mask entry. | Restart, wrong profile or damaged blob requires reconnection |
| Output | Render inert text. No active HTML, remote images, scripts or shell execution. | Hostile output stays text |
| Export | User selects TXT or Markdown. Confirm replacement and protect source. | Same file, case variant, hard link or redirected target |
| Logs and alerts | Generic notification, opaque ID, timing, state and bounded error codes only | Scan for synthetic key, input, basename and output markers |
| Demo | Labeled bundled sample, fully offline | No real history, charge or provider invocation |

## Defaults and limitations

Startup and saving credentials are opt-in. Explain that local results, filenames and profile instructions may be read by other processes with user access. DPAPI protects remembered keys only. No background telemetry or automatic account access.

Use a maintained parser with resource limits. Reject unsupported encodings, encrypted and scanned documents with guidance. Test 10 MB (10,000,000 bytes), 50 PDF pages and 20,000 input characters. Enforce the model context budget including instructions and output reserve. Never silently truncate. Review final limits at M4.

Use a new file when source identity cannot be verified after restart. Require confirmation and proof an existing target cannot replace the source before allowing replacement. Do not retain full paths just to enable overwrites.

On disable, credential removal or privacy change revoke affected waiting work. For affected running calls request cancellation and explain the uncertain remote outcome. Deleting history does not delete remote data. See [tests](testing.md).

## External tool trust

A local MCP server may read files, modify resources or use the internet under its own permissions. Connect only to a server you know and trust. Never enter secrets into its fields. The client does not forward drafts, model keys, prompts, task history or Windows credentials. It sends protocol metadata during discovery and the explicitly reviewed arguments on invocation. The process controlling a loopback port can change. Server identity is self-reported. There is no sandbox or guarantee of a tool’s behavior.

Allow only literal HTTP 127.0.0.1, ports 1024–65535 and simple paths. No redirects, credentials in URLs, query strings, proxy, cookies or external network routes. Discovery is limited to 15 seconds. Approval revalidation and execution share 45 seconds. Bound each response to 512 KiB and 24 JSON levels, the list to five pages and 100 tools, a form to 16 fields, each value to 4,000 characters, serialized inputs to 16,000 and displayed output to 32,000. Drop unsupported content and reject ambiguous messages. An interrupted call may have taken effect. No automatic retries. Disconnect, local-only, suspend or shutdown revoke external reviews and cancel transport operations.

## Task Manager boundaries

No new provider calls, telemetry, keys or system-wide process inspection. Chat sends only the current reviewed message and agent instructions. Recent exchanges are cleared on leaving the chat. Replies follow the normal saved-result rules. The output-folder command is restricted to locally validated text or Markdown exports from this session. It selects the item in Explorer without opening its contents and is disabled in isolated storage. Export locations remain in memory only. Usage aggregates survive history deletion until rollover as described in [database](database.md). Local limits do not guarantee provider charges, stop already submitted work or cover external MCP server costs.

## E1 agent actions

Names and search results confer no authority. Menu actions resolve current identity and configuration again and retain the selected task or output ID. Recreating a profile under the same name gives it a fresh GUID. Tool decisions retain their owning agent and version. Registry inspection does not submit a request, approve a tool, read a result body or grant access. The organizer still needs an explicit reviewed batch.

## E2 configuration and limits

A tool switch controls whether an agent can request the tool. A saved switch cannot grant permission. Session grants remain tied to agent ID and version. Editing invalidates the previous version and duplication starts with fresh permissions. Document tools also require document access. External tools are off by default in blank setups and remain subject to local-only mode and single-use approval.

A cloud budget requires both shared prices and known relevant prior costs. Missing prices block a budgeted cloud request before submission. Call caps apply to local and cloud generation. Estimated spending controls apply to cloud requests. Cancelling after a timeout cannot retract data already sent or guarantee a billing limit.

## E3 local application

Only a trusted app’s [pairing address](local-app.md) supplies the certificate pin. A copied address from an untrusted source can identify an attacker. A name, port or pairing code alone is insufficient. The pin authenticates the certificate holder and does not attest publisher safety or sandbox the app. One dedicated TLS stream binds the pairing and all frames. No provider credentials, drafts from other views, files or native grants are forwarded. Only the reviewed plain text is submitted. Do not paste credentials. A returned result can contain sensitive information and is retained locally.

A new review consumes a single approval. Revalidate the active session, identity, version, scope and task ID before sending. Reject redirects, unsolicited actions, invalid progress and oversized frames. Disconnection, shutdown, suspend and local-only mode invalidate reviews, abort transport and prevent late completion. Revocation cannot undo actions already performed by the other app. Its own spending and network behavior are outside NervOS control.

## E4 Python integration

Pair only with an address from the app you started. The certificate pin and one-time code bind the session to that endpoint. They cannot establish publisher trust or sandbox a handler. The SDK creates a per-launch identity and removes temporary certificate and encrypted key files after TLS setup. Keep the code out of logs. The standalone compatibility checker sends synthetic input independently of Desktop settings. A cancellation request cannot undo disclosure, charges or side effects. Only a matching terminal acknowledgement confirms cancellation. A missing acknowledgement with no other terminal outcome leaves the task uncertain.

## E5 local discovery

The discovery list is untrusted. Any process with access to the same session objects may see or imitate listings, occupy all slots or cause a failed test. Never include tokens, codes, scripts, task text or paths. Check the whole address against a trusted app. No task can run from a listing. Local-only blocks the agent list and clears selected addresses. Manual test, pin, pairing, review and single dispatch remain required.

The optional developer-run [HTTPS bridge](local-discovery.md#local-text-api-contract) verifies a literal loopback address and pinned certificate before sending a bearer credential or reviewed text. Do not log the descriptor or share its clipboard contents. The bridge forwards no Desktop key, history or permissions. Malformed replies or lost acknowledgements after forwarding are uncertain and never retried. Framework and JavaScript handlers can use their own network or tracing settings. Pairing cannot sandbox them.

## E6 agent packages

Treat files and publisher labels as untrusted. Only a user-selected local .nervos file up to 32 KiB is accepted. Reject reparse points, alternate data streams, network paths, linked inputs, archives, duplicate or unknown members, malformed UTF-8, unknown capabilities and incompatible schemas. Never evaluate strings, resolve paths in instructions or load code. Only the snapshot reviewed by the user is installed. All optional abilities start disabled and are checked against the original template on save. Existing task consent, connection identity, limits and per-agent tool approval remain authoritative.

The original template and local edits are stored as plain text, including any sensitive information an author typed. The [export flow](packages.md#share-a-template) projects an allowlist of fields, resets identity, checks for common private strings and requires explicit review. Pattern checks have false positives and false negatives. Inspect every field before sharing. New files are staged in the same folder and moved without replacement. No upload, trusted publisher badge, executable install or file association is provided.

## E7 template catalog

Search and version checks operate locally without provider calls. Treat a publisher label and ID match as routing information only. A supplied file must pass the same .nervos checks as a new installation. Review the actual instructions, model and access. A changed selection invalidates review. Newly available tools start blocked. The profile revision changes even on rollback, so previously granted permissions and outstanding approvals cannot follow it. Changes never retry a task. The saved library contains original instructions and a rollback point can contain edited instructions in local plaintext. Do not put secrets in either. No file association, background download, automatic installation or marketplace is added.

## E8 guided workflows

Only built-in text agents can use changes.review. Reject standing allowances, unsupported file types, malformed UTF-8, control and format characters, excessive input and multiple hard links. Apply the existing fixed-drive and reparse checks. The parser only counts unified text hunks in the reviewed snapshot. It never interprets header paths as file requests. Counts describe the supplied sections and cannot prove repository state.

Copying to a draft requires user action. Paths or secrets inside a diff could reach a model if approved. Show the exact prompt and input for every step. No tool result or model output can set instructions, grant permission, act on a path, apply a patch or post a comment. Use the existing consent, queue, budget, connection revision and cancellation checks. Suspend clears pending approval and workflow instructions. Copied drafts follow ordinary draft lifetime.

## E9 remote agents

See [the remote contract](remote-agents.md) and [decision 0022](decisions/0022-remote-agents.md). Remote access is opt-in, outbound and limited to typed text. Remote tests require a separate approval for one destination. The parser accepts only canonical IPv4 literals on port 443 and excludes multicast and [special-purpose IPv4 space](https://www.iana.org/assignments/iana-ipv4-special-registry/iana-ipv4-special-registry.xhtml). An IP filter does not establish trust or control local routing. Verify the certificate fingerprint independently. Use the in-date pinned leaf as the trust anchor. No DNS, chain downloads, online revocation lookup, resumption or renegotiation. No standing grant or discovery.

Keep the challenge secret in the masked pairing path. Clear the field when hidden or submitted and zero outbound serialized frame buffers after writing. Managed strings and clipboard content have no guaranteed erasure. Never enter an API key. The operator must deliver and invalidate its single-use secret securely. The session timer, elapsed-time checks and expiry timestamp bound the grant even across several tasks. Local-only, disconnect, suspend or exit revoke the channel and pending reviews. A lost acknowledgement after admission stays uncertain. A remote operator controls any downstream activity, charging and retention.

## E10 plugins

Use a fixed system-browser Google endpoint, per-attempt state and S256 PKCE, exact loopback host and one short-lived callback. Never trust endpoint fields from client JSON. API traffic uses fixed HTTPS hosts with redirects, cookies and proxies disabled. Verify the returned scope and mailbox. Reject mismatched accounts and ignore cancelled work. Agent disablement, profile revision, permission denial, local-only mode, suspend and shutdown invalidate access to pending previews. A dispatched request can still reach Google. Windows user protection does not isolate another program running as the same user. [Deployment requirements](plugins.md) include restricted-scope review.
