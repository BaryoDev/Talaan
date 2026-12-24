// Adds ZUGFeRD / Factur-X to scenarios.json: packs the unchanged schemas and copies the code lists
// that the rule files read. The profile EN 16931 is left out, because its id is that of a plain
// EN 16931 invoice, which the German files already check.
// Usage: node zugferd.cjs <rules folder> <official folder> <folder of compiled rules, or --list>
// --list prints the rule files to compile, one per line: <source> <name of the compiled file>
const fs = require("fs"), path = require("path");
const { execFileSync } = require("child_process");
const [, , source, out, compiled] = process.argv;

const versions = [
  { folder: "2.5.2_1.09.2", version: "2.5.2", until: "2027-01-04" },
  { folder: "2.6_1.10.0", version: "2.6", from: "2027-01-04" },
];
const cen = "urn:cen.eu:en16931:2017", own = "urn:factur-x.eu:1p0:";
const noLines = "This profile has no invoice lines, only totals. Germany does not count it as an e-invoice.";
const profiles = [
  { name: "MINIMUM", id: `${own}minimum`, note: noLines },
  { name: "BASIC WL", id: `${own}basicwl`, note: noLines },
  { name: "BASIC", id: `${cen}#compliant#${own}basic` },
  { name: "EXTENDED", id: `${cen}#conformant#${own}extended` },
];
const fileOf = (profile) => `FACTUR-X_${profile.name.replace(" ", "-")}`;
const shortOf = (profile) => profile.name.replace(" ", "").toLowerCase();

if (compiled === "--list") {
  for (const { folder, version } of versions)
    for (const profile of profiles) console.log(`${path.join(source, folder, "xslt", fileOf(profile))}.xslt zugferd-${version}-${shortOf(profile)}`);
  process.exit();
}

const index = JSON.parse(fs.readFileSync(path.join(out, "scenarios.json"), "utf8"));
for (const { folder, version, from, until } of versions) {
  for (const profile of profiles) {
    const file = fileOf(profile), short = shortOf(profile), place = `zugferd-${version}`, key = `${place}/${short}`;
    fs.mkdirSync(path.join(out, place), { recursive: true });
    const schemas = {}, schemaFolder = path.join(source, folder, "xsd", short);
    for (const name of fs.readdirSync(schemaFolder)) schemas[`${key}/${name}`] = fs.readFileSync(path.join(schemaFolder, name), "utf8");
    fs.writeFileSync(path.join(out, place, `${short}-schema.json`), JSON.stringify(schemas, null, 1));
    execFileSync(process.execPath, [path.join(__dirname, "pack-rules.cjs"), path.join(compiled, `${place}-${short}.sef.json`), path.join(out, place, `${short}.json`)], { stdio: "inherit" });
    const codes = `${file}_codedb.xml`;
    fs.copyFileSync(path.join(source, folder, "xslt", codes), path.join(out, place, codes));
    index.scenarios.push({
      country: "de", family: "zugferd", from, until, note: profile.note, name: `ZUGFeRD / Factur-X ${profile.name}`,
      match: `/rsm:CrossIndustryInvoice/rsm:ExchangedDocumentContext/ram:GuidelineSpecifiedDocumentContextParameter/ram:ID/normalize-space(.) = '${profile.id}'`,
      namespaces: { rsm: "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100", ram: "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100" },
      schemaName: `ZUGFeRD / Factur-X ${profile.name} schema, version ${version}`, schemaFiles: `${key}-schema.json`, schema: `${key}/${file}.xsd`,
      // No official program says whether to go on after a format error. Going on shows every problem at once.
      rulesAfterFormatError: true,
      rules: [{ name: `ZUGFeRD / Factur-X ${profile.name} rules`, version, file: `${key}.json`, codes: [codes] }], severities: {},
    });
  }
}
fs.writeFileSync(path.join(out, "scenarios.json"), JSON.stringify(index, null, 1));
