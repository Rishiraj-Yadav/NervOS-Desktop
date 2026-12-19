# Trust boundaries and privacy

Assume one signed-in Windows user. NervOS manages its own work. It cannot protect against a compromised account or revoke work already accepted by a provider.

| Boundary | Required control | Negative check |
|---|---|---|
| Picker or drop | Accept one selected local PDF or TXT. Validate format and bounded extraction. No adjacent reads or external resources. | Mismatched type, protected PDF, oversized stream, image-only input, remote path |
| Document | Treat instructions inside content as data. No executable actions. | Embedded commands cannot trigger another request or write |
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
