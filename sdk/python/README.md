# Connect a Python agent to NervOS

Start a program you trust in a separate terminal and send it one reviewed piece of text at a time. The included Reading Helper counts words, estimates reading time and lists common terms. It runs locally without an AI account. NervOS never launches Python for you.

[Share a temporary listing or try JavaScript, LangChain and local HTTPS](../../docs/local-discovery.md).

## Run the example on Windows

Use Python 3.11 or later and the E4 Desktop source build. From the repository root in PowerShell, create an isolated environment and install this local package. Installation downloads the Python build dependencies and cryptography.

```powershell
python -m venv sdk/python/.venv
sdk/python/.venv/Scripts/python.exe -m pip install ./sdk/python
sdk/python/.venv/Scripts/python.exe -I sdk/python/examples/reading_helper.py
```

1. Keep the terminal open. Copy the whole address starting with `nervos://127.0.0.1` from **your own terminal**.
2. In **My Agents → Connect app**, paste the address and select **Test connection**. Local-only mode blocks this step because other apps can use the network.
3. Check **Python Reading Helper** and the last 12 identity characters against your terminal. Enter the eight digits shown there within two minutes, including any leading zeros. Choose **Pair for this session**.
4. Try **A short reading example. An example for a reader.** Choose **Review task**, read the destination and text, check the approval box and choose **Send once**. In about four seconds, open the saved result. Expect nine words and two occurrences of “example”.
5. Send another example and choose **Cancel task** during progress. Wait for confirmation. Disconnect to end this session. You can still read earlier results from **Results**.

**Offline or expired?** Restart the script and use the new address. A new certificate means a new agent identity, even if the name is unchanged. Previous results remain accessible in Results. **Outcome unknown** means a request may already have run. Check the other app before starting another task.

## Write your own agent

Save this as `my_agent.py` in the repository root.

```python
import asyncio
from nervos_agent import Agent, Task

async def respond(task: Task) -> str:
    await task.progress(25)
    await asyncio.sleep(1)
    await task.progress(75)
    return f"Your text contains {len(task.text.split())} words."

if __name__ == "__main__":
    Agent("My word helper", respond, cancellable=True).run()
```

Run `sdk/python/.venv/Scripts/python.exe -I my_agent.py`. Pair and review it just like the example. To embed the listener in an existing asyncio app, await `agent.serve(show_address, show_code)` with synchronous callbacks that display those values privately. Each call generates a fresh identity and serves one client. Restart after a failed code or disconnect.

- Treat task text as untrusted data. Never execute it, turn it into paths or pass it to a shell. Do not log text, responses or pairing codes.
- Use an async handler. Input allows 4,000 UTF-16 units and output allows 32,000. Return nonempty plain text. Optional progress is strictly increasing integer percentages from 1 to 99. The SDK sends acceptance and the final state.
- Cancellation is off by default. Enable it only when work can stop at an await point. Clean up in `finally` and let `asyncio.CancelledError` propagate. Never block the event loop. Cancellation cannot undo external side effects. If completion wins the race, Desktop may save that result.
- Keep work within the shorter of the Desktop deadline and 120 seconds. The SDK limits the session to one hour, 15 minutes waiting for the next task or 1,000 reservations. A connection loss can interrupt the handler. No task is automatically repeated.
- Only run code you trust. A Python app runs with its own permissions. NervOS does not control its network use or charges. The example needs no provider credentials. Keep the terminal private and avoid redirecting its output.

## Check compatibility independently

Use a fresh test instance with synthetic data and no external side effects. The checker sends **Synthetic example. Read this example.** after pairing. In another terminal, run one command per fresh instance from the repository root.

```powershell
sdk/python/.venv/Scripts/python.exe -I -m nervos_agent.check
sdk/python/.venv/Scripts/python.exe -I -m nervos_agent.check --cancel
```

Paste the address when prompted and type the code from the test app. Expect **PASS** followed by **Task completed** or **Cancellation confirmed**. The second check needs a cancellable handler that runs long enough to receive the request. The checker closes the session after one attempt. This standalone developer tool has no access to Desktop preferences or saved results. See the [wire contract](../../docs/local-app.md) and [automated checks](../../docs/testing.md#e4-python-integration).
