// Starts the two checkers, each in its own Web Worker, and talks to them.
self.Engine = class {
  constructor(script, onProgress) {
    this.script = script;
    this.onProgress = onProgress;
    this.start();
  }

  start() {
    this.waiting = new Map();
    this.next = 0;
    this.queue = Promise.resolve();
    this.latest = 0;
    this.worker = this.open();
    this.ready = new Promise((resolve, reject) => { this.started = resolve; this.refused = reject; });
    this.ready.catch(() => {});
    this.worker.onmessage = ({ data }) => this.receive(data);
    this.worker.onerror = (event) => this.refused(new Error(event.message || "The checker could not start."));
    this.worker.postMessage({ type: "start", base: document.baseURI });
  }

  // Sandboxed viewers may refuse a worker from a file. A worker that loads the same file works there.
  open() {
    const url = new URL(`lib/${this.script}`, document.baseURI).href;
    try { return new Worker(url); }
    catch {
      const source = `importScripts(${JSON.stringify(url)});`;
      return new Worker(URL.createObjectURL(new Blob([source], { type: "text/javascript" })));
    }
  }

  receive(message) {
    if (message.type === "progress") { this.onProgress(message); return; }
    if (message.type === "ready") { this.started(); return; }
    const waiting = this.waiting.get(message.id);
    if (!waiting) { this.refused(new Error(message.message)); return; }
    this.waiting.delete(message.id);
    if (message.type === "answer") waiting.resolve(message.value);
    else waiting.reject(new Error(message.message));
  }

  async ask(type, value) {
    await this.ready;
    const id = ++this.next;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.worker.terminate(); this.start();
        reject(new Error("The check took longer than two minutes, so it was stopped."));
      }, 120000);
      const finish = (done) => (result) => { clearTimeout(timer); done(result); };
      this.waiting.set(id, { resolve: finish(resolve), reject: finish(reject) });
      this.worker.postMessage({ type, id, value });
    });
  }

  // Runs one check at a time. If newer text arrives meanwhile, only the newest is checked:
  // older requests get null.
  check(bytes, country, today) {
    const mine = ++this.latest;
    const run = this.queue.then(() => mine === this.latest ? this.ask("check", { bytes, country, today }) : null);
    this.queue = run.catch(() => {});
    return run;
  }
};
