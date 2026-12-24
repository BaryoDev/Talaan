// Draws questions.json: open questions, steps for the owner and decisions. Saves each answer with the page, at answers/<question id>.
{
  const box = document.getElementById("questions-body");
  const status = el("p", { className: "quiet", "aria-live": "polite" }, "Checking if answers can be saved with this page.");
  const answers = {};   // id -> { choice, note, at }
  const parts = {};     // id -> elements to update
  let db = null, questions = [];

  const asText = () => questions.map(({ id, title, choices }) => {
    const answer = answers[id];
    const label = choices.find((choice) => choice.id === answer?.choice)?.label ?? "no answer yet";
    return `${title}\n${label}${answer?.note ? `\nNote: ${answer.note}` : ""}`;
  }).join("\n\n");
  const copy = el("button", { type: "button", className: "line", onclick: (event) => copyText(asText(), event.currentTarget) }, "Copy my answers");

  function show(id, message) {
    const { buttons, note, saved } = parts[id], answer = answers[id];
    for (const button of buttons) button.setAttribute("aria-pressed", String(button.dataset.choice === answer?.choice));
    if (document.activeElement !== note && !note.dataset.changed) note.value = answer?.note ?? "";
    saved.textContent = message ?? "";
  }

  // One save at a time per question. A change made meanwhile is saved right after.
  async function save(id) {
    const part = parts[id];
    if (!answers[id]?.choice) { show(id, "Pick an answer first. The note is saved with it."); return; }
    if (!db) { show(id, "Kept on this screen. Use Copy my answers to send it."); return; }
    if (part.saving) { part.again = true; return; }
    part.saving = true;
    show(id, "Saving.");
    try {
      do { part.again = false; await db.doc(`answers/${id}`).set({ ...answers[id] }); } while (part.again);
      delete part.note.dataset.changed;
      show(id, "Saved. You can change it any time.");
    } catch (error) { show(id, `Not saved: ${error.message}. Use Copy my answers instead.`); }
    part.saving = false;
  }
  function change(id, values) {
    answers[id] = { choice: null, note: "", ...answers[id], ...values, at: new Date().toISOString() };
    save(id);
  }

  function draw({ id, title, why, choices }) {
    const buttons = choices.map((choice) => {
      const button = el("button", { type: "button", "aria-pressed": "false", onclick: () => change(id, { choice: choice.id }) },
        el("span", { className: "dot" }), el("span", {}, choice.label, choice.recommended && el("small", { className: "pick" }, "My recommendation"), choice.detail && el("small", {}, choice.detail)));
      button.dataset.choice = choice.id;
      return button;
    });
    let timer;
    const store = () => { clearTimeout(timer); if (note.value !== (answers[id]?.note ?? "")) change(id, { note: note.value }); };
    const note = el("input", { id: `note-${id}`, autocomplete: "off", maxLength: 1000, onchange: store,
      oninput: () => { note.dataset.changed = "1"; clearTimeout(timer); timer = setTimeout(store, 1200); } });
    const saved = el("p", { className: "saved", "aria-live": "polite" });
    parts[id] = { buttons, note, saved };
    return el("fieldset", { className: "question" }, el("legend", {}, title), why && el("p", {}, why), el("div", { className: "choices" }, buttons),
      el("div", { className: "note" }, el("label", { htmlFor: `note-${id}` }, "Note (optional)"), note), saved);
  }

  async function connect() {
    try { db = await self.claude?.use?.("db") ?? null; } catch { db = null; }
    if (!db) { status.textContent = "Answers cannot be saved here. Pick them, then use Copy my answers and paste them in the chat."; return; }
    status.textContent = "Your answers are saved with this page.";
    for (const { id } of questions) {
      const early = answers[id];
      db.doc(`answers/${id}`).onSnapshot((snapshot) => {
        if (parts[id].saving) return;
        if (snapshot.exists) { const { choice = null, note = "", at = "" } = snapshot.data(); answers[id] = { choice, note, at }; }
        else if (early) return;
        show(id, snapshot.exists ? "Saved. You can change it any time." : "");
      }, (error) => show(id, `The saved answer could not be read: ${error.message}`));
      if (early) save(id);
    }
  }

  let resolveDrafts;
  const drafts = new Promise((resolve) => { resolveDrafts = resolve; });
  self.pageDrafts = () => ({ form: self.formDraft?.read(), notes: Object.fromEntries(Object.entries(parts).filter(([, part]) => part.note.dataset.changed).map(([id, part]) => [id, part.note.value])) });
  self.savedDrafts = (data) => { self.formDraft?.restore(data?.form); resolveDrafts(data?.notes ?? {}); };

  loadJson("questions.json").then(async (loaded) => {
    questions = loaded.questions;
    const list = (title, items) => items?.length ? [el("h3", {}, title), el("ul", {}, items.map((item) => el("li", {}, item)))] : [];
    box.replaceChildren(...(questions.length ? [status, ...questions.map(draw), copy] : [el("p", {}, "No open questions right now.")]),
      ...list("Only you can do this, later", loaded.later), ...list("You decided", loaded.decided));
    if (!questions.length) return;
    connect();
    for (const [id, text] of Object.entries(await drafts)) if (parts[id]) { parts[id].note.value = text; parts[id].note.dataset.changed = "1"; }
  }).catch(() => box.replaceChildren(el("p", {}, "The questions could not be loaded. Reloading the page may help.")));
}
