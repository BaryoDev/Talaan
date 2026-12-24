// Opens the built page in Chromium behind a strict content security policy, runs every sample and
// compares both columns with the verdict the official Java validator gave when the page was built.
// Runs twice: as a normal page, and in a sandboxed frame with wrong content types for .wasm.
// Usage: node --test page.test.mjs     (WITHOUT_RULES=1 skips our column)
import assert from "node:assert/strict";
import { execSync } from "node:child_process";
import fs from "node:fs";
import { createRequire } from "node:module";
import { after, before, test } from "node:test";
import { fileURLToPath } from "node:url";
import { serve } from "./server.mjs";

const { chromium } = createRequire(`${execSync("npm root -g").toString().trim()}/`)("playwright");
const dist = fileURLToPath(new URL("../dist/", import.meta.url));
const read = (file) => JSON.parse(fs.readFileSync(dist + file, "utf8"));
const samples = read("samples/samples.json"), recorded = read("samples/recorded.json").verdicts;
const withRules = !process.env.WITHOUT_RULES;
let browser;
before(async () => { browser = await chromium.launch(); });
after(() => browser.close());

async function open(port, options, framed) {
  const server = await serve(dist, port, options);
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  const problems = [];
  page.on("pageerror", (error) => problems.push(error.message));
  await page.goto(`http://127.0.0.1:${port}${framed ? "/frame" : "/"}`);
  if (framed) await page.waitForFunction(() => frames.length === 1);
  const frame = framed ? page.frames()[1] : page.mainFrame();
  await frame.waitForSelector("#samples button");
  return { page, frame, problems, close: async () => { await page.close(); server.close(); } };
}

// Waits until both columns show an answer, then reads what a person would see.
async function answers(frame, about) {
  await frame.waitForFunction((text) => document.getElementById("about").textContent.includes(text)
    && document.querySelector("#ours .answer") && document.querySelector("#official .answer"), about, { timeout: 90000 });
  return frame.evaluate(() => ({
    ours: document.querySelector("#ours .answer").textContent,
    official: document.querySelector("#official .answer").textContent,
    ids: [...document.querySelectorAll(".finding h4")].map((h) => h.firstChild.textContent).sort(),
    different: document.querySelectorAll(".mark.different").length,
    summary: document.getElementById("summary").textContent,
    name: document.getElementById("ours-title").textContent,
    leftovers: document.getElementById("checked-body").textContent.match(/undefined|null|NaN|false(?! warning)/)?.[0],
  }));
}
const word = (accepted) => accepted ? "Accepted" : "Rejected";

for (const [name, port, options, framed] of [["normal page", 8131, {}, false], ["sandboxed frame, wrong content types", 8132, { wrongTypes: true }, true]]) {
  test(`every sample gives the recorded verdict: ${name}`, { timeout: 300000 }, async (t) => {
    const { frame, problems, close } = await open(port, options, framed);
    for (const sample of samples.filter((s) => s.country === "de" && s.family !== "zugferd")) {
      await t.test(sample.id, async () => {
        await frame.click(`#samples [data-id="${sample.id}"]`);
        const seen = await answers(frame, sample.about);
        assert.equal(seen.official, word(recorded[sample.id].accepted));
        assert.deepEqual(seen.ids, recorded[sample.id].ids);
        assert.equal(seen.leftovers, undefined);
        assert.match(seen.name, /\w/);
        if (withRules) {
          assert.equal(seen.ours, word(recorded[sample.id].accepted));
          assert.equal(seen.different, 0, seen.summary);
        }
      });
    }
    assert.deepEqual(problems, []);
    await close();
  });
}

test("changing the XML updates both answers, and undo brings them back", { timeout: 120000 }, async () => {
  const { frame, close } = await open(8133, {}, false);
  await answers(frame, samples[0].about);
  await frame.fill("#xml", (await frame.inputValue("#xml")).replace("760.41</ram:DuePayableAmount>", "700.00</ram:DuePayableAmount>"));
  await frame.waitForFunction(() => document.querySelector("#official .answer").textContent === "Rejected", null, { timeout: 30000 });
  assert.ok((await answers(frame, "changed by you")).ids.includes("BR-CO-16"));
  await frame.click("#reset");
  await frame.waitForFunction(() => document.querySelector("#official .answer").textContent === "Accepted", null, { timeout: 30000 });
  await close();
});

