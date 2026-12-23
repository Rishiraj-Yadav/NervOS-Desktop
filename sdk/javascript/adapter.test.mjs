import test from "node:test";
import assert from "node:assert/strict";
import { request } from "node:https";
import { X509Certificate } from "node:crypto";
import { serveText } from "./adapter.mjs";

test("only authenticated, bounded plain text reaches the handler", async t => {
  let calls = 0;
  const api = await serveText(input => {
    calls++;
    if (input === "fail") throw Error("private detail");
    return input;
  });
  t.after(() => api.close());
  const url = new URL(api.connection);
  const [, pin, token] = url.pathname.split("/");
  function send(body, key = token) {
    return new Promise((resolve, reject) => {
      const req = request({
        host: "127.0.0.1", port: url.port, path: "/v1/text", method: "POST",
        agent: false, rejectUnauthorized: false,
        headers: { Authorization: "Bearer " + key, "Content-Length": Buffer.byteLength(body),
          "Content-Type": "text/plain; charset=utf-8" }
      }, res => {
        let output = "";
        res.setEncoding("utf8");
        res.on("data", chunk => output += chunk);
        res.on("end", () => resolve([res.statusCode, output]));
      });
      req.on("error", reject);
      req.on("socket", socket => socket.once("secureConnect", () => {
        const actual = new X509Certificate(socket.getPeerCertificate().raw).fingerprint256;
        if (actual.replaceAll(":", "") !== pin) return req.destroy(Error("Wrong certificate"));
        req.end(body);
      }));
    });
  }
  assert.deepEqual(await send("private", "0".repeat(64)), [403, ""]);
  assert.deepEqual(await send("x".repeat(4001)), [400, ""]);
  assert.deepEqual(await send("a\u202eb"), [400, ""]);
  assert.equal(calls, 0);
  assert.deepEqual(await send("one two"), [200, "one two"]);
  assert.deepEqual(await send("fail"), [500, ""]);
  assert.equal(calls, 2);
});
