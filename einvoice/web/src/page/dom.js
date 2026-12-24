// Builds elements. Text always goes in as text, so nothing from an invoice can become markup.
self.el = function (tag, properties = {}, ...children) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(properties)) {
    if (value === undefined || value === null || value === false) continue;
    if (name.startsWith("on")) node.addEventListener(name.slice(2), value);
    else if (name in node && !name.startsWith("aria")) node[name] = value;
    else node.setAttribute(name, value === true ? "" : value);
  }
  node.append(...present(children));
  return node;
};

// Leaves out null, undefined, false, 0 and "", so "condition && element" can stand in a list.
const present = (children) => children.flat().filter(Boolean);
self.fill = (node, ...children) => node.replaceChildren(...present(children));

self.copyText = async function (text, button) {
  const before = button.textContent;
  try { await navigator.clipboard.writeText(text); button.textContent = "Copied"; }
  catch { button.textContent = "Copying is blocked here"; }
  setTimeout(() => { button.textContent = before; }, 2000);
};

self.loadJson = async function (path) {
  const response = await fetch(path);
  if (!response.ok) throw new Error(`${path}: ${response.status}`);
  return response.json();
};

// "2026-12-24" as a readable date, without time zone surprises.
self.showDate = function (iso) {
  const [year, month, day] = iso.split("-").map(Number);
  return new Date(year, month - 1, day).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric" });
};