test("a dropped file is checked, and its text never becomes markup", { timeout: 120000 }, async () => {
  const { page, frame, close } = await open(8134, {}, false);
  await answers(frame, samples[0].about);
  const xml = fs.readFileSync(`${dist}samples/missing-reference.xml`, "utf8")
    .replace("<cbc:DocumentCurrencyCode>EUR<", "<cbc:DocumentCurrencyCode>&lt;img src=x onerror=document.title='broken'&gt;<");
  await frame.evaluate((text) => {
    const data = new DataTransfer();
    data.items.add(new File([text], "<b>mine</b>.xml", { type: "text/xml" }));
    dispatchEvent(new DragEvent("drop", { dataTransfer: data, bubbles: true, cancelable: true }));
  }, xml);
  const seen = await answers(frame, "<b>mine</b>.xml");
  assert.equal(seen.official, "Rejected");
  assert.equal(await page.title(), "E-invoice checker");
  assert.equal(await frame.locator("#check img, #check b").count(), 0);
  await close();
});

test("the form builds invoices that both checkers accept", { timeout: 120000 }, async () => {
  const { frame, close } = await open(8135, {}, false);
  await answers(frame, samples[0].about);
  for (const format of ["CII", "UBL"]) {
    await frame.selectOption("#form-format", format);
    await frame.waitForFunction((root) => document.getElementById("form-xml").textContent.includes(root), format === "CII" ? "CrossIndustryInvoice" : "Invoice-2", { timeout: 30000 });
    await frame.click("#switch form button[type=submit]");
    const seen = await answers(frame, "Invoice from the form");
    assert.equal(seen.official, "Accepted", `${format}: ${seen.ids}`);
    if (withRules) assert.equal(seen.ours, "Accepted");
  }
  await close();
});

