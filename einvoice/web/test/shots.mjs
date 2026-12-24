// Takes screenshots of web/dist at three widths, light and dark, plus one in a sandboxed frame.
// Usage: node shots.mjs <out folder> [sample id]
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import { execSync } from "node:child_process";
import { serve } from "./server.mjs";
const require = createRequire(`${execSync("npm root -g").toString().trim()}/`);
const { chromium } = require("playwright");
const [, , out, sample = "wrong-vat-sum"] = process.argv;
const server = await serve(fileURLToPath(new URL("../dist", import.meta.url)), 8110);
const browser = await chromium.launch();
for (const width of [360, 720, 1280]) for (const colorScheme of ["light", "dark"]) {
  const page = await browser.newPage({ viewport: { width, height: width === 360 ? 780 : 860 }, colorScheme });
  page.on("console", (m) => m.type() === "error" && console.log(width, colorScheme, m.text().slice(0, 200)));
  page.on("pageerror", (e) => console.log("page error", e.message));
  await page.goto("http://127.0.0.1:8110/");
  await page.click(`#samples [data-id="${sample}"]`);
  await page.waitForFunction(() => /accept|reject|differ|cover/i.test(document.getElementById("summary").textContent) && !/Waiting/.test(document.getElementById("summary").textContent), null, { timeout: 60000 });
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(800);
  await page.screenshot({ path: `${out}/${width}-${colorScheme}-first.png` });
  await page.screenshot({ path: `${out}/${width}-${colorScheme}-full.png`, fullPage: true });
  const wide = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
  if (wide > 0) console.log(`${width}: page is ${wide}px too wide`);
  await page.close();
}
await browser.close(); server.close();
