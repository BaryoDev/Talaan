// Serves a folder the way a strict host does: tight content security policy, optional wrong
// content types, optional sandboxed frame. Usage: node server.mjs <folder> <port>
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { extname, join, normalize } from "node:path";

const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".json": "application/json",
  ".css": "text/css", ".txt": "text/plain", ".xml": "application/xml", ".wasm": "application/wasm" };

export function csp({ evalAllowed = false } = {}) {
  const cdn = "https://cdnjs.cloudflare.com https://cdn.jsdelivr.net https://unpkg.com";
  return ["default-src 'self'",
    `script-src 'self' 'unsafe-inline' 'wasm-unsafe-eval' ${evalAllowed ? "'unsafe-eval' " : ""}blob: ${cdn}`,
    "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com", "font-src https://fonts.gstatic.com data:",
    "img-src 'self' data: blob:", "worker-src 'self' blob:", "connect-src 'self'", "object-src 'none'"].join("; ");
}

// options.wrongTypes: .wasm and .json arrive as application/octet-stream or text/plain
// options.framed: "/frame" serves a page that shows the site in an opaque-origin sandbox
export function serve(folder, port, options = {}) {
  const server = createServer(async (request, response) => {
    const path = decodeURIComponent(new URL(request.url, "http://x").pathname);
    if (path === "/frame") {
      response.writeHead(200, { "content-type": "text/html" });
      response.end('<!DOCTYPE html><title>frame</title><iframe src="/index.html" sandbox="allow-scripts allow-forms" style="width:100%;height:95vh;border:0"></iframe>');
      return;
    }
    try {
      const file = join(folder, normalize(path === "/" ? "/index.html" : path));
      const body = await readFile(file);
      const type = options.wrongTypes && extname(file) === ".wasm" ? "text/plain"
        : types[extname(file)] ?? "application/octet-stream";
      response.writeHead(200, { "content-type": type, "content-security-policy": csp(options),
        "x-content-type-options": "nosniff", "access-control-allow-origin": "*", "cache-control": "no-store" });
      response.end(body);
    } catch { response.writeHead(404); response.end("not found"); }
  });
  return new Promise((ready) => server.listen(port, "127.0.0.1", () => ready(server)));
}

if (process.argv[1]?.endsWith("server.mjs")) {
  await serve(process.argv[2], Number(process.argv[3] ?? 8080));
  console.log(`http://127.0.0.1:${process.argv[3] ?? 8080}/`);
}
