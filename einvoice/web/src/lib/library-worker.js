// Our library, compiled to WebAssembly, in its own thread.
// Tells the .NET runtime that this worker is ours, not one of its own thread workers.
self.dotnetSidecar = true;
let bridge;

async function start(base) {
  const { dotnet } = await import(new URL("dotnet/dotnet.js", base).href);
  const runtime = await dotnet
    .withModuleConfig({ onDownloadResourceProgress: (done, total) =>
      self.postMessage({ type: "progress", done, total, unit: "files" }) })
    .create();
  bridge = (await runtime.getAssemblyExports("Page.Wasm")).Bridge;
}

const actions = {
  check: (bytes) => bridge.Check(bytes),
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
