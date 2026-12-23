"""Verify the exact certificate before writing any application bytes."""

import asyncio
import contextlib
import datetime as dt
import hashlib
import secrets
import ssl

from cryptography import x509

from ._protocol import require


async def pinned(port, fingerprint):
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    context.minimum_version = ssl.TLSVersion.TLSv1_2
    context.options |= ssl.OP_NO_TICKET | ssl.OP_NO_RENEGOTIATION
    context.check_hostname = False
    # The trusted paste supplies the full leaf pin. Verify before writing any frames.
    context.verify_mode = ssl.CERT_NONE
    async with asyncio.timeout(10):
        reader, writer = await asyncio.open_connection(
            "127.0.0.1",
            port,
            ssl=context,
            server_hostname="127.0.0.1",
            ssl_shutdown_timeout=2,
        )
    try:
        leaf = writer.get_extra_info("ssl_object").getpeercert(binary_form=True)
        require(
            secrets.compare_digest(
                hashlib.sha256(leaf).hexdigest(), fingerprint.lower()
            )
        )
        cert = x509.load_der_x509_certificate(leaf)
        require(
            cert.not_valid_before_utc
            <= dt.datetime.now(dt.UTC)
            <= cert.not_valid_after_utc
        )
        return reader, writer
    except BaseException:
        await close_tls(writer)
        raise


async def close_tls(writer):
    writer.close()
    with contextlib.suppress(OSError, TimeoutError):
        async with asyncio.timeout(3):
            await writer.wait_closed()
