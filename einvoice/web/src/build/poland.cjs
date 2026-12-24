// Adds Poland to scenarios.json and packs the unchanged FA(3) schema files into schema-pl.json.
// Usage: node poland.cjs <Schemas folder of our Polish package> <official folder>
const fs = require("fs"), path = require("path");
const [, , source, out] = process.argv;
const read = (name) => fs.readFileSync(path.join(source, name), "utf8");
const main = "schemat_FA(3)_v1-0E.xsd";

// The main schema names one import by its web address, so that file is stored under the address.
const web = read(main).match(/schemaLocation="(http:[^"]+)"/)[1];
const files = { [`pl/${main}`]: read(main), [web]: read(`bazowe/${path.basename(web)}`) };
for (const name of fs.readdirSync(path.join(source, "bazowe"))) files[new URL(name, web).href] = read(`bazowe/${name}`);
fs.writeFileSync(path.join(out, "schema-pl.json"), JSON.stringify(files, null, 1));

const index = JSON.parse(fs.readFileSync(path.join(out, "scenarios.json"), "utf8"));
const namespace = read(main).match(/targetNamespace="([^"]+)"/)[1];
index.scenarios.push({
  country: "pl", partial: true, name: "KSeF FA(3)", match: `exists(/f:Faktura)`, namespaces: { f: namespace },
  schemaName: "FA(3) schema of the Polish Ministry of Finance, version 1-0E", schemaFiles: "schema-pl.json", schema: `pl/${main}`, rules: [], severities: {},
});
fs.writeFileSync(path.join(out, "scenarios.json"), JSON.stringify(index, null, 1));
