// "Switch from ZUGFeRD-csharp": the one-line change, and a small form that uses the library.
{
  const today = new Date();
  const iso = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  const fields = [
    { id: "seller", label: "Seller", value: "Nordufer Werkzeuge GmbH", wide: true },
    { id: "buyer", label: "Buyer", value: "Stadt Birkenau am See", wide: true },
    { id: "item", label: "Item", value: "Cordless drill, 18 V", wide: true },
    { id: "quantity", label: "Quantity", value: "2", number: true },
    { id: "price", label: "Price each, EUR", value: "149.50", number: true },
    { id: "rate", label: "VAT rate", options: [["19", "19%"], ["7", "7%"]] },
    { id: "format", label: "XML format", options: [["CII", "CII"], ["UBL", "UBL"]] },
    { id: "number", label: "Invoice number", value: "R-2026-001" },
    { id: "date", label: "Invoice date", value: iso(today), type: "date" },
    { id: "reference", label: "Buyer reference (Leitweg-ID)", value: "04011000-12345-03", wide: true },
  ];
  const input = (field) => field.options
    ? el("select", { id: `form-${field.id}` }, field.options.map(([value, label]) => el("option", { value }, label)))
    : el("input", { id: `form-${field.id}`, type: field.type ?? "text", value: field.value, inputMode: field.number ? "decimal" : "text", autocomplete: "off" });
  const read = () => Object.fromEntries(fields.map((field) => [field.id, document.getElementById(`form-${field.id}`).value.trim()]));

  const output = el("pre", { id: "form-xml", tabIndex: 0, "aria-label": "XML built by the library" }, "The XML appears here once the library has loaded.");
  const note = el("p", { className: "quiet", "aria-live": "polite" });
  let xml = "", turn = 0;

  async function build() {
    const mine = ++turn, form = read();
    for (const field of fields.filter((f) => f.number)) {
      form[field.id] = form[field.id].replace(",", ".");
      if (!/^\d+(\.\d+)?$/.test(form[field.id])) { note.textContent = `${field.label}: please enter a number, such as 12.50.`; return; }
    }
    if (!form.date) { note.textContent = "Please choose an invoice date."; return; }
    try {
      const result = await self.library.ask("create", form);
      if (mine !== turn) return;
      if (result.error) throw new Error(result.error);
      xml = result.xml; output.textContent = xml; note.textContent = "";
    } catch (error) { note.textContent = `The library could not build this invoice. ${error.message}`; }
  }

  const form = el("form", { onsubmit: (event) => { event.preventDefault(); if (xml) self.checkText("Invoice from the form", xml); }, oninput: build },
    el("div", { className: "fields" }, fields.map((field) => el("label", { className: field.wide ? "wide" : "" }, field.label, input(field)))),
    el("div", { className: "actions" },
      el("button", { type: "submit", className: "main" }, "Check this invoice"),
      el("button", { type: "button", className: "line", onclick: (event) => copyText(xml, event.currentTarget) }, "Copy the XML")),
    note);

  document.getElementById("switch-body").append(
    el("p", {}, "Change one line in your project file:"),
    el("div", { className: "swap" },
      el("div", {}, el("h3", {}, "Before"), el("pre", {}, '<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />')),
      el("div", {}, el("h3", {}, "After"), el("pre", {}, '<PackageReference Include="{{NAME}}" Version="0.1.0-preview.1" />'))),
    el("p", {}, "Your code stays as it is, including ", el("code", {}, "using s2industries.ZUGFeRD;"), ". For PDF files, change ",
      el("code", {}, "ZUGFeRD.PDF-csharp"), " to ", el("code", {}, "{{NAME}}.Pdf"), " in the same way."),
    el("p", {}, "The package is not on nuget.org yet. The Progress section says when it is."),
    el("div", { className: "make" },
      el("div", {}, el("h3", {}, "Try it: build an invoice"), el("p", { className: "quiet" }, "The library builds this XML here, in your browser. The contact, tax and bank details are made up."), form),
      el("div", {}, el("h3", {}, "The XML it writes"), output)));

  self.formDraft = { read, restore: (draft) => { for (const [id, value] of Object.entries(draft ?? {})) { const field = document.getElementById(`form-${id}`); if (field) field.value = value; } } };
  build();
}
