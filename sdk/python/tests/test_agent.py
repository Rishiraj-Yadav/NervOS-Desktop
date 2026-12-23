import asyncio
import contextlib
import io
import ssl
import unittest
import uuid

from nervos_agent import Agent
from nervos_agent._protocol import InvalidFrame, plain, read, write
from nervos_agent.check import check


class ProtocolTests(unittest.IsolatedAsyncioTestCase):
    def test_text_and_name_boundaries(self):
        self.assertEqual(plain("😀" * 2000, 4000), "😀" * 2000)
        for bad in ("😀" * 2001, " ", "\0", "\u202eHello", "\ud800", 4):
            with self.assertRaises(InvalidFrame):
                plain(bad, 4000)
        for bad in ("", "fake\napp", "..", "x" * 65):
            with self.assertRaises(ValueError):
                Agent(bad, lambda x: x)

    async def test_duplicate_fields_malformed_frames_and_limits(self):
        for data in (b'{"version":1,"version":1}', b"\xff", b"[" * 2000, b"x" * 32769):
            reader = asyncio.StreamReader()
            reader.feed_data(len(data).to_bytes(4, "big") + data)
            with self.assertRaises(InvalidFrame):
                await read(reader)

    async def start(self, handler, cancel=True):
        address = asyncio.Future()
        self.codes = []
        agent = Agent("Test assistant", handler, cancellable=cancel)
        self.server = asyncio.create_task(
            agent.serve(address.set_result, self.codes.append)
        )
        self.addAsyncCleanup(self.stop)
        return await asyncio.wait_for(address, 5)

    async def stop(self):
        if not self.server.done():
            self.server.cancel()
        await asyncio.gather(self.server, return_exceptions=True)

    async def test_independent_checker(self):
        async def handle(task):
            await task.progress(40)
            return "Synthetic result"

        address = await self.start(handle)
        self.assertEqual(await check(address, lambda: self.codes[0]), "Task completed")

    async def test_cancel_is_cooperative(self):
        stopped = asyncio.Event()

        async def handle(task):
            try:
                await task.progress(10)
                await asyncio.sleep(5)
            finally:
                stopped.set()

        address = await self.start(handle)
        result = await check(address, lambda: self.codes[0], cancel=True)
        self.assertEqual(result, "Cancellation confirmed")
        self.assertTrue(stopped.is_set())

    async def test_bad_code_delivers_no_input(self):
        received = []

        async def handle(task):
            received.append(task.text)
            return "unreachable"

        address = await self.start(handle)
        with self.assertRaises((EOFError, OSError)):
            await check(
                address,
                lambda: "00000000" if self.codes[0] != "00000000" else "11111111",
            )
        self.assertFalse(received)

    async def test_wrong_pin_stops_before_code(self):
        address = await self.start(lambda task: None)
        with self.assertRaises(InvalidFrame):
            await check(
                address[:-1] + ("0" if address[-1] != "0" else "1"), lambda: "00000000"
            )
        self.assertEqual([], self.codes)

    async def test_unsupported_cancel_never_submits(self):
        received = []
        address = await self.start(received.append, False)
        with self.assertRaises(InvalidFrame):
            await check(address, lambda: self.codes[0], cancel=True)
        self.assertFalse(received)

    async def test_secret_exception_never_echoed(self):
        async def handle(task):
            raise RuntimeError("private-example")

        output = io.StringIO()
        with contextlib.redirect_stderr(output), contextlib.redirect_stdout(output):
            address = await self.start(handle)
            with self.assertRaises(InvalidFrame):
                await check(address, lambda: self.codes[0])
        self.assertNotIn("private-example", output.getvalue())

    async def pair(self, handler):
        address = await self.start(handler)
        port = int(address.split(":")[-1].split("/")[0])
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
        context.check_hostname = False
        context.verify_mode = ssl.CERT_NONE
        reader, writer = await asyncio.open_connection("127.0.0.1", port, ssl=context)
        self.addCleanup(writer.close)
        self.header = {"version": 1, "session": str(uuid.uuid4())}
        await write(writer, dict(self.header, action="test"))
        self.assertEqual((await read(reader))["kind"], "challenge")
        await write(writer, dict(self.header, action="pair", value=self.codes[0]))
        self.assertEqual((await read(reader))["kind"], "paired")
        return reader, writer

    async def test_replay_is_rejected(self):
        calls = []

        async def handle(task):
            calls.append(task.text)
            return "done"

        reader, writer = await self.pair(handle)
        frame = dict(self.header, action="check", taskId=str(uuid.uuid4()))
        await write(writer, frame)
        self.assertEqual((await read(reader))["kind"], "ready")
        await write(writer, dict(frame, action="submit", value="synthetic"))
        self.assertEqual((await read(reader))["kind"], "accepted")
        self.assertEqual((await read(reader))["kind"], "completed")
        await write(writer, frame)
        self.assertEqual(await asyncio.wait_for(reader.read(), 3), b"")
        self.assertEqual(calls, ["synthetic"])

    async def test_invalid_progress_fails_without_result(self):
        async def handle(task):
            await task.progress(30)
            await task.progress(30)
            return "invalid"

        reader, writer = await self.pair(handle)
        frame = dict(self.header, action="check", taskId=str(uuid.uuid4()))
        await write(writer, frame)
        await read(reader)
        await write(writer, dict(frame, action="submit", value="synthetic"))
        self.assertEqual((await read(reader))["kind"], "accepted")
        self.assertEqual((await read(reader))["kind"], "progress")
        terminal = await read(reader)
        self.assertEqual(terminal["kind"], "failed")
        self.assertNotIn("result", terminal)

    async def test_wrong_session_cannot_submit(self):
        calls = []
        reader, writer = await self.pair(calls.append)
        frame = dict(self.header, action="check", taskId=str(uuid.uuid4()))
        await write(writer, frame)
        await read(reader)
        await write(
            writer,
            dict(frame, action="submit", session=str(uuid.uuid4()), value="wrong"),
        )
        self.assertEqual(await asyncio.wait_for(reader.read(), 3), b"")
        self.assertEqual([], calls)


if __name__ == "__main__":
    unittest.main()
