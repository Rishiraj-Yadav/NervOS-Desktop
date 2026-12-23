import { randomBytes, timingSafeEqual, X509Certificate } from "node:crypto";
import { createServer } from "node:https";
import { once } from "node:events";
import selfsigned from "selfsigned";

const type = "text/plain; charset=utf-8";
function valid(text, limit) {
  return typeof text === "string" && text.length <= limit && text.trim() &&
    !/[\p{Cf}\p{Cs}\p{Cc}]/u.test(text.replace(/[\r\n\t]/g, ""));
}

// The developer starts this listener. The HTTPS descriptor must stay private.
export async function serveText(handler) {
  if (typeof handler !== "function") throw new TypeError("Provide a text handler");
  const keys = await selfsigned.generate([{ name: "commonName", value: "localhost" }],
    { keySize: 2048, algorithm: "sha256" });
  const pin = new X509Certificate(keys.cert).fingerprint256.replaceAll(":", "");
  const token = randomBytes(32).toString("hex");
  const expected = Buffer.from("Bearer " + token);
  let running = false;
  const server = createServer({
    cert: keys.cert, key: keys.private, minVersion: "TLSv1.2",
    maxHeaderSize: 8192, requestTimeout: 15000, headersTimeout: 10000
  }, async (req, res) => {
    const reject = (status) => res.writeHead(status, { Connection: "close" }).end();
    const auth = Buffer.from(req.headers.authorization ?? "");
    if (auth.length !== expected.length || !timingSafeEqual(auth, expected)) return reject(403);
    const length = Number(req.headers["content-length"]);
    if (req.method !== "POST" || req.url !== "/v1/text" ||
        req.headers["content-type"] !== type || req.headers["transfer-encoding"] ||
        req.headers["content-encoding"] || !(length > 0 && length <= 12000)) return reject(400);
    if (running) return reject(409);
    running = true;
    try {
      const chunks = [];
      for await (const chunk of req) chunks.push(chunk);
      const text = new TextDecoder("utf-8", { fatal: true, ignoreBOM: true }).decode(Buffer.concat(chunks));
      if (!valid(text, 4000)) return reject(400);
      const result = await handler(text);
      if (!valid(result, 32000)) return reject(500);
      res.writeHead(200, {
        "Content-Type": type, "Content-Length": Buffer.byteLength(result)
      }).end(result);
    } catch {
      reject(500);
    } finally {
      running = false;
    }
  });
  server.maxConnections = 8;
  server.keepAliveTimeout = 3000;
  server.setTimeout(65000);
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  return {
    connection: ["nervos-api://127.0.0.1:" + server.address().port, pin, token].join("/"),
    close() { server.close(); server.closeAllConnections(); }
  };
}
