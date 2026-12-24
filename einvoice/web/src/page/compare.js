// Puts the two answers side by side. No page code in here, so it can be tested on its own.
{
  const order = { error: 0, warning: 1, information: 2 };
  const severity = (finding) => finding.severity === "fatal" ? "error" : finding.severity;

  // Lines up findings with the same rule id. The first BR-1 of ours meets the first BR-1 of theirs.
  function alignFindings(ours, official, partial = false) {
    const waiting = new Map();
    for (const finding of ours) waiting.set(finding.id, [...(waiting.get(finding.id) ?? []), finding]);
    const rows = official.map((finding) => ({ id: finding.id, official: finding, ours: waiting.get(finding.id)?.shift() ?? null }));
    for (const [id, rest] of waiting) rows.push(...rest.map((finding) => ({ id, ours: finding, official: null })));
    for (const row of rows) {
      row.severity = severity(row.official ?? row.ours);
      // Some official checks only run on a government server. Then there is nothing to compare.
      row.onlyOurs = !row.official && partial;
      row.same = !!row.ours && !!row.official && severity(row.ours) === severity(row.official);
    }
    return rows.sort((a, b) => order[a.severity] - order[b.severity]);
  }

  const plural = (count, word) => `${count} ${word}${count === 1 ? "" : "s"}`;

  // One sentence about both answers. Either may still be missing (null).
  function summarise(ours, official) {
    if (!ours && !official) return "Checking.";
    if (ours?.notBuilt) return official ? `The official rules ${official.accepted ? "accept" : "reject"} this invoice. Our checker is not in this build yet.` : "Checking.";
    if (!ours || !official) return `${ours ? "Our library" : "The official file set"} ${(ours ?? official).accepted ? "accepts" : "rejects"} it. Waiting for the other answer.`;
    if (ours.noRules && official.noRules) return "The chosen rules do not cover this type of invoice.";
    if (ours.unreadable && official.unreadable) return "Both reject this file. It is not readable XML.";
    if (ours.unreadable || official.unreadable) return "The two answers differ.";
    if (ours.stopped && official.stopped) return "Both reject this invoice. The rules cannot be run to the end on it.";
    if ((ours.stopped || official.stopped) && (ours.accepted || official.accepted)) return "The two answers differ.";
    if (official.partial && ours.formatValid && official.formatValid && !ours.accepted) return "The official schema accepts this invoice. Our library checks more, and rejects it.";
    if (ours.accepted !== official.accepted) return "The two answers differ.";
    const rows = alignFindings(ours.findings, official.findings, official.partial);
    const different = rows.filter((row) => !row.same && !row.onlyOurs).length + (ours.formatValid !== official.formatValid ? 1 : 0);
    const verdict = ours.accepted ? "Both accept this invoice" : "Both reject this invoice";
    if (different) return `${verdict}, but ${plural(different, "finding")} ${different === 1 ? "differs" : "differ"}.`;
    if (!official.formatValid) return rows.length ? `${verdict}, because of its format and ${plural(rows.length, "rule finding")}.` : `${verdict}, because of its format.`;
    return rows.length ? `${verdict}, with the same ${rows.length === 1 ? "finding" : plural(rows.length, "finding")}.` : `${verdict}.`;
  }

  // "/*:Invoice[namespace-uri()='x'][1]/*:TaxTotal[...][2]" -> [{ name: "Invoice", index: 1 }, ...]
  function readPath(location) {
    if (!location) return [];
    return [...location.replace(/\[namespace-uri\(\)\s*=\s*(['"]).*?\1\]/g, "")
      .replace(/Q\{[^}]*\}/g, "").matchAll(/\/(@?)(?:[\w-]+:|\*:)?([\w.-]+)(?:\[(\d+)\])?/g)]
      .map(([, attribute, name, index]) => ({ name: attribute + name, index: index ? +index : 1, attribute: !!attribute }));
  }

  // The last three steps are enough to recognise the place.
  function shortPath(location) {
    const steps = readPath(location);
    if (steps.length <= 1) return steps.length ? "Whole invoice" : "";
    return steps.slice(-3).map((s) => s.index > 1 ? `${s.name} (${s.index})` : s.name).join(" / ");
  }

  // Finds the line of a path in the XML text. Counts elements by local name, as the paths do.
  function findLine(xml, location) {
    const steps = readPath(location).filter((step) => !step.attribute);
    if (!steps.length) return null;
    const stack = [{ counts: {}, matched: true }];
    const tags = /<!--[\s\S]*?-->|<!\[CDATA\[[\s\S]*?\]\]>|<\?[\s\S]*?\?>|<(\/?)([\w.-]+:)?([\w.-]+)(?:"[^"]*"|'[^']*'|[^"'>])*?(\/?)>/g;
    for (const tag of xml.matchAll(tags)) {
      const [, closing, , name, empty] = tag;
      if (!name) continue;
      if (closing) { stack.pop(); if (!stack.length) return null; continue; }
      const parent = stack.at(-1), depth = stack.length - 1;
      const index = parent.counts[name] = (parent.counts[name] ?? 0) + 1;
      const step = steps[depth];
      const matched = parent.matched && !!step && step.name === name && step.index === index;
      if (matched && depth === steps.length - 1) return xml.slice(0, tag.index).split("\n").length;
      if (!empty) stack.push({ counts: {}, matched });
    }
    return null;
  }

  self.compare = { alignFindings, summarise, shortPath, findLine, plural, severity };
}
