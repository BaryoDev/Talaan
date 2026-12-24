// Shortens a compiled rule file for download. The compiled files repeat the same long texts
// (mostly namespace lists) thousands of times. Here each such text is stored once, and its
// place holds the number of the text. lib/unpack.js puts them back; this script checks that the
// result is exactly the original before it writes anything.
// Usage: node pack-rules.cjs <in.sef.json> <out.json>
const fs = require("fs"), path = require("path");
const [, , input, output] = process.argv;
const unpack = new Function("self", `${fs.readFileSync(path.join(__dirname, "../lib/unpack.js"), "utf8")}; return self.unpackRules;`)({});

const original = fs.readFileSync(input, "utf8");
const tree = JSON.parse(original);
const counts = new Map();
(function visit(value) {
  if (typeof value === "string") counts.set(value, (counts.get(value) ?? 0) + 1);
  else if (typeof value === "number") throw new Error("This file holds numbers, so numbers cannot stand for texts.");
  else if (value && typeof value === "object") Object.values(value).forEach(visit);
})(tree);
const texts = [...counts].filter(([text, count]) => count > 1 && text.length >= 12).sort((a, b) => b[1] - a[1]).map(([text]) => text);
const numbers = new Map(texts.map((text, index) => [text, index]));
const shorten = (value) => typeof value === "string" ? numbers.get(value) ?? value
  : Array.isArray(value) ? value.map(shorten)
  : value && typeof value === "object" ? Object.fromEntries(Object.entries(value).map(([key, inner]) => [key, shorten(inner)])) : value;

const packed = JSON.stringify({ texts, rules: shorten(tree) });
if (JSON.stringify(unpack(JSON.parse(packed))) !== JSON.stringify(tree)) throw new Error(`${input}: unpacking does not give the original back.`);
fs.writeFileSync(output, packed);
console.log(`${path.basename(output)}: ${(original.length / 1e6).toFixed(1)} -> ${(packed.length / 1e6).toFixed(1)} MB`);
