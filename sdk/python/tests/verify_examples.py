"""Opt-in, isolated system checks with installed Node and LangChain adapters."""

import asyncio
import os
from pathlib import Path

from nervos_agent._protocol import InvalidFrame
from nervos_agent.adapters import local_api_agent, runnable_agent
from nervos_agent.check import check

ROOT = Path(__file__).resolve().parents[2]


async def exercise(agent):
    address = asyncio.Future()
    codes = []
    async with asyncio.timeout(15):
        async with asyncio.TaskGroup() as group:
            group.create_task(agent.serve(address.set_result, codes.append))
            result = await check(await address, lambda: codes[0])
            if result != "Task completed":
                raise RuntimeError("Adapter did not complete")


async def main():
    os.environ["LANGCHAIN_TRACING_V2"] = "false"
    os.environ["LANGSMITH_TRACING"] = "false"
    from langchain_core.runnables import RunnableLambda

    await exercise(
        runnable_agent(
            "Framework", RunnableLambda(lambda text: f"Words {len(text.split())}")
        )
    )
    print("PASS - LangChain Runnable through v1")
    node = await asyncio.create_subprocess_exec(
        "node",
        str(ROOT / "javascript" / "example.mjs"),
        stdout=asyncio.subprocess.PIPE,
        stderr=asyncio.subprocess.DEVNULL,
    )
    try:
        async with asyncio.timeout(10):
            await node.stdout.readline()
            descriptor = (await node.stdout.readline()).decode().strip()
        from unittest.mock import AsyncMock

        fields = descriptor.split("/")
        fields[-2] = "0" * 64
        rejected = local_api_agent("Untrusted API", "/".join(fields))
        task = AsyncMock()
        task.text = "Synthetic pin check"
        try:
            await rejected.handler(task)
        except InvalidFrame:
            task.progress.assert_not_awaited()
        else:
            raise RuntimeError("Changed API certificate was accepted")
        print("PASS - wrong API identity refused before dispatch")
        await exercise(local_api_agent("JavaScript API", descriptor))
        print("PASS - Node HTTPS text adapter through v1")
    finally:
        if node.returncode is None:
            node.terminate()
        await node.wait()


if __name__ == "__main__":
    asyncio.run(main())
