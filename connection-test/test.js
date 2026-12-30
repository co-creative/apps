"use strict";
const at = id => document.getElementById(id);
const say = (kind, text) => { at("status").className = kind; at("status").textContent = text; };
const add = (who, text) => { const item = document.createElement("li"); item.textContent = `${who} · ${new Date().toLocaleTimeString()}\n${text}`; at("log").append(item); };
const isPort = port => /^\d{2,5}$/.test(port);
let connection = null; // { port, secret }, only for this tab

const call = (path, options = {}) => fetch(`http://127.0.0.1:${connection.port}${path}`, {
  ...options, headers: { ...options.headers, ...(connection.secret && { authorization: `Bearer ${connection.secret}` }) },
});
const post = (path, text) => call(path, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ text }) });

async function connect(port, code) {
  if (!isPort(port)) return say("off", "That is not a port.");
  connection = { port };
  say("", "Connecting… The browser may ask whether this site may contact this computer.");
  const start = performance.now();
  try {
    const answer = await post("/connect", code);
    if (!answer.ok) return say("off", `The code was refused (${answer.status}). Ask the test program for another link.`);
    connection.secret = (await answer.json()).secret;
    sessionStorage.setItem("connection", JSON.stringify(connection));
    add("page", `connected in ${Math.round(performance.now() - start)} ms`);
    await listen();
  } catch (error) { say("off", `No connection: ${error.message}. Is the test program running, and did the browser give permission?`); }
}

// EventSource can't send the secret in a header, so this reads the events itself.
async function listen() {
  at("send").hidden = false;
  while (connection?.secret) {
    try {
      const answer = await call("/events");
      if (answer.status === 401) { sessionStorage.removeItem("connection"); connection = null; at("send").hidden = true; return say("off", "The test program was started again. Ask it for another link."); }
      say("on", "Connected.");
      const reader = answer.body.pipeThrough(new TextDecoderStream()).getReader();
      for (let rest = ""; ;) {
        const { value, done } = await reader.read();
        if (done) break;
        const parts = (rest + value).split("\n\n"); rest = parts.pop();
        for (const part of parts) {
          const message = JSON.parse(part.split("\n").filter(line => line.startsWith("data:")).map(line => line.slice(5)).join("\n"));
          if (message.from === "status") say("on", message.text === "listening" ? "Connected, and a session is listening." : "Connected. No session is listening.");
          else add("session", message.text);
        }
      }
    } catch { /* try again below */ }
    say("off", "The connection was lost. Trying again…");
    await new Promise(resolve => setTimeout(resolve, 2000));
  }
}

at("connect").onsubmit = event => { event.preventDefault(); connect(at("port").value.trim(), at("code").value); };
at("send").onsubmit = async event => {
  event.preventDefault();
  const text = at("text").value.trim(); if (!text) return;
  try { const answer = await post("/from-page", text); if (!answer.ok) throw new Error(answer.status); add("you", text); at("text").value = ""; }
  catch { add("page", "not sent"); }
};

const link = /^#connect=(\d+)-(.+)$/.exec(location.hash);
if (location.hash) history.replaceState(null, "", location.pathname);
const earlier = sessionStorage.getItem("connection");
if (link) connect(link[1], link[2]);
else if (earlier) { connection = JSON.parse(earlier); listen(); }
