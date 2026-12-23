"""Opt in to a temporary listing in the current Windows session."""

import sys
from multiprocessing.shared_memory import SharedMemory

from ._protocol import validate_name

_PREFIX = "Local\\NervOS.Apps.v1."


def _register(name, address, prefix=_PREFIX):
    validate_name(name)
    data = f"1|{name}|{address}".encode()
    if sys.platform != "win32" or len(data) >= 512:
        return None
    for index in range(16):
        try:
            slot = SharedMemory(name=f"{prefix}{index}", create=True, size=512)
        except FileExistsError:
            continue
        except OSError:
            return None
        slot.buf[:] = data.ljust(512, b"\0")
        return slot
    return None
