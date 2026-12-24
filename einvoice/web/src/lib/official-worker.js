// The official rule files, in their own thread. See official-core.js.
let checker;

async function start(base) {
  const own = (path) => new URL(path, base).href;
  importScripts(own("lib/downloads.js"), own("lib/unpack.js"), own("lib/saxon-shim.js"), own("lib/official-core.js"));
  const sizes = await (await fetch(own("sizes.json"))).json();
  const downloads = self.createDownloads(base, sizes, (done, total) => self.postMessage({ type: "progress", done, total }));
  const [saxon, schemaCheck, index] = await Promise.all([
    downloads.script("lib/SaxonJS2N.js"), downloads.script("lib/schema-check.js"), downloads.json("official/scenarios.json")]);
  importScripts(saxon);
  checker = self.createOfficialChecker({
    saxon: self.module.exports, schemaCheck: await import(schemaCheck), scenarios: index.scenarios,
    loadRules: async (file) => self.unpackRules(await downloads.json(`official/${file}`)),
    loadText: async (file) => (await downloads.open(`official/${file}`)).text(),
    loadSchemas: (file) => downloads.json(`official/${file}`),
  });
}

self.onmessage = async ({ data }) => {
  try {
    if (data.type === "start") { await start(data.base); self.postMessage({ type: "ready" }); return; }
    self.postMessage({ type: "answer", id: data.id, value: await checker.check(data.value.bytes, data.value.country, data.value.today) });
  } catch (error) {
    self.postMessage({ type: "failed", id: data.id, message: String(error?.message ?? error) });
  }
};
