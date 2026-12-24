// What the painters of the shops' prints share: an SVG pen, the lettering in OFL fonts
// (godot/fonts/CREDITS.md), and the camera that keeps the sheet as a picture. In an empty folder
// outside the repository:
//   npm i playwright @fontsource/{yatra-one,khand,baloo-2,rozha-one,mukta,oswald,playfair-display,lobster,bebas-neue,abril-fatface,archivo-black,courier-prime,poppins}
// then, with print-kit.mjs and the painter copied into that folder, run the painter.
import { readFileSync, writeFileSync } from "node:fs";

import { chromium } from "playwright";

const SIZE = 4096;
const FONTS = {
  yatra: ["yatra-one", 400],
  khand: ["khand", 700],
  baloo: ["baloo-2", 800],
  rozha: ["rozha-one", 400],
  mukta: ["mukta", 700],
  oswald: ["oswald", 600],
  playfair: ["playfair-display", 700],
  lobster: ["lobster", 400],
  bebas: ["bebas-neue", 400],
  abril: ["abril-fatface", 400],
  archivo: ["archivo-black", 400],
  courier: ["courier-prime", 700],
  poppins: ["poppins", 600],
};
const DEVANAGARI = new Set(["yatra", "khand", "baloo", "rozha", "mukta"]);

let seed = 5;
/** Seeded, so that a repaint comes out the same. */
export function rnd(min = 0, max = 1) {
  seed = (seed * 48271) % 2147483647;
  return min + ((max - min) * seed) / 2147483647;
}
export const list = (n, f) => Array.from({ length: n }, (_, i) => f(i)).join("");
export const safe = (s) => String(s).replaceAll("&", "&amp;").replaceAll("<", "&lt;");

/** Words that shrink to fit `most`, with an optional outline and slant. */
export const say = (x, y, words, size, fill, font, more = {}) =>
  `<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" font-family="${font}" text-anchor="${more.at ?? "middle"}"
    ${more.most ? `data-most="${more.most}"` : ""} ${more.gap ? `letter-spacing="${more.gap}"` : ""}
    ${more.rim ? `stroke="${more.rim}" stroke-width="${more.thick ?? 8}" stroke-linejoin="round" paint-order="stroke"` : ""}
    ${more.turn ? `transform="rotate(${more.turn} ${x} ${y})"` : ""}>${safe(words)}</text>`;
export const box = (x, y, w, h, fill, r = 0, more = "") =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" ${more}/>`;
export const round = (x, y, r, fill, more = "") =>
  `<circle cx="${x}" cy="${y}" r="${r}" fill="${fill}" ${more}/>`;
export const oval = (x, y, rx, ry, fill, more = "") =>
  `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="${fill}" ${more}/>`;
export const line = (d, stroke, w, more = "") =>
  `<path d="${d}" stroke="${stroke}" stroke-width="${w}" fill="none" stroke-linecap="round" ${more}/>`;
export const shape = (d, fill, more = "") => `<path d="${d}" fill="${fill}" ${more}/>`;
let ids = 0;
/** A gradient, top to bottom or from the middle out. */
export function blend(kind, ...stops) {
  const id = `g${ids++}`;
  const inner = stops
    .map((c, i) => `<stop offset="${i / (stops.length - 1)}" stop-color="${c}"/>`)
    .join("");
  return kind === "round"
    ? [`<radialGradient id="${id}">${inner}</radialGradient>`, `url(#${id})`]
    : [
        `<linearGradient id="${id}" x1="0" y1="0" x2="${kind === "across" ? 1 : 0}" y2="${kind === "across" ? 0 : 1}">${inner}</linearGradient>`,
        `url(#${id})`,
      ];
}
export const bars = (x, y, w, h) =>
  box(x - 6, y - 5, w + 12, h + 18, "#fff") +
  list(34, (i) => box(x + (i * w) / 34, y, (rnd(0.25, 0.95) * w) / 34, h, "#111")) +
  say(x + w / 2, y + h + 11, "8 901030 " + Math.floor(rnd(100000, 999999)), 11, "#111", "courier");
export const small = (x, y, w, rows, fill, size = 7) =>
  list(rows, (i) =>
    box(x, y + i * size * 1.6, w * rnd(0.7, 1), size * 0.55, fill, 1, 'opacity=".75"'),
  );
export const star = (x, y, r, n, fill, inner = 0.8) =>
  shape(
    "M" +
      Array.from({ length: n * 2 }, (_, i) => {
        const a = (Math.PI * i) / n;
        const q = i % 2 ? r * inner : r;
        return `${(x + Math.sin(a) * q).toFixed(1)} ${(y - Math.cos(a) * q).toFixed(1)}`;
      }).join("L") +
      "Z",
    fill,
  );
