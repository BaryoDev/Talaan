// SaxonJS is published on npm for Node.js. Its engine needs nothing from Node to run a
// compiled stylesheet, so inside a Web Worker these few names are enough. The SaxonJS file
// itself is shipped unmodified, as its licence asks.
self.global = self;
self.module = { exports: {} };
self.exports = self.module.exports;
self.require = function (name) {
  if (name === "util") return { TextEncoder: self.TextEncoder, TextDecoder: self.TextDecoder };
  if (name === "url") return { URL: self.URL, fileURLToPath: (url) => String(url) };
  if (name === "stream") return { Stream: function () {} };
  if (name === "path") return { resolve: (...parts) => "/" + parts.join("/").replace(/^\/+/, "") };
  return {}; // fs, axios: only for reading files and the network
};
