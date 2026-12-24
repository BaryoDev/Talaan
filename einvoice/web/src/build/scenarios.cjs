// Turns the official scenarios.xml into scenarios.json. Nothing is interpreted here: match
// expressions, file names and severity changes are copied as they are.
// Usage: node scenarios.cjs <configuration folder> <node_modules> <out file>
const fs = require("fs"), path = require("path");
const [, , folder, modules, out] = process.argv;
const saxon = require(path.join(path.resolve(modules), "saxon-js"));
const s = "http://www.xoev.de/de/validator/framework/1/scenarios";
const text = fs.readFileSync(path.join(folder, "scenarios.xml"), "utf8");
const doc = saxon.XPath.evaluate("parse-xml($x)", null, { params: { x: text } });
const all = (expression, node) => [].concat(saxon.XPath.evaluate(expression, node, { namespaceContext: { s }, resultForm: "array" }));
const one = (expression, node) => all(`${expression}/normalize-space(.)`, node)[0];

const cen = text.match(/urn:cen\.eu:en16931:2017\s+in version ([\d.]+)/)[1];
const xrechnung = text.match(/Schematron Rules version ([\d.]+) for XRechnung/)[1];

const scenarios = all("/s:scenarios/s:scenario", doc).map((node) => {
  const schema = one("s:validateWithXmlSchema/s:resource[1]/s:location", node);
  return {
    name: one("s:name", node),
    match: one("s:match", node),
    namespaces: Object.fromEntries(all("s:namespace", node).map((n) => [one("@prefix", n), one(".", n)])),
    schemaName: one("s:validateWithXmlSchema/s:resource[1]/s:name", node),
    schemaFiles: schema.includes("/cii/") ? "schema-cii.json" : "schema-ubl.json",
    schema: schema.replace(/^resources\//, ""),
    rules: all("s:validateWithSchematron/s:resource", node).map((r) => {
      const file = path.basename(one("s:location", r), ".xsl");
      return { name: one("s:name", r), file: `${file}.sef.json`, version: file.startsWith("XRechnung") ? xrechnung : cen };
    }),
    severities: Object.fromEntries(all("s:createReport/s:customLevel", node).map((c) => [one(".", c), one("@level", c)])),
  };
});
// File sizes next to the output, so the page can show real loading progress.
const beside = path.dirname(out);
const sizes = Object.fromEntries(fs.readdirSync(beside).filter((name) => /sef|schema/.test(name))
  .map((name) => [name, fs.statSync(path.join(beside, name)).size]));
fs.writeFileSync(out, JSON.stringify({
  configuration: one("/s:scenarios/s:name", doc), date: one("/s:scenarios/s:date", doc), cen, xrechnung, sizes, scenarios }, null, 1));
console.log(`${scenarios.length} scenarios, CEN ${cen}, XRechnung ${xrechnung}`);
