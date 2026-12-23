# Connect an app on this PC

Use **My Agents → Connect app** with a trusted application that supports NervOS v1. This is separate from an Ollama model or an MCP tool server. No model account is needed for the example.

[Find a local agent](local-discovery.md) or paste the address manually. For Python, follow the [Reading Helper and SDK guide](../sdk/python/README.md).

## Try the local word counter

1. In a terminal at the repository root, run the following command. The example runs only when you start it.

   ```powershell
   dotnet run --project tests/CompanionFixture -c Release
   ```

2. Copy the whole pairing address from that window into **Connect app**. Choose **Test connection**. Never use an address supplied by someone else.
3. Check **Local word counter** and the last 12 identity characters against the address. Enter the eight-digit code now shown in the terminal within two minutes. Choose **Pair for this session**.
4. Enter **one two three**, choose **Review task**, read the exact text and check the approval box. Choose **Send once**. Expect progress and a saved result of **Words counted · 3**.
5. Open the result, or find it in Results later. Disconnect from the connection page or the connected profile. The example handles one connection, creates a temporary identity each launch and stops after disconnect. Restart it for a fresh address. Other apps control their own lifetime.

Local-only mode blocks even the connection test. Another app can send data outside your PC, retain text or charge separately. Use synthetic text for testing. If a call says **Outcome unknown**, check the other app before doing anything else. Disconnecting does not guarantee cancellation. NervOS will never resend it automatically.

## NervOS local task protocol v1

The [example implementation](../tests/CompanionFixture/WordCounter.cs) demonstrates both directions. One certificate identifies one app. A stable app must protect its private key and use a stable certificate to retain history grouping. Certificate replacement requires new pairing and creates a separate identity. The example intentionally does that on each launch.

- Copy `nervos://127.0.0.1:PORT/SHA256` from the trusted app. PORT is 1024–65535 in canonical decimal. SHA256 is the full 64 hexadecimal digit SHA-256 hash of the DER leaf certificate. No DNS, URL handler registration, query, extra path or redirect. This is a paste format.
- One IPv4 loopback TCP stream with TLS. Pin the exact in-date leaf to that address. No TLS resumption or renegotiation. The server controls its own key and should accept only loopback connections. The TLS session carries the grant. No tokens survive closing it.
- Each frame is a four-byte big-endian length followed by UTF-8 JSON. Desktop accepts at most 262144 bytes, depth 3, case-sensitive names, unique fields and no extensions. UUIDs use standard hyphenated strings. Each client frame includes `version` (integer 1), `session` (fresh random UUID) and `action`. Omit unused optional fields.
- Every server frame includes `version`, `session`, `kind`, `name` and `scope`. Name is 1–64 letters, digits, spaces, periods, underscores or hyphens with at least one letter or digit and no surrounding spaces. Scope must equal `text.progress.result` or `text.progress.result.cancel` for cooperative cancellation. Repeat these values exactly throughout. Defaults for `taskId` and `result` are null, for `sequence` and `percent` zero.

| Client action | Server response and obligations |
|---|---|
| test | Return kind `challenge` bound to session. Display a random eight-digit single-use code in the app. Keep it out of the response. |
| pair | Verify `value` as an eight-digit string once, on this session, within two minutes. Return `paired` or close. Require a new challenge after failure. |
| check | Echo a fresh `taskId` UUID with `ready`. Reserve that ID for one submit. No user text accompanies this action. |
| submit | Receive the reserved `taskId` once with `value` containing the approved text (1–4000 UTF-16 units). Reject replays. Return `accepted` with sequence 1, then optional `progress` frames with strictly increasing integer percent 1–99. Finish with `completed`, percent 100 and plain text `result` of 1–32000 UTF-16 units. A terminal `failed` frame with zero percent may replace acceptance or any subsequent frame. |
| cancel | Only for the extended scope after acceptance. Send once on the same session with the active `taskId` and no value. Confirm with terminal `cancelled` at the next sequence, percent zero and no result, only after work stops. Completion may win. Never apply a late cancel to another task. |

Start each response sequence at 1 after submission, increment by exactly one and echo taskId throughout. Allow only plain text without format controls or control characters other than tabs and line breaks. Never follow strings as links, paths or commands. There are no server-initiated actions. A second task requires a new check and user review.

Test, pairing and preflight each have a ten-second deadline. Each local review expires after two minutes. After submit the desktop waits up to 120 seconds or the shorter shared deadline. A loss, timeout or invalid frame after admission ends the session with an uncertain result. Progress is transient. After disconnect there is no automatic reconnect, replay, cancellation or status lookup. A lost cancellation response leaves the outcome unknown. See [decision 0017](decisions/0017-python-sdk.md). See [decision 0016](decisions/0016-local-app.md).
