# Find an agent on this PC

Use the E5 source build. Start an app you trust yourself. Nothing is contacted when you open **My Agents → Connect app** or choose **Refresh list**. Apps choose whether to share a temporary listing. You can always paste a NervOS v1 address instead.

## Try Reading Helper

In PowerShell at the repository root, install the current SDK and run the sample. Installation downloads dependencies. The example needs no model or API key.

```powershell
python -m venv sdk/python/.venv
sdk/python/.venv/Scripts/python.exe -m pip install ./sdk/python
sdk/python/.venv/Scripts/python.exe -I sdk/python/examples/reading_helper.py --list
```

1. In **My Agents → Connect app**, choose **Refresh list**. Find **Python Reading Helper**. The name can be imitated.
2. Select **Use address**. Compare the **whole address** with the one shown in your own terminal. Stop if they differ. Choose **Test connection**.
3. Check the identity, then enter the eight-digit code from that terminal. Choose **Pair for this session**.
4. Enter **Blue sky over blue water**. Review the destination and text, approve and select **Send once**. Expect five words. Open the saved result.
5. Disconnect to end the session. To reconnect, restart the sample and refresh for the new identity. Prior results stay in Results.

The optional `--list` flag shares the name, local port and certificate fingerprint with other processes in the Windows session until a client connects or the listener exits. Omit it for manual paste only. Developers can opt in with `agent.run(discoverable=True)`. See the [SDK](../sdk/python/README.md).

## Which connection do I need?

| You have | Choose |
|---|---|
| A reviewed text agent with a NervOS v1 pairing address | **Refresh list** or paste the address |
| An Ollama installation | **Ollama models**, then check your models separately |
| A local Streamable HTTP tool server | **External tools (MCP)**, then review server details |
| A script without a compatible listener | Ask its developer to use a supported adapter. Never paste code or a private API connection into Desktop. |

**Empty list?** Refresh shows at most 16 simultaneous registrations. Older apps, occupied listeners, incompatible versions, conflicting registrations and apps in another Windows session may be absent. Use the current address from the trusted terminal. Local-only mode blocks external agents. A listing can go stale. If the name changed or a test failed, check the original app and start over with a fresh address.

## LangChain example

The framework adapter accepts a developer-supplied text Runnable with an async `ainvoke` method. In the same environment run

```powershell
sdk/python/.venv/Scripts/python.exe -m pip install "./sdk/python[framework]"
sdk/python/.venv/Scripts/python.exe -I sdk/python/examples/framework_helper.py --list
```

Pair **LangChain Line Counter**. Send two lines and expect **Lines: 2**. This example uses a local function with tracing disabled. In your own program call `runnable_agent("My helper", runnable)` from `nervos_agent.adapters`. Audit callbacks, network access and tracing before use. A custom Runnable controls what happens to text.

## JavaScript and local HTTPS

The [Node adapter](../sdk/javascript/adapter.mjs) exposes a single text handler. A separately started Python bridge handles NervOS pairing and forwards the approved text. Both adapters use base v1 capabilities. They do not advertise cancellation. Disconnecting cannot undo work.

1. With Node 22 or later installed, run the following from the repository root in a private terminal.

   ```powershell
   Set-Location sdk/javascript
   npm.cmd ci --ignore-scripts
   node example.mjs
   ```

2. In another terminal at the repository root, run

   ```powershell
   sdk/python/.venv/Scripts/python.exe -I sdk/python/examples/connect_api.py --list
   ```

3. Paste the private **nervos-api** connection into the masked **Python** prompt only. It contains a temporary bearer credential. Keep it out of Desktop, logs, shared clipboards and screenshots. Only the **nervos** pairing address belongs in Desktop.
4. Pair **Local Text API** from the Python terminal. Try **one two three** and expect **Word count: 3**. When finished, disconnect and stop Node with Ctrl+C to invalidate the private connection.

To adapt your own JavaScript, replace the function in [example.mjs](../sdk/javascript/example.mjs) with a trusted function returning a string or a promise for a string. Desktop never imports or runs your code.

## Local text API contract

An independent server may implement the same contract. Bind only IPv4 loopback. Generate a fresh TLS certificate and random 32-byte bearer credential. Provide the operator a private `nervos-api://127.0.0.1:PORT/PIN/TOKEN` connection. Use canonical port 1024–65535, the DER leaf SHA-256 fingerprint in 64 hexadecimal characters, and the token in 64 lowercase hexadecimal characters. The bridge validates the certificate dates and pin before sending anything at the application layer.

After approval, expect one HTTP/1.1 POST to `/v1/text` with Bearer authorization, `Content-Type: text/plain; charset=utf-8`, explicit byte Content-Length and keep-alive. Allow the client to close TLS after it reads the response. The bridge opens a fresh connection for each task. Authenticate before handling input. The body contains only the reviewed text. Reply within 60 seconds with HTTP/1.1 200 OK, the same content type and explicit byte length. Return plain UTF-8 text. Follow the [v1 character limits](local-app.md). Headers are limited to 8 KiB. No duplicate response headers, redirects, compression, chunking or retries. Loss or an invalid reply after forwarding ends the session with an uncertain outcome. Check the external app before sending another task.