for (const width of [360, 720, 1280]) {
  test(`nothing sticks out at ${width} px and controls are large enough`, { timeout: 120000 }, async () => {
    const { page, frame, close } = await open(8140 + width % 100, {}, false);
    await page.setViewportSize({ width, height: 800 });
    await frame.click('#samples [data-id="wrong-category"]');
    await answers(frame, "summary says exempt");
    assert.equal(await frame.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    const small = await frame.evaluate(() => [...document.querySelectorAll("button, select, input:not([type=file]), nav a, .button")]
      .filter((e) => e.offsetParent && e.getBoundingClientRect().height < 43.5).map((e) => e.textContent || e.id));
    assert.deepEqual(small, []);
    await close();
  });
}

test("answers are saved, read back and can be changed", { timeout: 60000 }, async () => {
  const server = await serve(dist, 8150);
  const page = await browser.newPage();
  // Stands in for the page host's database: one earlier answer is already there.
  await page.addInitScript(() => {
    const saved = window.savedAnswers = { "answers/home": { choice: "stay", note: "For now", at: "2026-12-24T00:00:00Z" } }, watchers = {};
    const tell = (path) => watchers[path]?.({ exists: path in saved, data: () => Object.freeze({ ...saved[path] }) });
    window.claude = { use: async (name) => name !== "db" ? null : { doc: (path) => ({
      set: async (value) => { saved[path] = JSON.parse(JSON.stringify(value)); tell(path); },
      onSnapshot: (watch) => { watchers[path] = watch; setTimeout(() => tell(path)); return () => {}; },
    }) } };
  });
  // The page itself may have no open question at the moment.
  await page.route("**/questions.json", (route) => route.fulfill({ json: { questions: [{ id: "home", title: "Where should the code live?", why: "A sample question.",
    choices: [{ id: "own-repository", label: "Its own repository", recommended: true }, { id: "stay", label: "Stay" }] }] } }));
  await page.goto("http://127.0.0.1:8150/");
  const home = page.locator("fieldset", { has: page.locator("#note-home") });
  await home.locator('[data-choice="stay"][aria-pressed="true"]').waitFor();
  assert.equal(await page.inputValue("#note-home"), "For now");
  await home.locator('[data-choice="own-repository"]').click();
  await page.fill("#note-home", "Changed my mind");
  await page.waitForFunction(() => window.savedAnswers["answers/home"].note === "Changed my mind", null, { timeout: 5000 });
  assert.equal(await page.evaluate(() => window.savedAnswers["answers/home"].choice), "own-repository");
  await home.getByText("Saved. You can change it any time.").waitFor();
  await page.close(); server.close();
});

test("without open questions the page shows the next steps and decisions", { timeout: 60000 }, async () => {
  const { frame, problems, close } = await open(8153, {}, false);
  const { questions, later, decided } = read("questions.json");
  await frame.locator("#questions-body li").first().waitFor();
  assert.equal(await frame.locator("#questions-body fieldset").count(), questions.length);
  assert.deepEqual(await frame.locator("#questions-body li").allTextContents(), [...later, ...decided]);
  assert.deepEqual(problems, []);
  await close();
});

test("files that are not proper XML get a clear answer from both", { timeout: 60000 }, async () => {
  const { page, frame, close } = await open(8151, {}, false);
  await answers(frame, samples[0].about);
  const entities = '<!DOCTYPE a [<!ENTITY b "bbbbbbbbbb"><!ENTITY c "&b;&b;&b;&b;&b;&b;&b;&b;">]><a>&c;</a>';
  for (const [name, text] of [["text.xml", "hello"], ["empty.xml", ""], ["entities.xml", entities], ["deep.xml", "<a>".repeat(20000) + "</a>".repeat(20000)]]) {
    await page.setInputFiles("#file", { name, mimeType: "text/xml", buffer: Buffer.from(text) });
    const seen = await answers(frame, name);
    assert.deepEqual([seen.ours, seen.official], ["Rejected", "Rejected"], name);
    assert.equal(seen.summary, "Both reject this file. It is not readable XML.");
  }
  await close();
});

// A small PDF with these files attached: { name: text }.
function pdfWith(files) {
  const parts = [], names = Object.keys(files);
  const add = (body) => parts.push(Buffer.isBuffer(body) ? body : Buffer.from(body, "latin1"));
  add(`<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [${names.map((name, i) => `(${name}) ${3 + 2 * i} 0 R`).join(" ")}] >> >> >>`);
  add("<< /Type /Pages /Kids [] /Count 0 >>");
  names.forEach((name, i) => {
    const data = Buffer.from(files[name], "utf8");
    add(`<< /Type /Filespec /F (${name}) /UF (${name}) /EF << /F ${4 + 2 * i} 0 R >> >>`);
    add(Buffer.concat([Buffer.from(`<< /Type /EmbeddedFile /Length ${data.length} >>\nstream\n`), data, Buffer.from("\nendstream")]));
  });
  let out = Buffer.from("%PDF-1.7\n"); const offsets = [];
  parts.forEach((body, i) => { offsets.push(out.length); out = Buffer.concat([out, Buffer.from(`${i + 1} 0 obj\n`), body, Buffer.from("\nendobj\n")]); });
  const table = offsets.map((offset) => `${String(offset).padStart(10, "0")} 00000 n \n`).join("");
  return Buffer.concat([out, Buffer.from(`xref\n0 ${parts.length + 1}\n0000000000 65535 f \n${table}trailer\n<< /Size ${parts.length + 1} /Root 1 0 R >>\nstartxref\n${out.length}\n%%EOF\n`)]);
}

test("a PDF with one invoice in two files says which one was used, two different invoices are refused", { timeout: 60000 }, async () => {
  const { page, frame, problems, close } = await open(8154, {}, false);
  await answers(frame, samples[0].about);
  const xml = await frame.inputValue("#xml"), number = xml.match(/<rsm:ExchangedDocument>\s*<ram:ID>([^<]+)</)[1];
  const upload = (name, files) => page.setInputFiles("#file", { name, mimeType: "application/pdf", buffer: pdfWith(files) });
  await upload("twice.pdf", { "xrechnung.xml": `${xml}\n<!-- second copy -->`, "factur-x.xml": xml });
  const seen = await answers(frame, "twice.pdf");
  assert.deepEqual([seen.ours, seen.official], ["Accepted", "Accepted"]);
  assert.match(await frame.textContent("#checked-body"), /Used: factur-x\.xml.*Not used: xrechnung\.xml/);
  await upload("different.pdf", { "xrechnung.xml": xml.replaceAll(number, "OTHER-1"), "factur-x.xml": xml });
  await frame.waitForFunction(() => /more than one invoice/.test(document.body.innerText));
  assert.deepEqual(problems, []);
  await close();
});

test("Poland: the official schema and our extra checks", { timeout: 60000 }, async () => {
  const { frame, close } = await open(8152, {}, false);
  await answers(frame, samples[0].about);
  await frame.selectOption("#country", "pl");
  const expected = { "pl-valid": ["Accepted", "Schema accepts it", []], "pl-tax-number": ["Rejected", "Schema accepts it", ["KSEF-NIP"]], "pl-format-error": ["Rejected", "Rejected", []] };
  for (const [id, [ours, official, ids]] of Object.entries(expected)) {
    await frame.click(`#samples [data-id="${id}"]`);
    const seen = await answers(frame, samples.find((sample) => sample.id === id).about);
    assert.deepEqual([seen.ours, seen.official, seen.ids, seen.different], [ours, official, ids, 0], id);
  }
  assert.doesNotMatch(await frame.textContent("#check"), /undefined|null|NaN|false(?! warning)/);
  await frame.selectOption("#country", "de");
  assert.equal((await answers(frame, samples[0].about)).summary, "Both accept this invoice.");
  await close();
});

test("ZUGFeRD: the rules of the profile, of the version in force on the day", { timeout: 180000 }, async () => {
  for (const [day, version] of [["2027-01-03", "2.5.2"], ["2027-01-04", "2.6"]]) {
    const server = await serve(dist, 8153), page = await browser.newPage(), requests = [];
    page.on("request", (request) => requests.push(new URL(request.url()).pathname));
    await page.clock.setFixedTime(new Date(`${day}T12:00:00`));
    await page.goto("http://127.0.0.1:8153/");
    await answers(page, samples[0].about);
    assert.equal(requests.some((path) => path.includes("zugferd")), false, "nothing of ZUGFeRD is loaded before it is needed");
    const expected = { "factur-x": ["Accepted", []], "zugferd-total": ["Rejected", ["BR-CO-16"]], "zugferd-minimum": ["Accepted", []] };
    for (const [id, [verdict, ids]] of Object.entries(expected)) {
      await page.click(`#samples [data-id="${id}"]`);
      const seen = await answers(page, samples.find((sample) => sample.id === id).about);
      assert.deepEqual([seen.ours, seen.official, seen.ids, seen.different, seen.leftovers], [verdict, verdict, ids, 0, undefined], `${id}, ${day}`);
      const checked = await page.locator("#checked-body li").allTextContents();
      assert.equal(checked.length, 4);
      for (const line of checked) assert.match(line, new RegExp(`version ${version.replaceAll(".", "\\.")}( |$)`));
      assert.equal(await page.isVisible("#note"), id === "zugferd-minimum");
    }
    assert.ok(requests.some((path) => path.includes(`zugferd-${version}`)));
    // A format error does not hide the rule findings here.
    await page.click('#samples [data-id="zugferd-total"]');
    await answers(page, samples.find((sample) => sample.id === "zugferd-total").about);
    await page.fill("#xml", (await page.inputValue("#xml")).replace("<ram:Name>Brake pads, pair</ram:Name>", "<ram:Colour>red</ram:Colour>"));
    await page.waitForFunction(() => /because of its format/.test(document.getElementById("summary").textContent), null, { timeout: 30000 });
    const both = await answers(page, "changed by you");
    assert.ok(both.ids.includes("BR-CO-16"));
    assert.equal(both.different, 0, both.summary);
    await page.close(); server.close();
  }
});
