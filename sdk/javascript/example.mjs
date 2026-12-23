import { serveText } from "./adapter.mjs";

const api = await serveText(text => "Word count: " + text.trim().split(/\s+/u).length);
console.log("Paste this private connection into connect_api.py only. Keep this window open.");
console.log(api.connection);
