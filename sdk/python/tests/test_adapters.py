import asyncio
import unittest
from unittest.mock import AsyncMock, Mock, patch

from nervos_agent._protocol import InvalidFrame
from nervos_agent.adapters import _reply, local_api_agent, runnable_agent
from nervos_agent.agent import OutcomeUnknown
from nervos_agent.check import check

ADDRESS = "nervos-api://127.0.0.1:4200/" + "A" * 64 + "/" + "1" * 64


class AdapterTests(unittest.IsolatedAsyncioTestCase):
    async def test_runnable_only_receives_approved_text_once(self):
        runnable = AsyncMock()
        runnable.ainvoke.return_value = "Done"
        agent = runnable_agent("Text", runnable)
        self.assertEqual(agent.scope, "text.progress.result")
        address = asyncio.Future()
        codes = []
        with patch("nervos_agent.agent._register") as listing:
            server = asyncio.create_task(agent.serve(address.set_result, codes.append))
            async with asyncio.timeout(10):
                endpoint = await address
                listing.assert_not_called()
                runnable.ainvoke.assert_not_awaited()
                self.assertEqual(
                    await check(endpoint, lambda: codes[0]), "Task completed"
                )
                await server
        runnable.ainvoke.assert_awaited_once_with(
            "Synthetic example. Read this example."
        )

    async def test_no_api_on_failed_pairing(self):
        with patch("nervos_agent.adapters.pinned") as connect:
            agent = local_api_agent("API", ADDRESS)
            self.assertEqual(agent.scope, "text.progress.result")
            address = asyncio.Future()
            codes = []
            server = asyncio.create_task(agent.serve(address.set_result, codes.append))
            async with asyncio.timeout(10):
                endpoint = await address
                with self.assertRaises(EOFError):
                    await check(
                        endpoint,
                        lambda: "99999999" if codes[0] != "99999999" else "00000000",
                    )
                await server
            connect.assert_not_called()

    def test_unsupported_destinations(self):
        for address in (
            ADDRESS.replace("127.0.0.1", "localhost"),
            ADDRESS.replace("4200", "1023"),
            ADDRESS + "?x",
            ADDRESS.replace("127.0.0.1", "192.0.2.1"),
            ADDRESS[:-1],
        ):
            with self.assertRaises(InvalidFrame):
                local_api_agent("API", address)
        with self.assertRaises(TypeError):
            runnable_agent("Example", object())

    async def test_api_refuses_redirect_ambiguous_length_and_encoding(self):
        for message in (
            b"302 Found\r\nLocation: https://example.invalid",
            b"200 OK\r\nTransfer-Encoding: chunked",
            b"200 OK\r\nContent-Length: 1",
            b"200 OK\r\nContent-Encoding: gzip",
            b"200 OK\r\nContent-Length: 96001",
        ):
            reader = asyncio.StreamReader()
            reader.feed_data(
                b"HTTP/1.1 "
                + message
                + b"\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: 1\r\n\r\na"
            )
            reader.feed_eof()
            with self.assertRaises(InvalidFrame):
                await _reply(reader)

    async def test_after_submission_loss_never_retries(self):
        agent = local_api_agent("API", ADDRESS)
        task = AsyncMock()
        task.text = "synthetic"
        reader = asyncio.StreamReader()
        reader.feed_eof()
        writer = AsyncMock()
        writer.write = Mock()
        writer.close = Mock()
        with patch(
            "nervos_agent.adapters.pinned", return_value=(reader, writer)
        ) as contact:
            with self.assertRaises(OutcomeUnknown):
                await agent.handler(task)
            contact.assert_awaited_once()
            writer.write.assert_called_once()
            writer.close.assert_called_once()
