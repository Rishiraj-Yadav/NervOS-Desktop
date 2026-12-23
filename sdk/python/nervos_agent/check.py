"""Interactive compatibility test for an independently started local companion."""

import argparse
import asyncio
import getpass
import re
import uuid

from ._protocol import BASE, CANCEL, plain, read, require, validate_name, write
from ._tls import close_tls, pinned


async def _response(reader, timeout=10):
    frame = await read(reader, timeout, limit=262144)
    for field in ("sequence", "percent"):
        require(type(frame.get(field, 0)) is int)
        if frame.get(field) == 0:
            del frame[field]
    for field in ("result", "taskId"):
        if frame.get(field) is None:
            frame.pop(field, None)
    return frame


async def check(address, get_code, *, cancel=False):
    match = re.fullmatch(
        r"nervos://127\.0\.0\.1:([1-9][0-9]{3,4})/([a-fA-F0-9]{64})", address
    )
    require(match and 1024 <= int(match[1]) <= 65535)
    reader, writer = await pinned(int(match[1]), match[2])
    try:
        session = str(uuid.uuid4())
        task_id = str(uuid.uuid4())

        async def send(action, **fields):
            await write(
                writer, dict(version=1, session=session, action=action, **fields)
            )

        await send("test")
        hello = await _response(reader)
        require(
            hello.get("scope") in (BASE, CANCEL) and hello.get("session") == session
        )
        require(hello.get("kind") == "challenge")
        validate_name(hello.get("name"))
        header = {
            "version": 1,
            "session": session,
            "name": hello["name"],
            "scope": hello["scope"],
        }
        require(hello == dict(header, kind="challenge"))
        require(not cancel or hello["scope"] == CANCEL)
        code = get_code()
        require(re.fullmatch("[0-9]{8}", code))
        await send("pair", value=code)
        require(await _response(reader) == dict(header, kind="paired"))
        await send("check", taskId=task_id)
        header["taskId"] = task_id
        require(await _response(reader) == dict(header, kind="ready"))
        await send(
            "submit", taskId=task_id, value="Synthetic example. Read this example."
        )
        require(
            await _response(reader, 120) == dict(header, kind="accepted", sequence=1)
        )
        if cancel:
            await send("cancel", taskId=task_id)
        previous = 0
        async with asyncio.timeout(120):
            for sequence in range(2, 103):
                frame = await _response(reader, 120)
                expected = dict(header, sequence=sequence)
                if cancel and frame == dict(expected, kind="cancelled"):
                    return "Cancellation confirmed"
                if not cancel and frame.get("kind") == "completed":
                    result = plain(frame.get("result"), 32000)
                    require(
                        frame
                        == dict(expected, kind="completed", percent=100, result=result)
                    )
                    return "Task completed"
                percent = frame.get("percent")
                require(type(percent) is int and previous < percent < 100)
                require(frame == dict(expected, kind="progress", percent=percent))
                previous = percent
        raise ValueError()
    finally:
        await close_tls(writer)


def main():
    parser = argparse.ArgumentParser(
        description="Test a trusted app with one synthetic text task."
    )
    parser.add_argument(
        "--cancel", action="store_true", help="Request cancellation after acceptance"
    )
    options = parser.parse_args()
    try:
        address = input("Paste the trusted test app's pairing address: ").strip()
        response = asyncio.run(
            check(
                address,
                lambda: getpass.getpass("Code from the app: "),
                cancel=options.cancel,
            )
        )
    except (ValueError, EOFError, OSError, TimeoutError, KeyError, TypeError):
        raise SystemExit(
            "Check failed. Verify the app, certificate, code and supported capabilities. No retry."
        ) from None
    print("PASS -", response)


if __name__ == "__main__":
    main()
