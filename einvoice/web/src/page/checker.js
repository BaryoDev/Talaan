// The checker at the top of the page.
{
  const $ = (id) => document.getElementById(id);
  const { alignFindings, summarise, shortPath, findLine, plural, severity } = self.compare;
  const editorLimit = 1_000_000;  // characters; larger files are checked but not shown
  const names = { error: "Error", warning: "Warning", information: "Note" };

  const state = {
    sample: null, title: "", about: "", original: "", bytes: null, fromPdf: false, pdfNote: "",
    country: "de", ours: null, official: null, oursProblem: null, officialProblem: null, language: "en", turn: 0,
  };
  let samples = [], countries = [], recorded = null, facts = null;

  const progress = { ours: null, official: null };
  const ours = new Engine("library-worker.js", (step) => { progress.ours = step; drawVerdict("ours"); });
  const official = new Engine("official-worker.js", (step) => { progress.official = step; drawVerdict("official"); });

  // ---- drawing

  const shapes = {
    accepted: '<circle cx="14" cy="14" r="13" fill="var(--teal)"/><path d="M8 14.5l4 4 8-9" fill="none" stroke="var(--on-teal)" stroke-width="2.6"/>',
    rejected: '<circle cx="14" cy="14" r="12" fill="none" stroke="currentColor" stroke-width="2"/><path d="M9.5 9.5l9 9m0-9l-9 9" stroke="currentColor" stroke-width="2.6"/>',
    none: '<circle cx="14" cy="14" r="12" fill="none" stroke="currentColor" stroke-width="2" stroke-dasharray="4 4"/>',
  };
  function answer(kind, text) {
    const icon = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    icon.setAttribute("viewBox", "0 0 28 28"); icon.setAttribute("aria-hidden", "true");
    icon.innerHTML = shapes[kind];
    return el("div", { className: "answer" }, icon, el("span", {}, text));
  }

  function count(findings) {
    const by = { error: 0, warning: 0, information: 0 };
    for (const finding of findings) by[severity(finding)]++;
    const parts = [by.error && plural(by.error, "error"), by.warning && plural(by.warning, "warning"),
      by.information && plural(by.information, "note")].filter(Boolean);
    return parts.join(", ") || "no findings";
  }

  // The format check is always first in the list.
  const rulesRan = (result) => (result?.checked?.length ?? 0) > 1;

  function drawVerdict(side) {
    const result = state[side], problem = state[`${side}Problem`], step = progress[side];
    const body = $(side).querySelector(".body");
    if (problem) {
      fill(body, answer("none", "No answer"), el("p", {}, problem));
    } else if (!result) {
      const done = step && step.done < step.total;
      const megabytes = (bytes) => (bytes / 1048576).toFixed(1);
      const text = !done ? (progress[side] ? "Checking." : "Starting.") : `Loading ${side === "ours" ? "the library" : "the official rules"}: ${megabytes(step.done)} of ${megabytes(step.total)} MB`;
      fill(body, el("p", { className: "quiet" }, text),
        done && el("progress", { max: step.total, value: step.done, "aria-label": "Loading" }));
    } else if (result.notBuilt) {
      fill(body, answer("none", "Not built yet"), el("p", {}, "The checking part of the library is still being written."));
    } else if (result.noRules) {
      fill(body, answer("none", "No verdict"), el("p", {}, "The chosen rules do not cover this type of invoice."),
        result.checked.length && el("p", {}, `The general European rules found: ${count(result.findings)}. That is for information only.`));
    } else if (result.unreadable) {
      fill(body, answer("rejected", "Rejected"), el("p", {}, result.stopped));
    } else {
      const rules = result.findings;
      fill(body,
        answer(result.accepted ? "accepted" : "rejected", !result.accepted ? "Rejected" : result.partial ? "Schema accepts it" : "Accepted"),
        el("dl", { className: "facts" },
          el("dt", {}, "Format"), el("dd", {}, result.formatValid ? "fine" : plural(result.formatErrors.length, "error")),
          el("dt", {}, "Rules"), el("dd", {}, result.partial ? "cannot run here" : result.stopped ? "broke off" : result.formatValid || rulesRan(result) ? count(rules) : "not run, format first"),
          el("dt", {}, "Time"), el("dd", {}, result.milliseconds < 10 ? "under 0.01 s" : `${(result.milliseconds / 1000).toFixed(2)} s`)),
        result.stopped && el("p", { className: "quiet" }, result.stopped));
    }
  }

  function goToLine(line) {
    const box = $("xml"), lines = box.value.split("\n");
    const start = lines.slice(0, line - 1).join("\n").length + (line > 1 ? 1 : 0);
    box.focus({ preventScroll: true });
    box.setSelectionRange(start, start + (lines[line - 1]?.length ?? 0));
    box.scrollTop = Math.max(0, (line - 6) * 20);
    box.scrollLeft = 0;
    box.scrollIntoView({ block: "nearest" });
  }
  const lineButton = (line) => line && !$("xml").disabled
    ? el("button", { type: "button", className: "plain", onclick: () => goToLine(line) }, `Show line ${line}`) : null;

  function drawFinding(row, text) {
    const found = row.official ?? row.ours;
    const both = row.ours && row.official;
    const flat = (message) => message.replace(/\s+/g, " ").trim();
    const mine = row.ours && flat(row.ours.message), theirs = row.official && flat(row.official.message);
    const place = shortPath(found.location);
    const line = place === "Whole invoice" ? null : findLine(text, found.location) ?? row.ours?.line ?? null;
    const hint = state.language === "de" ? row.ours?.hintGerman ?? row.ours?.hint : row.ours?.hint;
    const compared = state.ours && !state.ours.notBuilt && state.official;
    return el("div", { className: "finding" },
      el("div", { className: "compare" },
        el("h4", {}, row.id, compared && el("span", { className: `mark ${row.same || row.onlyOurs ? "same" : "different"}` }, row.same ? "= Same" : row.onlyOurs ? "Only ours" : "\u2260 Different")),
        el("div", {}, el("span", {}, "{{NAME}}: "), row.ours ? names[severity(row.ours)] : state.ours?.notBuilt ? "not built yet" : state.ours ? "not found" : "waiting"),
        el("div", {}, el("span", {}, "Official: "), row.official ? names[severity(row.official)] : row.onlyOurs ? "cannot run here" : state.official ? "not found" : "waiting")),
      hint && el("p", { className: "hint", lang: state.language }, el("span", {}, state.language === "de" ? "Unser Tipp: " : "Our tip: "), hint),
      both && mine !== theirs
        ? [el("p", {}, el("span", {}, "{{NAME}} text: "), mine), el("p", {}, el("span", {}, "Official text: "), theirs)]
        : el("p", {}, el("span", {}, "Rule text: "), mine ?? theirs),
      (place || line) && el("div", { className: "where" }, el("span", { className: "path", title: found.location ?? "" }, place), lineButton(line)));
  }

  function drawFindings() {
    const box = $("findings");
    const mine = state.ours && !state.ours.notBuilt ? state.ours : null;
    const theirs = state.official;
    if (!mine && !theirs) { box.replaceChildren(); return; }
    const parts = [];
    const format = (result, name) => !result || result.formatValid || !result.formatErrors.length ? null : el("div", {},
      el("p", {}, el("strong", {}, `${name}: `), plural(result.formatErrors.length, "error")),
      result.formatErrors.slice(0, 20).map((error) => el("div", {}, el("p", {}, error.message), el("div", { className: "where" }, lineButton(error.line)))));
    const formatParts = [format(mine, "{{NAME}}"), format(theirs, "Official")].filter(Boolean);
    if (formatParts.length) {
      parts.push(el("div", { className: "group" }, el("h3", {}, "Format errors"),
        el("p", { className: "quiet" }, `The XML does not have the shape the format asks for.${rulesRan(theirs ?? mine) ? "" : " The rules are only checked once this is fixed."}`),
        el("div", { className: "finding" }, formatParts)));
    }
    const rows = alignFindings(mine?.findings ?? [], theirs?.findings ?? [], theirs?.partial);
    if (rows.length) {
      const text = $("xml").disabled ? "" : $("xml").value;
      const germanHints = rows.some((row) => row.ours?.hintGerman);
      const choose = (code, label) => el("button", { type: "button", "aria-pressed": String(state.language === code),
        onclick: () => { state.language = code; drawFindings(); $("findings").querySelector(`[lang-code=${code}]`)?.focus(); }, "lang-code": code }, label);
      parts.push(el("div", { className: "group" },
        el("div", { className: "group-head" }, el("h3", {}, "Rule findings"),
          germanHints && el("div", { className: "language", role: "group", "aria-label": "Language of our explanations" }, choose("en", "English"), choose("de", "Deutsch"))),
        rows.slice(0, 100).map((row) => drawFinding(row, text)),
        rows.length > 100 && el("p", {}, `${rows.length - 100} more findings are not shown.`)));
    }
    fill(box, ...parts);
  }

  function drawChecked() {
    const list = (result) => el("ul", {}, (result?.checked ?? []).map((entry) => el("li", {}, entry.version ? `${entry.name}, version ${entry.version}` : entry.name)));
    const box = $("checked-body"), country = countries.find((known) => known.id === state.country);
    const family = state.official?.family;
    fill(box,
      el("h3", {}, "{{NAME}}"),
      state.ours?.checked?.length ? list(state.ours) : el("p", {}, state.ours?.notBuilt ? "Nothing yet." : "Nothing was checked for this file."),
      el("h3", {}, "Official rules"),
      state.official?.checked?.length ? list(state.official) : el("p", {}, "Nothing was checked for this file."),
      ...(country?.families?.[family] ?? country?.covers ?? []).map((text) => el("p", {}, text)),
      state.country === "de" && !family && facts?.officialColumn && el("p", {}, `We compared this column with the Java tool on ${facts.officialColumn.files} test files. Verdict and rule ids were the same on ${facts.officialColumn.same} (${showDate(facts.officialColumn.date)}).`),
      state.official?.corrected?.length && el("p", {}, `SaxonJS cannot calculate with the long number inside an IBAN check. We repeated that calculation exactly and removed ${plural(state.official.corrected.length, "false warning")} (${state.official.corrected.map((f) => f.id).join(", ")}).`),
      state.fromPdf && el("p", {}, "The XML inside the PDF was checked. The PDF file itself was not."),
      state.pdfNote && el("p", {}, state.pdfNote));
  }

  function drawRecorded() {
    const box = $("recorded"), known = recorded?.verdicts[state.sample];
    box.hidden = !known || isEdited();
    if (box.hidden) return;
    const findings = known.ids.length ? ` Rule ids: ${known.ids.join(", ")}.` : known.formatValid ? " No findings." : " Reason: the format.";
    box.textContent = `The official Java tool on this sample (${recorded.validator}, run on ${showDate(recorded.date)}): ${known.accepted ? "accepted" : "rejected"}.${findings}`;
  }

  const isEdited = () => !$("xml").disabled && $("xml").value !== state.original;

  function draw() {
    drawVerdict("ours"); drawVerdict("official"); drawFindings(); drawChecked(); drawRecorded();
    const text = state.oursProblem || state.officialProblem ? "One of the two could not finish." : summarise(state.ours, state.official);
    if ($("summary").textContent !== text) $("summary").textContent = text;
    $("about").textContent = isEdited() ? `${state.title}, changed by you.` : `${state.title}. ${state.about}`;
    $("note").hidden = !state.official?.note;
    $("note").textContent = state.official?.note ?? "";
    $("reset").hidden = !isEdited();
    for (const button of $("samples").children) button.setAttribute("aria-pressed", String(button.dataset.id === state.sample));
  }

  // ---- checking

  // Brings both answers into one shape.
  function readOfficial(result) {
    if (!result) return null;
    if (result.error === "no-scenario") return { ...result, noRules: true };
    return result.error ? { ...result, unreadable: true, stopped: result.formatErrors[0] ? `${result.error} ${result.formatErrors[0].message}` : result.error } : result;
  }
  function readOurs(result) {
    if (!result || result.notBuilt) return result;
    if (result.error && !result.findings) throw new Error(result.error);
    const formatErrors = result.findings.filter((f) => f.format);
    const shaped = { ...result, formatErrors, findings: result.findings.filter((f) => !f.format) };
    if (result.error) {
      // No scenario matched: the library names the profile and gives findings for information.
      if (!result.scenario && /^No scenario/.test(result.error)) shaped.noRules = true;
      else {
        shaped.stopped = result.error;
        shaped.unreadable = !result.scenario && formatErrors.length > 0;
      }
    }
    return shaped;
  }

  const localDate = (date) => [date.getFullYear(), date.getMonth() + 1, date.getDate()].map((part) => String(part).padStart(2, "0")).join("-");

  async function checkNow(bytes) {
    const turn = ++state.turn;
    state.bytes = bytes;
    const today = localDate(new Date());
    const run = async (side, engine, read) => {
      let result = null, problem = null;
      try { result = read(await engine.check(bytes, state.country, today)); } catch (error) { problem = error.message; }
      if (turn !== state.turn || (!result && !problem)) return;
      state[side] = result; state[`${side}Problem`] = problem;
      draw();
    };
    await Promise.all([run("ours", ours, readOurs), run("official", official, readOfficial)]);
  }

  // The editor only holds text. A file is checked byte by byte until someone changes the text.
  function show({ sample = null, title, about = "", bytes, fromPdf = false, pdfNote = "" }) {
    const declared = new TextDecoder("latin1").decode(bytes.subarray(0, 200)).match(/encoding=["']([\w.-]+)["']/)?.[1];
    let text;
    try { text = new TextDecoder(declared ?? "utf-8").decode(bytes); } catch { text = new TextDecoder().decode(bytes); }
    const box = $("xml");
    box.disabled = text.length > editorLimit;
    box.value = box.disabled ? "This file is too large to edit here. Both checkers still read all of it." : text;
    Object.assign(state, { sample, title, about, fromPdf, pdfNote, original: box.value, ours: null, official: null, oursProblem: null, officialProblem: null });
    box.scrollTop = 0;
    draw();
    return checkNow(bytes);
  }

  function drawSamples() {
    $("samples").replaceChildren(...samples.filter((sample) => sample.country === state.country).map((sample) => {
      const button = el("button", { type: "button", "aria-pressed": "false", title: sample.about,
        onclick: () => openSample(sample).catch((error) => say(error.message)) }, sample.title, " ", el("span", {}, sample.kind));
      button.dataset.id = sample.id;
      return button;
    }));
  }

  async function openSample(sample) {
    const answerText = await fetch(`samples/${sample.file}`);
    if (sample.file.endsWith(".json")) {
      const { pdf } = await answerText.json();
      await openPdf(Uint8Array.from(atob(pdf), (c) => c.charCodeAt(0)), { sample: sample.id, title: sample.title, about: sample.about });
    } else {
      await show({ sample: sample.id, title: `${sample.title} (${sample.kind})`, about: sample.about, bytes: new Uint8Array(await answerText.arrayBuffer()) });
    }
  }

  async function openPdf(bytes, details) {
    $("summary").textContent = "Reading the PDF.";
    const result = await ours.ask("extract", bytes);
    if (result.error) throw new Error(result.error);
    await show({ ...details, fromPdf: true, pdfNote: result.note, bytes: Uint8Array.from(atob(result.xml), (c) => c.charCodeAt(0)) });
  }

  async function openFile(file) {
    if (file.size > 30 * 1048576) { say(`${file.name} is larger than 30 MB. That is too much for this page.`); return; }
    const bytes = new Uint8Array(await file.arrayBuffer());
    const isPdf = new TextDecoder("latin1").decode(bytes.subarray(0, 1024)).includes("%PDF-");
    try {
      if (isPdf) await openPdf(bytes, { title: file.name, about: "Your file. We read the XML inside the PDF." });
      else await show({ title: file.name, about: "Your file.", bytes });
    } catch (error) { say(error.message); }
  }
  const say = (text) => { $("summary").textContent = text; };

  // ---- wiring

  let timer;
  $("xml").addEventListener("input", () => {
    clearTimeout(timer);
    $("reset").hidden = !isEdited();
    timer = setTimeout(() => checkNow(new TextEncoder().encode($("xml").value.replace(/^\s*(<\?xml[^>]*?)encoding=["'][\w.-]+["']/, '$1encoding="UTF-8"'))), 600);
  });
  // A sample belongs to one country. Your own file stays and is checked again with the new rules.
  $("country").addEventListener("change", () => {
    state.country = $("country").value;
    drawSamples();
    if (state.sample) openSample(samples.find((sample) => sample.country === state.country)).catch((error) => say(error.message));
    else { state.ours = state.official = null; draw(); checkNow(state.bytes); }
  });
  $("reset").addEventListener("click", () => { $("xml").value = state.original; checkNow(new TextEncoder().encode(state.original)); $("xml").focus(); });
  $("copy-xml").addEventListener("click", (event) => copyText($("xml").value, event.currentTarget));
  $("file").addEventListener("change", (event) => { const [file] = event.target.files; if (file) openFile(file); event.target.value = ""; });
  let depth = 0;
  addEventListener("dragenter", (event) => { if (event.dataTransfer?.types.includes("Files")) { depth++; document.body.classList.add("dropping"); } });
  addEventListener("dragleave", () => { if (depth && !--depth) document.body.classList.remove("dropping"); });
  addEventListener("dragover", (event) => { if (event.dataTransfer?.types.includes("Files")) event.preventDefault(); });
  addEventListener("drop", (event) => {
    depth = 0; document.body.classList.remove("dropping");
    const [file] = event.dataTransfer?.files ?? [];
    if (file) { event.preventDefault(); openFile(file); }
  });

  // Used by the small invoice form further down.
  self.checkText = (title, text) => {
    $("check").scrollIntoView();
    if (state.country !== "de") { state.country = $("country").value = "de"; drawSamples(); }
    return show({ title, about: "Built with the form below.", bytes: new TextEncoder().encode(text) });
  };
  self.library = ours;

  async function start(saved) {
    const optional = (path) => loadJson(path).catch(() => null);
    let missing;
    [samples, { countries, missing }, recorded, facts] = await Promise.all([
      loadJson("samples/samples.json"), loadJson("countries.json"), optional("samples/recorded.json"), optional("status.json")]);
    $("country").append(...countries.map(({ id, name }) => el("option", { value: id }, name)));
    if (missing) {
      $("missing").hidden = false;
      $("missing").querySelector("summary").textContent = missing.title;
      $("missing").querySelector(".body").append(...missing.text.map((text) => el("p", {}, text)));
    }
    if (countries.some((country) => country.id === saved?.country)) state.country = saved.country;
    $("country").value = state.country;
    drawSamples();
    const first = samples.find((sample) => sample.id === saved?.sample) ?? samples.find((sample) => sample.country === state.country);
    if (saved?.edited) {
      await show({ title: saved.title, about: "", bytes: new TextEncoder().encode(saved.edited) });
    } else await openSample(first);
  }

  // A new version of the page reloads it. Keep what was open, and any changed text.
  const hot = self.claude?.hot;
  hot?.snapshot?.(() => ({ checker: { country: state.country, sample: state.sample, title: state.title, edited: isEdited() || !state.sample ? $("xml").value : null }, ...self.pageDrafts?.() }));
  const boot = (data) => { self.savedDrafts?.(data); start(data?.checker).catch((error) => say(`The page could not load its samples. ${error.message}`)); };
  addEventListener("DOMContentLoaded", () => hot?.ready ? hot.ready(boot) : boot(hot?.data ?? {}));
}
