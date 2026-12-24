// The official rule files, in their own thread. See official-core.js.
let checker;

// Downloads one JSON file and reports the bytes as they arrive.
async function loadJson(base, name, size, report) {
  const response = await fetch(new URL(`official/${name}`, base));
  if (!response.ok) throw new Error(`${name} could not be loaded (${response.status}).`);
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let done = 0, text = "";
  for (;;) {
    const part = await reader.read();
    if (part.done) break;
    done += part.value.length;
    text += decoder.decode(part.value, { stream: true });
    report(done, size);
  }
  return JSON.parse(text + decoder.decode());
}

async function start(base) {
  const own = (name) => new URL(`lib/${name}`, base).href;
  importScripts(own("saxon-shim.js"), own("SaxonJS2N.js"), own("official-core.js"));
  const [schemaCheck, index] = await Promise.all([import(own("schema-check.js")), loadJson(base, "scenarios.json", 0, () => {})]);
  const load = (name) => loadJson(base, name, index.sizes[name], (done, total) =>
    self.postMessage({ type: "progress", done, total, unit: "bytes" }));
  checker = self.createOfficialChecker({
    saxon: self.module.exports, schemaCheck, scenarios: index.scenarios, loadRules: load, loadSchemas: load });
}

self.onmessage = async ({ data }) => {
  try {
    if (data.type === "start") { await start(data.base); self.postMessage({ type: "ready" }); return; }
    self.postMessage({ type: "answer", id: data.id, value: await checker.check(data.value) });
  } catch (error) {
    self.postMessage({ type: "failed", id: data.id, message: String(error?.message ?? error) });
  }
};
