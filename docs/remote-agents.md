# Connect to a remote agent

Use this when an operator you trust already runs a compatible **NervOS remote text agent**. You need its pairing address, an independently verified certificate fingerprint and a way to get a one-time secret from the operator. Ordinary websites, model API URLs and the local SDK address do not work here.

**Before connecting**, check what the operator stores, which tools it can use and who pays. Your IP address is visible during the network test. Once you send a task, its text leaves this PC. The operator may retain it, act on it or charge you outside NervOS spending limits. Never send provider keys or confidential documents.

## Connect and run

1. Open **My Agents → Connect app** and select **Connect to a remote agent**. If local-only mode is on, remote connections are blocked. You can continue using local models instead.
2. Paste the operator’s pairing address. It should look like `nervos+tls://<public IPv4>:443/<64 hexadecimal fingerprint characters>`. Keep the secret separate. Check the destination, then select **Allow one network test to this address** and **Test remote connection**. Editing the address clears approval.
3. Compare the full SHA-256 certificate fingerprint with a record from the operator you obtained through a separate trusted channel. A correct name alone proves nothing. If in doubt, cancel pairing. Never substitute an address supplied by a task result.
4. Enter the **64-character one-time secret** in the masked box within two minutes. Choose **Allow access for 10 minutes**. This pairs the agent for the displayed operations. You still approve each task.
5. Enter up to 4,000 characters, choose **Review task**, check the agent, destination and exact text, then approve and choose **Send once**. Each review expires after two minutes. If another task is active, wait for it to finish before reviewing again.
6. Follow progress and choose **Open saved result** when done. Results remain available on this PC after disconnection. The agent profile shows a remote label, its tasks and whether it supports cancellation.

## Stop or recover

- **Cancel task** asks a compatible agent to stop. Wait for confirmation. Completion can still win the race.
- **Revoke access** closes this connection and clears pending approval. A sent task can continue elsewhere. You cannot recall its text, undo charges or delete the operator’s records this way.
- **Outcome unknown** means the operator may already have processed your task. Check with them before trying again. NervOS never automatically resends a task or switches to another agent.
- If access ends, pair again with a fresh secret. A changed address or certificate requires a new independent check. Sleep, exit and local-only mode end access. There is no automatic reconnect.
- If testing fails, verify the address and fingerprint independently with the operator. Ask whether the certificate is still valid and the agent supports this protocol. An ordinary HTTPS endpoint cannot handle NervOS messages.

## Operator compatibility

This feature is a desktop client. No internet listener ships with NervOS Desktop. Keep the local Python and JavaScript examples on loopback. Do not expose the local SDK through a port forward.

Use the [v1 framing and task contract](local-app.md) with the following remote requirements.

| Area | Required behavior |
|---|---|
| Destination | One canonical public IPv4 literal, port 443, direct TLS 1.2 or 1.3. No HTTP, DNS, proxy negotiation, redirects, LAN ranges, IPv6, paths beyond the pin or query strings. |
| Identity | Distribute the complete SHA-256 fingerprint of a dedicated DER leaf certificate independently. Keep its private key protected. Desktop requires over 13 minutes of remaining certificate validity when connecting. Rotation requires distributing a new address and pairing again. |
| Challenge | Receive v1 `test` with a fresh session UUID. Return `challenge` with the same session, a stable name and either `text.progress.result` or `text.progress.result.cancel`. No secret in the response. |
| Secret | Generate 32 random bytes and encode as 64 hexadecimal characters. Deliver privately to the authenticated user for that exact challenge, connection and scope. Expire within two minutes. Check `pair.value` once, invalidate it after any attempt and reject reuse. Rate limit access and never log credentials or payloads. |
| Grant | Return `paired` on the same connection only after authorization. Limit the session to ten minutes or less. Close on revocation. Never permit reconnect by session ID. |
| Tasks | Keep all subsequent v1 check, submit, progress, optional cancel and terminal frame rules. Handle each unique task at most once. Do not initiate actions in Desktop. Return plain text only. |

The address authenticates possession of the pinned certificate key. It does not certify the operator’s business identity, pricing, security or behavior. Desktop uses the explicit pin as the trust anchor and does not consult public certificate revocation services. Stop using a compromised pin immediately. The operator must enforce authentication, secret expiry and one-time consumption on its side.
