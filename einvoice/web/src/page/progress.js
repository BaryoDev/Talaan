// Draws status.json. Every number and sentence comes from that file.
{
  const box = document.getElementById("progress-body");
  const list = (title, items) => items?.length ? el("div", {}, el("h3", {}, title), el("ul", {}, items.map((item) => el("li", {}, item)))) : null;
  loadJson("status.json").then((status) => box.replaceChildren(...[
    el("p", { className: "quiet" }, `Updated ${showDate(status.updated)}.`),
    status.summary && el("p", {}, status.summary),
    status.numbers?.length && el("dl", { className: "numbers" }, status.numbers.map((entry) =>
      el("div", {}, el("dt", {}, entry.value), el("dd", {}, entry.label, entry.note && el("span", { className: "quiet" }, ` ${entry.note}`))))),
    el("div", { className: "lists" }, list("Works now", status.works), list("Not proven yet", status.notProven), list("Next", status.next)),
  ].filter(Boolean))).catch(() => box.replaceChildren(el("p", {}, "The progress file could not be loaded. Reloading the page may help.")));
}
