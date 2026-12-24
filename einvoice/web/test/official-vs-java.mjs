// Checks the official column itself: runs its browser code in Node on local invoices and compares
// verdict and rule ids with reports written by the official Java validator.
// Usage: node official-vs-java.mjs <dist> <folder of *-report.xml> <invoice files...>
// TODAY=2027-01-04 chooses the rules in force on that day.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import vm from "node:vm";
import { pathToFileURL } from "node:url";

const [, , dist, reports, ...files] = process.argv;
const context = vm.createContext({ console, TextEncoder, TextDecoder, URL, setTimeout, clearTimeout, performance });
context.self = context;
const load = (file) => vm.runInContext(fs.readFileSync(path.join(dist, "lib", file), "utf8"), context, { filename: file });
load("unpack.js"); load("saxon-shim.js"); load("SaxonJS2N.js"); load("official-core.js");
// An ES module named .js: Node only takes it as one under another name.
const module = path.join(fs.mkdtempSync(path.join(os.tmpdir(), "schema-check-")), "schema-check.mjs");
fs.copyFileSync(path.join(dist, "lib/schema-check.js"), module);
context.schemaCheck = await import(pathToFileURL(module));
const json = (file) => vm.runInContext("JSON.parse", context)(fs.readFileSync(path.join(dist, "official", file), "utf8"));
const { check } = context.createOfficialChecker({
  saxon: context.module.exports, schemaCheck: context.schemaCheck, scenarios: json("scenarios.json").scenarios,
  loadRules: async (file) => context.unpackRules(json(file)), loadSchemas: async (file) => json(file),
  loadText: async (file) => fs.readFileSync(path.join(dist, "official", file), "utf8"),
});

let same = 0, different = 0;
for (const file of files) {
  const reportFile = path.join(reports, path.basename(file, ".xml") + "-report.xml");
  if (!fs.existsSync(reportFile)) { console.log(`no report: ${file}`); different++; continue; }
  const report = fs.readFileSync(reportFile, "utf8");
  const javaAccepted = /<rep:accept[\s>]/.test(report);
  const javaIds = [...report.matchAll(/<rep:message [^>]*?code="([^"]+)"[^>]*?>/g)]
    .filter((m) => /id="val-sch/.test(m[0])).map((m) => m[1]).sort().join(" ");
  const javaFormat = !/<rep:message [^>]*id="val-(xsd|xml)/.test(report);
  let ours;
  try { ours = await check(new Uint8Array(fs.readFileSync(file)), "de", process.env.TODAY); } catch (e) { ours = { findings: [], error: String(e) }; }
  if (ours.error === "no-scenario") ours.findings = [];   // shown as information only
  const ids = ours.findings.map((f) => f.id).sort().join(" ");
  const equal = ours.accepted === javaAccepted && ids === javaIds && (ours.scenario === null || ours.formatValid === javaFormat);
  if (equal) same++;
  else { different++; console.log(`${file}\n  java: ${javaAccepted} format ${javaFormat} ${javaIds}\n  page: ${ours.accepted} format ${ours.formatValid} ${ids} ${ours.error ?? ""}`); }
}
console.log(`same ${same}, different ${different}`);
process.exitCode = different ? 1 : 0;
