// Packs a folder of .xsd files into one .json file: { "relative path": "unchanged text" }.
// Usage: node schemas.cjs <resources folder> <sub folder> <out file> [main documents to keep...]
const fs = require("fs"), path = require("path");
const [, , root, sub, out, ...keep] = process.argv;
const files = {};
for (const entry of fs.readdirSync(path.join(root, sub), { recursive: true })) {
  if (!entry.endsWith(".xsd")) continue;
  if (entry.includes("maindoc/") && !keep.some((name) => entry.endsWith(name))) continue;
  files[`${sub}/${entry}`] = fs.readFileSync(path.join(root, sub, entry), "utf8");
}
fs.writeFileSync(out, JSON.stringify(files, null, 1));
console.log(`${out}: ${Object.keys(files).length} files`);
