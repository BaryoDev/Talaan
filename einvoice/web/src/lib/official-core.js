// The official column. Runs the unmodified official files with two engines that share no code
// with our library: libxml2 for the XML Schemas and SaxonJS for the rule files.
// Follows the official German scenario file step by step: match a scenario, check the format,
// run each rule file, apply the scenario's own severity changes, then decide.
self.createOfficialChecker = function ({ saxon, schemaCheck, scenarios, loadRules, loadSchemas, loadText }) {
  const rules = new Map();
  const loadedSchemas = new Set();

  // Loads one compiled rule file, with the code lists it reads through document().
  async function loadStep(step) {
    const base = `https://official.invalid/${step.file}`, documents = {};
    const [stylesheet] = await Promise.all([loadRules(step.file), ...(step.codes ?? []).map(async (name) => {
      const xml = (await loadText(step.file.replace(/[^/]*$/, name))).replace(/^\uFEFF/, "").replace(/^\s*<\?xml[^>]*\?>/, "");
      documents[new URL(name, base).href] = saxon.XPath.evaluate("parse-xml($xml)", null, { params: { xml } });
    })]);
    rules.set(step.file, { stylesheet, base, documents });
  }

  // Severity as the official report stylesheet reads it.
  function level(flag, role) {
    const has = (...values) => values.includes(flag) || values.includes(role);
    if (has("fatal", "error")) return "error";
    if (has("warning", "warn")) return "warning";
    if (flag === "information" || flag === "info") return "information";
    if (role === "information" || role === "info") return "information";
    return "error";
  }

  function decode(text) {
    return text.replace(/&(#x[0-9a-f]+|#\d+|lt|gt|amp|quot|apos);/gi, (_, name) => {
      if (name[0] !== "#") return { lt: "<", gt: ">", amp: "&", quot: '"', apos: "'" }[name];
      return String.fromCodePoint(name[1] === "x" || name[1] === "X" ? parseInt(name.slice(2), 16) : +name.slice(1));
    });
  }

  // Reads the findings out of the report our two known stylesheets write (SVRL, serialised by
  // SaxonJS). Workers have no DOMParser; this only ever sees SaxonJS output, never the invoice.
  function readFindings(svrl, source) {
    const findings = [];
    const pattern = /<svrl:(failed-assert|successful-report)\b([^>]*)>([\s\S]*?)<\/svrl:\1>/g;
    for (const [, , attributes, body] of svrl.matchAll(pattern)) {
      const attribute = (name) => {
        const found = attributes.match(new RegExp(`\\s${name}="([^"]*)"`));
        return found ? decode(found[1]) : null;
      };
      const text = body.match(/<svrl:text[^>]*>([\s\S]*?)<\/svrl:text>/);
      const official = level(attribute("flag"), attribute("role"));
      findings.push({
        id: attribute("id") ?? "UNSPECIFIC", severity: official, officialSeverity: official,
        message: text ? decode(text[1].replace(/<[^>]*>/g, "")).replace(/\s+/g, " ").trim() : "",
        location: attribute("location"), source,
      });
    }
    return findings;
  }

  // SaxonJS stores integers as JavaScript numbers. The IBAN checksum in BR-DE-19 and BR-DE-20
  // needs about 24 digits, so SaxonJS can report a correct IBAN as wrong. The Java validator
  // does not. We repeat only that calculation exactly, and list each corrected warning.
  const ibanPaths = {
    "BR-DE-19": "(*:PayeePartyCreditorFinancialAccount/*:IBANID, *:PayeeFinancialAccount/*:ID)",
    "BR-DE-20": "(*:PayerPartyDebtorFinancialAccount/*:IBANID, *:PaymentMandate/*:PayerFinancialAccount/*:ID)",
  };
  function ibanIsCorrect(text) {
    const iban = text.replace(/\s/g, "");
    if (!/^[A-Z]{2}[0-9]{2}[a-zA-Z0-9]{0,30}$/.test(iban)) return false;
    const digits = [...iban.slice(4) + iban.slice(0, 4)].map((c) => parseInt(c, 36)).join("");
    return BigInt(digits) % 97n === 1n;
  }
  function isRoundingMistake(finding, document) {
    if (!(finding.id in ibanPaths) || !finding.location) return false;
    const found = [].concat(saxon.XPath.evaluate(`${finding.location}/${ibanPaths[finding.id]}/string(.)`,
      document, { resultForm: "array" }));
    return found.length > 0 && found.every(ibanIsCorrect);
  }

  // today: "2027-01-04". Some rule files are only in force between two dates.
  function findScenario(document, country, today) {
    return scenarios.find((scenario) => scenario.country === country &&
      !(scenario.from && today < scenario.from) && !(scenario.until && today >= scenario.until) &&
      saxon.XPath.evaluate(scenario.match, document, { namespaceContext: scenario.namespaces }) === true) ?? null;
  }

  function findGeneral(document, country) {
    if (country !== "de") return null;
    const root = saxon.XPath.evaluate("local-name(/*)", document);
    return scenarios.find((scenario) => scenario.match.includes("= 'urn:cen.eu:en16931:2017'") && scenario.match.includes(`:${root}[`)) ?? null;
  }

  // bytes: Uint8Array of the XML file. today: which rules are in force, "2026-12-24".
  async function check(bytes, country = "de", today = new Date().toISOString().slice(0, 10)) {
    const started = performance.now();
    const result = { scenario: null, accepted: false, formatValid: false, formatErrors: [], findings: [], corrected: [], checked: [], error: null };
    const format = schemaCheck.checkFormat(bytes, null);
    if (!format.wellFormed) {
      result.formatErrors = format.errors;
      result.error = "This is not well-formed XML.";
      return result;
    }
    const xml = decodeXml(bytes);
    if (/<!DOCTYPE/i.test(xml)) {
      result.error = "The file contains a DOCTYPE, which the checkers refuse.";
      return result;
    }
    const document = saxon.XPath.evaluate("parse-xml($xml)", null, { params: { xml } });
    let scenario = findScenario(document, country, today);
    if (scenario) { result.scenario = scenario.name; result.partial = !!scenario.partial; result.family = scenario.family; result.note = scenario.note; }
    else {
      // The official tool gives no verdict here. Neither do we, but the general European rules
      // still tell something useful, so their findings are shown as information.
      result.error = "no-scenario";
      scenario = findGeneral(document, country);
      if (!scenario) return result;
    }
    await Promise.all([
      loadedSchemas.has(scenario.schemaFiles) ? null : loadSchemas(scenario.schemaFiles).then((files) => {
        schemaCheck.addSchemaFiles(files); loadedSchemas.add(scenario.schemaFiles); }),
      ...scenario.rules.filter((step) => !rules.has(step.file)).map(loadStep),
    ]);
    const schema = schemaCheck.checkFormat(bytes, scenario.schema);
    result.formatValid = schema.valid;
    result.formatErrors = schema.errors;
    result.checked.push({ name: scenario.schemaName, kind: "format" });
    if (schema.valid || scenario.rulesAfterFormatError) {
      for (const step of scenario.rules) {
        let output;
        try { output = saxon.transform({ stylesheetInternal: rules.get(step.file).stylesheet, stylesheetBaseURI: rules.get(step.file).base,
          documentPool: rules.get(step.file).documents, sourceText: xml, destination: "serialized" }, "sync"); }
        catch (error) {
          // A rule file that breaks off means rejection, as in the official Java tool. The next one still runs.
          result.stopped = `${step.name}: the official rules broke off on this file. ${String(error.message ?? error).replace(/\s+/g, " ")}`;
          continue;
        }
        for (const finding of readFindings(output.principalResult, step.name)) {
          (isRoundingMistake(finding, document) ? result.corrected : result.findings).push(finding);
        }
        result.checked.push({ name: step.name, version: step.version, kind: "rules" });
      }
      for (const finding of result.findings) finding.severity = scenario.severities[finding.id] ?? finding.severity;
    }
    result.accepted = result.scenario !== null && schema.valid && !result.stopped && !result.findings.some((f) => f.severity === "error");
    result.milliseconds = Math.round(performance.now() - started);
    return result;
  }

  function decodeXml(bytes) {
    const head = new TextDecoder("latin1").decode(bytes.subarray(0, 200));
    const utf16 = bytes[0] === 0xff && bytes[1] === 0xfe ? "utf-16le" : bytes[0] === 0xfe && bytes[1] === 0xff ? "utf-16be" : null;
    const declared = head.match(/^[^<]*<\?xml[^>]*encoding=["']([\w.-]+)["']/i)?.[1];
    // parse-xml() receives text, so the encoding declaration must not contradict it.
    return new TextDecoder(utf16 ?? declared ?? "utf-8").decode(bytes).replace(/^\uFEFF/, "").replace(/^\s*<\?xml[^>]*\?>/, "");
  }

  return { check };
};
