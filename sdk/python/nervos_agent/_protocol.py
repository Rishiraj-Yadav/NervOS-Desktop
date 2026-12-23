"""Bounded v1 messages. No untrusted text is interpreted as a command."""

import asyncio
import json
import unicodedata
import uuid

BASE = "text.progress.result"
CANCEL = BASE + ".cancel"


class InvalidFrame(ValueError):
    pass


def require(condition):
    if not condition:
        raise InvalidFrame("Invalid NervOS message")


def plain(text, limit):
    require(isinstance(text, str) and text.strip() and len(text) <= limit)
    require(
        all(
            c in "\r\n\t" or unicodedata.category(c) not in {"Cc", "Cf", "Cs"}
            for c in text
        )
    )
    require(len(text.encode("utf-16-le")) <= 2 * limit)
    return text


def identifier(value):
    require(isinstance(value, str) and len(value) == 36)
    parsed = uuid.UUID(value)
    require(parsed.int and str(parsed) == value)
    return value


def _unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs))
    return result


async def read(reader, timeout=10, *, limit=32768):
    async with asyncio.timeout(timeout):
        length = int.from_bytes(await reader.readexactly(4), "big")
        require(2 <= length <= limit)
        data = await reader.readexactly(length)
    try:
        frame = json.loads(data.decode("utf-8"), object_pairs_hook=_unique)
    except (ValueError, RecursionError):
        raise InvalidFrame("Invalid JSON") from None
    require(
        isinstance(frame, dict)
        and type(frame.get("version")) is int
        and frame["version"] == 1
    )
    identifier(frame.get("session"))
    return frame


def validate(frame, session, action, *fields):
    require(set(frame) == {"version", "action", "session", *fields})
    require(frame["session"] == session and frame["action"] == action)


async def write(writer, frame):
    data = json.dumps(frame, ensure_ascii=False, separators=(",", ":")).encode()
    require(len(data) <= 262144)
    writer.write(len(data).to_bytes(4, "big") + data)
    async with asyncio.timeout(5):
        await writer.drain()


def validate_name(name):
    if (
        not isinstance(name, str)
        or not 1 <= len(name) <= 64
        or name.strip() != name
        or not any(c.isalpha() or c.isdecimal() for c in name)
        or not all(
            ord(c) <= 65535 and (c.isalpha() or c.isdecimal() or c in " .-_")
            for c in name
        )
    ):
        raise ValueError(
            "Give the agent a short name using letters, numbers, spaces, periods or hyphens"
        )
