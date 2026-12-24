// Writes the notices of everything the page ships. Usage: node licences.cjs <node_modules> <configuration> <out>
const fs = require("fs"), path = require("path");
const [, , modules, config, out] = process.argv;
const read = (...parts) => fs.readFileSync(path.join(...parts), "utf8").trim();
const parts = [
  ["{{NAME}} (Apache-2.0), an independent continuation of ZUGFeRD-csharp", "Source and notices: see the project's repository."],
  ["SaxonJS 2.7, lib/SaxonJS2N.js, unmodified. Copyright Saxonica Ltd", read(modules, "saxon-js/LICENSE.txt")],
  ["libxml2-wasm 0.7.2, bundled into lib/schema-check.js", read(modules, "libxml2-wasm/LICENSE")],
  ["libxml2, inside libxml2-wasm", read(modules, "libxml2-wasm/LICENSE.libxml2")],
  ["Validator configuration for XRechnung, official/*.json. The rule files are compiled to SaxonJS's own format; the rules are unchanged.",
    `${read(config, "NOTICE")}\n\n${read(config, "LICENSE")}`],
  ["EN 16931 validation artefacts (CEN), official/EN16931-*.json", "Licensed under the European Union Public Licence 1.2, https://eupl.eu/1.2/en/\nSource: https://github.com/ConnectingEurope/eInvoicing-EN16931"],
  ["UBL 2.1 schemas, official/schema-ubl.json", "Copyright OASIS Open. Their notices are kept inside each schema."],
  ["ZUGFeRD / Factur-X schemas, rules and code lists (FeRD and FNFE-MPE), official/zugferd-*/ and inside dotnet/EveryInvoice.Rules.FacturX.wasm. The rule files are compiled to SaxonJS's own format. In the EXTENDED files official/zugferd-*/extended.json we changed a few divisions from xs:decimal(100) to 100, which means the same, because the compiler gets the first form wrong. All other rules are unchanged.",
    `${read(__dirname, "../../../src/EveryInvoice.Rules.FacturX/NOTICE.txt")}\n\nApache License 2.0: the full text is given above, under the validator configuration for XRechnung.`],
  ["FA(3) schemas of the Polish Ministry of Finance, official/schema-pl.json", read(__dirname, "../../../src/EveryInvoice.Rules.Poland/Schemas/LICENSE.txt")],
  [".NET runtime, dotnet/", "MIT licence. Copyright (c) .NET Foundation and Contributors. https://github.com/dotnet/runtime/blob/main/LICENSE.TXT"],
];
fs.writeFileSync(out, parts.map(([title, text]) => `${title}\n${"-".repeat(title.length)}\n${text}\n`).join("\n\n"));
