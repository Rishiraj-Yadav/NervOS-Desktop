# 0023 · Plugin Center and native Gmail

Accepted for the E10 source build by explicit user request. Extends the original MVP account connector exclusion and five-page design. Decision 0012 still governs MCP.

The generic server exposed its own Google authorization response as tool text. NervOS could not verify when that callback finished. Parsing arbitrary server text for links or credentials would delegate trust to an unverified server. A curated, built-in connector can pin Google destinations and verify the mailbox before reporting success. No downloaded code, background service or marketplace is introduced.

One Windows user can connect one mailbox. Use browser OAuth with PKCE and a temporary loopback callback. Keep grants outside SQLite. Treat each Gmail search as a user-approved read for one eligible native model agent under its current external-tool policy. The selected agent never receives credentials. A separate immutable model review covers the excerpts the user elects to transfer. Existing MCP and paired agents do not inherit access.

The provider requires a registered Desktop client and restricted-scope review before public distribution. Local disconnect removes the stored user grant. Google-side revocation is separate. See [operator steps](../plugins.md) and [checks](../testing.md#e10-plugins).
