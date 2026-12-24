// Downloads files and reports the bytes as they arrive, all running downloads added up.
self.createDownloads = function (base, sizes, report) {
  let done = 0, total = 0, running = 0;

  // A normal Response whose bytes are counted on the way through.
  async function open(path) {
    const size = sizes[path] ?? 0;
    if (!running++) done = total = 0;
    total += size;
    let counted = 0;
    const finish = () => { done += size - counted; counted = size; running--; report(done, total); };
    const response = await fetch(new URL(path, base));
    if (!response.ok) { finish(); throw new Error(`${path} could not be loaded (${response.status}).`); }
    const reader = response.body.getReader();
    const body = new ReadableStream({
      async pull(controller) {
        const part = await reader.read();
        if (part.done) { finish(); controller.close(); return; }
        // Never count more than the known size, so the bar cannot pass its end.
        const step = Math.min(part.value.length, size - counted);
        counted += step; done += step;
        report(done, total);
        controller.enqueue(part.value);
      },
      cancel: (reason) => reader.cancel(reason),
    });
    return new Response(body, { headers: { "content-type": response.headers.get("content-type") ?? "" } });
  }

  // A script as a blob address, so that loading it is counted too.
  async function script(path) {
    const text = await (await open(path)).text();
    return URL.createObjectURL(new Blob([text], { type: "text/javascript" }));
  }

  return { open, script, json: async (path) => (await open(path)).json() };
};