export const hills = (w, y, h, sky, snow, rock, more = 1) => {
  const n = 9;
  const tops = Array.from({ length: n + 1 }, (_, i) => [
    (i * w) / n,
    y - h * (i % 2 ? rnd(0.55, 1) : rnd(0.1, 0.4)) * more,
  ]);
  const path = `M0 ${y + h}L${tops.map((p) => p.join(" ")).join("L")}L${w} ${y + h}Z`;
  return (
    (sky ? box(0, 0, w, y + h, sky) : "") +
    shape(path, snow) +
    list(n + 1, (i) => {
      const [x, t] = tops[i];
      return shape(
        `M${x} ${t}l${rnd(8, 22)} ${h * 0.5}l${-rnd(2, 12)} ${h * 0.2}l${rnd(20, 40)} ${h * 0.5}L${x + w / n} ${y + h}L${x} ${y + h}Z`,
        rock,
        'opacity=".55"',
      );
    })
  );
};
export const bowl = (x, y, r, dish, broth) => {
  const [g, fill] = blend("round", broth, "#7a3208");
  return (
    g +
    oval(x, y + r * 0.62, r * 0.95, r * 0.14, "#0004") +
    shape(
      `M${x - r} ${y}Q${x - r * 0.75} ${y + r * 0.72} ${x - r * 0.3} ${y + r * 0.66}L${x + r * 0.3} ${y + r * 0.66}Q${x + r * 0.75} ${y + r * 0.72} ${x + r} ${y}Z`,
      dish,
    ) +
    oval(x, y, r, r * 0.34, "#fff") +
    oval(x, y, r * 0.93, r * 0.29, fill) +
    list(26, () => {
      const a = rnd(-0.75, 0.75) * r;
      const b = rnd(-0.17, 0.17) * r;
      return line(
        `M${x + a} ${y + b}q${rnd(-30, 30)} ${rnd(-24, 8)} ${rnd(20, 60)} ${rnd(-10, 10)}t${rnd(-40, 30)} ${rnd(-8, 12)}`,
        ["#ffe39a", "#ffd266", "#f7bb45"][Math.floor(rnd(0, 3))],
        r * 0.05,
      );
    }) +
    oval(x + r * 0.34, y - r * 0.04, r * 0.2, r * 0.12, "#fff8e6") +
    oval(x + r * 0.34, y - r * 0.05, r * 0.1, r * 0.06, "#f39a1c") +
    list(9, () =>
      round(
        x + rnd(-0.6, 0.6) * r,
        y + rnd(-0.16, 0.14) * r,
        r * 0.035,
        ["#2f8a2e", "#c5231a", "#4fae3a"][Math.floor(rnd(0, 3))],
      ),
    ) +
    list(3, (i) =>
      line(
        `M${x - r * 0.35 + i * r * 0.32} ${y - r * 0.42}q${r * 0.12} ${-r * 0.2} 0 ${-r * 0.36}t0 ${-r * 0.3}`,
        "#fff",
        r * 0.035,
        'opacity=".5"',
      ),
    )
  );
};

/** Draws every family of prints on one sheet, photographs it, and writes the shader's list of where
 * each lies. `prefix` keeps one sheet's names from another's. */
export async function publish({ families, picture, include, by, prefix, cloth }) {
  const names = Object.keys(families);
  const art = names.map((name) => {
    const { at, cell, many, across = many, draw } = families[name];
    return list(many, (i) => {
      const x = at[0] + (i % across) * cell[0];
      const y = at[1] + Math.floor(i / across) * cell[1];
      if (x + cell[0] > SIZE || y + cell[1] > SIZE)
        throw new Error(`${name} ${i} falls off the picture`);
      return `<svg x="${x}" y="${y}" width="${cell[0]}" height="${cell[1]}">${draw(i, ...cell)}</svg>`;
    });
  });
  const faces = Object.entries(FONTS).flatMap(([name, [family, weight]]) =>
    (DEVANAGARI.has(name) ? ["devanagari", "latin"] : ["latin"]).map((script) => {
      const file = `node_modules/@fontsource/${family}/files/${family}-${script}-${weight}-normal.woff2`;
      const range =
        script === "latin" ? "U+0000-00FF,U+2000-206F" : "U+0900-097F,U+200C-200D,U+25CC";
      return `@font-face{font-family:${name};src:url(data:font/woff2;base64,${readFileSync(file).toString("base64")});unicode-range:${range}}`;
    }),
  );

  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: SIZE, height: SIZE } });
  await page.setContent(
    `<style>${faces.join("")}*{margin:0}svg{display:block}</style><svg width="${SIZE}" height="${SIZE}" xmlns="http://www.w3.org/2000/svg">${art.join("")}</svg>`,
  );
  await page.evaluate(async () => {
    await document.fonts.ready;
    for (const t of document.querySelectorAll("text[data-most]")) {
      const wide = t.getComputedTextLength();
      const most = Number(t.dataset.most);
      if (wide > most)
        t.setAttribute("font-size", String((Number(t.getAttribute("font-size")) * most) / wide));
    }
  });
  await page.screenshot({ path: picture, type: "jpeg", quality: 91 });
  await browser.close();

  const f = (n) => (n / SIZE).toFixed(8);
  const rows = names.map((n) => {
    const { at, cell } = families[n];
    return `    vec4(${[...at, ...cell].map(f).join(", ")}) // ${n}`;
  });
  const counts = names.map(
    (n) => `ivec2(${families[n].across ?? families[n].many}, ${families[n].many})`,
  );
  writeFileSync(
    include,
    `// Written by tools/${by}: where each family of prints lies in textures/${picture.split("/").pop()}.
const vec4 ${prefix}_CELL[${names.length}] = vec4[](
${rows.map((r, i) => (i < rows.length - 1 ? r.replace(") //", "), //") : r)).join("\n")}
);
const ivec2 ${prefix}_COUNT[${names.length}] = ivec2[](
    ${counts.join(", ")}
);
${cloth ? `const int ${prefix}_CLOTH = ${names.indexOf(cloth)};\n` : ""}`,
  );
}
