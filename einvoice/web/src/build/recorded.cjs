// Collects what the official Java validator said about each sample.
// It has no rules for the ZUGFeRD samples, so there is nothing to record for those.
// Usage: node recorded.cjs <folder of reports> <samples.json> <recorded.json> <validator version>
const fs = require("fs"), path = require("path");
const [, , reports, samplesFile, out, version] = process.argv;
const verdicts = {};
for (const sample of JSON.parse(fs.readFileSync(samplesFile, "utf8")).filter((s) => s.country === "de" && s.family !== "zugferd")) {
  const file = path.join(reports, `${path.parse(sample.file).name}-report.xml`);
  if (!fs.existsSync(file)) throw new Error(`The Java validator wrote no report for ${sample.file}. See obj/java.log.`);
  const report = fs.readFileSync(file, "utf8");
  const messages = [...report.matchAll(/<rep:message ([^>]*)>/g)].map((m) => m[1]);
  verdicts[sample.id] = {
    accepted: /<rep:accept[\s>]/.test(report),
    formatValid: !messages.some((m) => /id="val-(xsd|xml)/.test(m)),
    ids: messages.filter((m) => /id="val-sch/.test(m)).map((m) => m.match(/code="([^"]+)"/)[1]).sort(),
  };
}
fs.writeFileSync(out, JSON.stringify({ validator: `KoSIT Validator ${version}`, date: new Date().toISOString().slice(0, 10), verdicts }, null, 1) + "\n");
