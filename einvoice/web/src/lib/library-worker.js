// Our library, compiled to WebAssembly, in its own thread.
// Tells the .NET runtime that this worker is ours, not one of its own thread workers.
self.dotnetSidecar = true;
let bridge;

async function start(base) {
  const own = (path) => new URL(path, base).href;
  importScripts(own("lib/downloads.js"));
  const sizes = await (await fetch(own("sizes.json"))).json();
  const downloads = self.createDownloads(base, sizes, (done, total) => self.postMessage({ type: "progress", done, total }));
  const { dotnet } = await import(own("dotnet/dotnet.js"));
  const runtime = await dotnet
    // The runtime loads its scripts itself. Everything else goes through the counter.
    .withResourceLoader((type, name) => type === "dotnetjs" || type.startsWith("js-module") ? undefined : downloads.open(`dotnet/${name}`))
    .create();
  bridge = (await runtime.getAssemblyExports("Page.Wasm")).Bridge;
}

const actions = {
  check: ({ bytes, country, today }) => bridge.Check(bytes, country, today),
  extract: (bytes) => bridge.Extract(bytes),
  create: (form) => bridge.Create(JSON.stringify(form)),
};

self.onmessage = async ({ data }) => {
  try {
    if (data.type === "start") { await start(data.base); self.postMessage({ type: "ready" }); return; }
    self.postMessage({ type: "answer", id: data.id, value: JSON.parse(actions[data.type](data.value)) });
  } catch (error) {
    self.postMessage({ type: "failed", id: data.id, message: String(error?.message ?? error) });
  }
};
