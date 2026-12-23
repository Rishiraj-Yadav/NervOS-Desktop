"""Explicit, text-only adapters for code controlled by the developer."""

import asyncio
import re

from ._protocol import plain, require
from ._tls import close_tls, pinned
from .agent import Agent, OutcomeUnknown


def runnable_agent(name, runnable):
    """Adapt a developer-supplied LangChain text Runnable. No imports by name."""
    invoke = getattr(runnable, "ainvoke", None)
    if not callable(invoke):
        raise TypeError("Choose a text Runnable with ainvoke")

    async def handle(task):
        await task.progress(10)
        return plain(await invoke(task.text), 32000)

    return Agent(name, handle)


def local_api_agent(name, connection):
    """Use a trusted developer-provided local HTTPS descriptor. Never log it."""
    match = re.fullmatch(
        r"nervos-api://127\.0\.0\.1:([1-9][0-9]{3,4})/([a-fA-F0-9]{64})/([a-f0-9]{64})",
        connection,
    )
    require(match and 1024 <= int(match[1]) <= 65535)

    async def handle(task):
        body = plain(task.text, 4000).encode("utf-8")
        async with asyncio.timeout(80):
            reader, writer = await pinned(int(match[1]), match[2])
            try:
                await task.progress(10)
                request = (
                    f"POST /v1/text HTTP/1.1\r\nHost: 127.0.0.1:{match[1]}\r\n"
                    f"Authorization: Bearer {match[3]}\r\n"
                    "Content-Type: text/plain; charset=utf-8\r\n"
                    f"Content-Length: {len(body)}\r\nConnection: keep-alive\r\n\r\n"
                )
                try:
                    writer.write(request.encode("ascii") + body)
                    async with asyncio.timeout(60):
                        await writer.drain()
                        return await _reply(reader)
                except (
                    OSError,
                    EOFError,
                    ValueError,
                    asyncio.LimitOverrunError,
                ) as exc:
                    raise OutcomeUnknown from exc
            finally:
                await close_tls(writer)

    return Agent(name, handle)


async def _reply(reader):
    head = await reader.readuntil(b"\r\n\r\n")
    require(len(head) <= 8192)
    lines = head[:-4].decode("ascii").split("\r\n")
    require(lines[0] == "HTTP/1.1 200 OK")
    headers = {}
    for line in lines[1:]:
        key, sep, value = line.partition(":")
        key = key.lower()
        require(sep and re.fullmatch("[a-z0-9-]+", key) and key not in headers)
        headers[key] = value.strip().lower()
    require("transfer-encoding" not in headers and "content-encoding" not in headers)
    require(headers.get("content-type") == "text/plain; charset=utf-8")
    length = headers.get("content-length", "")
    require(re.fullmatch("[1-9][0-9]{0,4}", length) and int(length) <= 96000)
    return plain((await reader.readexactly(int(length))).decode("utf-8"), 32000)
