"""One local TLS listener, one confirmed session and one task at a time."""

import asyncio
import secrets
import socket
from collections.abc import Awaitable, Callable

from ._identity import identity
from ._protocol import (
    BASE,
    CANCEL,
    identifier,
    plain,
    read,
    require,
    validate,
    validate_name,
    write,
)
from .discovery import _register


class OutcomeUnknown(Exception):
    """No safe terminal outcome exists after forwarding a task."""


class Task:
    """Handle a reviewed text task. Report increasing integer percentages from 1 to 99."""

    def __init__(self, text, emit):
        self.text = text
        self._emit = emit
        self._percent = 0
        self._owner = asyncio.current_task()

    async def progress(self, percent: int) -> None:
        if (
            asyncio.current_task() is not self._owner
            or type(percent) is not int
            or not self._percent < percent < 100
        ):
            raise ValueError("Report increasing progress from 1 to 99 in the handler")
        self._percent = percent
        await self._emit("progress", percent=percent)


class Agent:
    """A user-started companion. Use a cooperative async handler for cancellation."""

    def __init__(
        self, name: str, handler: Callable[[Task], Awaitable[str]], *, cancellable=False
    ):
        validate_name(name)
        self.name = name
        self.handler = handler
        if type(cancellable) is not bool or not callable(handler):
            raise TypeError(
                "Provide an async handler and a Boolean cancellation setting"
            )
        self.scope = CANCEL if cancellable else BASE

    def run(self, *, discoverable=False):
        """Run from a terminal. Never redirect the pairing code to logs."""
        try:
            asyncio.run(
                self.serve(
                    lambda address: print(
                        f"{self.name} - My Agents > Connect app\nPaste this pairing address and choose Test connection\n{address}",
                        flush=True,
                    ),
                    lambda code: print(
                        f"Pair within two minutes using {code}", flush=True
                    ),
                    discoverable=discoverable,
                )
            )
        except KeyboardInterrupt:
            pass
        print("Session ended. Restart this app to pair again.", flush=True)

    async def serve(
        self,
        show_address: Callable[[str], None],
        show_code: Callable[[str], None],
        *,
        discoverable=False,
    ):
        """Present the address and code in your trusted UI. Return on disconnect."""
        context, fingerprint = identity()
        finished = asyncio.Event()
        connection = None
        listing = None

        async def accept(reader, writer):
            nonlocal connection
            if connection is not None:
                writer.close()
                return
            connection = asyncio.current_task()
            if listing is not None:
                listing.close()
            server.close()
            try:
                await self._session(reader, writer, show_code)
            except (OSError, EOFError, ValueError, TimeoutError):
                pass  # Fail closed. Do not log untrusted or private frame contents.
            finally:
                writer.close()
                finished.set()

        server = await asyncio.start_server(
            accept,
            "127.0.0.1",
            0,
            family=socket.AF_INET,
            ssl=context,
            ssl_handshake_timeout=10,
            ssl_shutdown_timeout=2,
            limit=32768,
            start_serving=False,
        )
        async with server:
            port = server.sockets[0].getsockname()[1]
            await server.start_serving()
            try:
                address = f"nervos://127.0.0.1:{port}/{fingerprint}"
                if discoverable is True:
                    listing = _register(self.name, address)
                show_address(address)
                async with asyncio.timeout(3600):
                    await finished.wait()
            except TimeoutError:
                pass
            finally:
                if listing is not None:
                    listing.close()
                if connection is not None and not connection.done():
                    connection.cancel()
                    await asyncio.gather(connection, return_exceptions=True)

    async def _session(self, reader, writer, show_code):
        hello = await read(reader)
        session = hello["session"]
        validate(hello, session, "test")
        header = {
            "version": 1,
            "session": session,
            "name": self.name,
            "scope": self.scope,
        }
        code = f"{secrets.randbelow(100_000_000):08d}"
        async with asyncio.timeout(120):
            show_code(code)
            await write(writer, dict(header, kind="challenge"))
            pair = await read(reader, 120)
            validate(pair, session, "pair", "value")
            require(
                isinstance(pair["value"], str)
                and pair["value"].isascii()
                and secrets.compare_digest(pair["value"], code)
            )
        del code, pair
        await write(writer, dict(header, kind="paired"))
        seen = set()
        previous = None
        while len(seen) < 1000:
            check = await read(reader, 900)
            # A completion may cross a cancellation in flight. Never apply it to the next task.
            if previous and self.scope == CANCEL and check.get("action") == "cancel":
                validate(check, session, "cancel", "taskId")
                require(check["taskId"] == previous)
                check = await read(reader, 900)
            validate(check, session, "check", "taskId")
            task_id = identifier(check["taskId"])
            require(task_id not in seen)
            seen.add(task_id)
            await write(writer, dict(header, kind="ready", taskId=task_id))
            submit = await read(reader)
            validate(submit, session, "submit", "taskId", "value")
            require(submit["taskId"] == task_id)
            text = plain(submit["value"], 4000)
            async with asyncio.timeout(120):
                await self._execute(reader, writer, header, task_id, text)
            del submit, text
            previous = task_id

    async def _execute(self, reader, writer, header, task_id, text):
        sequence = 0

        async def emit(kind, **fields):
            nonlocal sequence
            sequence += 1
            await write(
                writer,
                dict(header, kind=kind, taskId=task_id, sequence=sequence, **fields),
            )

        async def invoke():
            return plain(await self.handler(Task(text, emit)), 32000)

        await emit("accepted")
        work = asyncio.create_task(invoke())
        control = asyncio.create_task(read(reader, 120))
        try:
            done, _ = await asyncio.wait(
                (work, control), return_when=asyncio.FIRST_COMPLETED
            )
            if control in done:
                cancel = control.result()
                validate(cancel, header["session"], "cancel", "taskId")
                require(self.scope == CANCEL and cancel["taskId"] == task_id)
                work.cancel()
            try:
                result = await work
            except asyncio.CancelledError:
                if asyncio.current_task().cancelling() or control not in done:
                    raise
                await emit("cancelled")
            except OutcomeUnknown:
                raise EOFError from None
            except Exception:  # noqa: BLE001 - Never expose handler errors or private text to the client.
                await emit("failed")
            else:
                await emit("completed", percent=100, result=result)
        finally:
            control.cancel()
            work.cancel()
            await asyncio.gather(control, work, return_exceptions=True)
