// Paints godot/vehicles/Prints.png: number plates, route boards and the lettering and pictures on
// Kathmandu's buses, tempos and lorries. Every firm on them is made up. tools/fleet/parts.py says
// where each lies (PRINTS). The lettering is in OFL fonts (godot/fonts/CREDITS.md).
// In an empty folder outside the repository:
//   npm i playwright @fontsource/{yatra-one,khand,baloo-2,rozha-one,mukta,archivo-black,oswald}
// then, with this file copied into that folder:
//   node paint-vehicles.mjs Prints.png
import { readFileSync } from "node:fs";

import { chromium } from "playwright";

const SIZE = 2048;
const FONTS = {
  yatra: ["yatra-one", 400, ["devanagari", "latin"]],
  khand: ["khand", 700, ["devanagari", "latin"]],
  baloo: ["baloo-2", 800, ["devanagari", "latin"]],
  rozha: ["rozha-one", 400, ["devanagari", "latin"]],
  mukta: ["mukta", 700, ["devanagari", "latin"]],
  archivo: ["archivo-black", 400, ["latin"]],
  oswald: ["oswald", 600, ["latin"]],
};
const RANGES = { devanagari: "U+0900-097F,U+200C-200D,U+20A8,U+25CC", latin: "U+0000-00FF,U+2013-2014,U+2022" };

/** Words that shrink to fit `most`, with an optional outline. */
const say = (x, y, words, size, fill, font, more = {}) =>
  `<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" font-family="${font}" text-anchor="${more.at ?? "middle"}"
    ${more.most ? `data-most="${more.most}"` : ""} ${more.gap ? `letter-spacing="${more.gap}"` : ""}
    ${more.rim ? `stroke="${more.rim}" stroke-width="${more.thick ?? 6}" stroke-linejoin="round" paint-order="stroke"` : ""}>${words}</text>`;
const box = (x, y, w, h, fill, r = 0, more = "") => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" ${more}/>`;
const round = (x, y, r, fill, more = "") => `<circle cx="${x}" cy="${y}" r="${r}" fill="${fill}" ${more}/>`;
const shape = (d, fill, more = "") => `<path d="${d}" fill="${fill}" ${more}/>`;
const list = (n, f) => Array.from({ length: n }, (_, i) => f(i)).join("");
/** A picture in its place: left, top, right and bottom as parts of the sheet. */
const at = ([l, t, r, b], draw) => {
  const [w, h] = [(r - l) * SIZE, (b - t) * SIZE];
  return `<svg x="${l * SIZE}" y="${t * SIZE}" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${draw(w, h)}</svg>`;
};

// Plates ------------------------------------------------------------------------------------------
// White on red for a private car, on black for hire, on green for an electric one.
const RED = "#ad1c20";
const BLACK = "#151515";
const GREEN = "#0e7a42";
const PLATES = [
  ["बा १४ च", "७२४३", RED], ["बा ९ च", "१०८६", RED], ["बा १९ च", "४५१९", RED],
  ["ग १ च", "३३०७", RED], ["बा ११ च", "९६५२", RED], ["लु २ च", "२७८०", RED],
  ["बा २ ज", "४५१२", BLACK], ["बा १ ज", "८८०३", BLACK], ["बा ३ ख", "६२४७", BLACK],
  ["बा ४ ख", "१९५०", BLACK], ["बा १ ह", "०७३६", BLACK], ["ना ५ ख", "५३९८", BLACK],
  ["बा २२ च", "३८१४", GREEN], ["बा २१ च", "६०७२", GREEN], ["बा २३ च", "०९४५", GREEN],
  ["बा १७ च", "८८४८", RED],
];
const plates = PLATES.map(([series, digits, board], i) => {
  const y = i * 128;
  const rim = (x, w) => box(x, y, w, 128, board) + box(x + 7, y + 7, w - 14, 114, "none", 9, `stroke="#fff" stroke-width="4"`);
  return `${rim(0, 512)}${say(256, y + 92, `${series} ${digits}`, 92, "#fff", "mukta", { most: 450 })}
    ${rim(512, 192)}${say(608, y + 54, series, 48, "#fff", "mukta", { most: 150 })}${say(608, y + 109, digits, 62, "#fff", "mukta", { most: 160 })}
    ${list(4, (k) => round([20, 492, 530, 686][k], y + 64, 4, "#8d8d8d"))}`;
});

// Flowers and frames as the yards of Birgunj and Butwal paint them ---------------------------------
const lotus = (x, y, r, a = "#e8517f", b = "#fbd3de") =>
  `<g transform="translate(${x} ${y}) scale(${r / 50})">
    ${[-68, 68, -40, 40, 0].map((t, i) => shape("M0 26C-20 6-16-26 0-46C16-26 20 6 0 26Z", i % 2 ? a : b, `transform="rotate(${t} 0 26)" stroke="#8d1f45" stroke-width="2"`)).join("")}
    ${shape("M-46 30C-24 44 24 44 46 30C28 26-28 26-46 30Z", "#2f8a4b", `stroke="#174f2a" stroke-width="2"`)}</g>`;
const rose = (x, y, r, c = "#d8232f") =>
  `${list(8, (i) => round(x + Math.cos((i * Math.PI) / 4) * r * 0.62, y + Math.sin((i * Math.PI) / 4) * r * 0.62, r * 0.38, c, `stroke="#5f0d14" stroke-width="1.5"`))}${round(x, y, r * 0.42, "#ffd34a")}${round(x, y, r * 0.2, c)}`;
const diamond = (x, y, w, h, a, b, c) =>
  `${shape(`M${x} ${y - h}L${x + w} ${y}L${x} ${y + h}L${x - w} ${y}Z`, a)}${shape(`M${x} ${y - h * 0.66}L${x + w * 0.66} ${y}L${x} ${y + h * 0.66}L${x - w * 0.66} ${y}Z`, b)}${shape(`M${x} ${y - h * 0.32}L${x + w * 0.32} ${y}L${x} ${y + h * 0.32}L${x - w * 0.32} ${y}Z`, c)}`;
const frame = (w, h, a, b) =>
  `${box(3, 3, w - 6, h - 6, "none", 0, `stroke="${a}" stroke-width="6"`)}${box(12, 12, w - 24, h - 24, "none", 0, `stroke="${b}" stroke-width="3"`)}`;

const boards = (nepali, english, board, ink, second) => (w, h) =>
  `${box(0, 0, w, h, board)}${box(5, 5, w - 10, h - 10, "none", 4, `stroke="${ink}" stroke-width="3"`)}
   ${say(w * 0.40, h * 0.70, nepali, h * 0.62, ink, "mukta", { most: w * 0.70 })}${say(w * 0.88, h * 0.66, english, h * 0.42, second, "oswald", { most: w * 0.19 })}`;

const pictures = [
  at([0.36, 0, 0.5, 0.0625], (w, h) => `${box(0, 0, w, h, "#efbb1c")}${say(w / 2, h * 0.80, "TAXI", h * 0.84, "#141414", "archivo", { most: w * 0.9 })}`),
  at([0.51, 0, 0.68, 0.0625], (w, h) => `${box(0, 0, w, h, "#1f8a4c")}${say(w / 2, h * 0.52, "सफा टेम्पो", h * 0.56, "#fff", "baloo", { most: w * 0.9 })}
    ${say(w / 2, h * 0.89, "SAFA TEMPO · ELECTRIC", h * 0.27, "#ffe37a", "oswald", { most: w * 0.86, gap: 2 })}`),
  at([0.69, 0, 1, 0.038], boards("रत्नपार्क – चाबहिल – बौद्ध", "26", "#f6f3ea", "#b3202a", "#16408f")),
  at([0.69, 0.04, 1, 0.078], boards("कलंकी · कोटेश्वर · गौशाला", "RING ROAD", "#fff", "#17417e", "#c02a24")),
  at([0.69, 0.08, 1, 0.118], boards("सिंहदरबार – पुतलीसडक", "14", "#ffe14d", "#17301f", "#b3202a")),
  at([0.36, 0.125, 0.68, 0.177], (w, h) => `${box(0, 0, w, h, "#12181a")}${say(w * 0.5, h * 0.76, "रत्नपार्क – गौशाला – बौद्ध", h * 0.70, "#ffb52e", "khand", { most: w * 0.92 })}`),
  at([0.36, 0.18, 0.68, 0.22], (w, h) => `${box(0, 0, w, h, "#f3efe2")}${say(w * 0.5, h * 0.78, "हिमचुली यातायात", h * 0.80, "#b3202a", "yatra", { most: w * 0.92 })}`),
  at([0.36, 0.223, 0.68, 0.269], (w, h) => `${say(w * 0.5, h * 0.60, "हिमचुली यातायात", h * 0.66, "#fdf8e8", "yatra", { most: w * 0.96, rim: "#0b3b2c", thick: 5 })}
    ${say(w * 0.5, h * 0.95, "HIMCHULI YATAYAT · KATHMANDU", h * 0.27, "#ffd95a", "oswald", { most: w * 0.8, gap: 3 })}`),
  at([0.36, 0.272, 1, 0.316], (w, h) => `${box(0, 0, w, h, "#e9e4d2")}${say(w * 0.5, h * 0.74, "रत्नपार्क · पुतलीसडक · माइतीदेवी · गौशाला · चाबहिल · बौद्ध", h * 0.64, "#1c5a45", "mukta", { most: w * 0.96 })}`),
  // The crown over a lorry's cab.
  at([0.36, 0.32, 0.8, 0.4], (w, h) => `${box(0, 0, w, h, "#9c1f26")}${frame(w, h, "#f3c03a", "#2f8a6b")}
    ${lotus(h * 0.62, h * 0.52, h * 0.38)}${lotus(w - h * 0.62, h * 0.52, h * 0.38)}
    ${say(w / 2, h * 0.60, "पवनपुत्र ढुवानी सेवा", h * 0.56, "#ffe07a", "yatra", { most: w * 0.64, rim: "#3a0a0e", thick: 7 })}
    ${say(w / 2, h * 0.86, "NEPAL ROAD CARRIER", h * 0.20, "#fff", "archivo", { most: w * 0.56, gap: 4 })}`),
  // Its tailgate: the Himalaya at sunrise over a lake, and a farewell.
  at([0.36, 0.41, 0.7, 0.55], (w, h) => `<defs><linearGradient id=sky x2=0 y2=1><stop stop-color="#2d6fb0"/><stop offset=".55" stop-color="#f7b25a"/><stop offset=".7" stop-color="#ffe2a0"/></linearGradient></defs>
    ${box(0, 0, w, h, "url(#sky)")}${round(w * 0.5, h * 0.52, h * 0.13, "#ffef9e")}
    ${shape(`M0 ${h * 0.62}L${w * 0.14} ${h * 0.36}L${w * 0.23} ${h * 0.47}L${w * 0.36} ${h * 0.24}L${w * 0.48} ${h * 0.5}L${w * 0.6} ${h * 0.32}L${w * 0.74} ${h * 0.5}L${w * 0.87} ${h * 0.30}L${w} ${h * 0.52}V${h * 0.7}H0Z`, "#e9f1f8")}
    ${shape(`M0 ${h * 0.62}L${w * 0.14} ${h * 0.36}L${w * 0.13} ${h * 0.6}ZM${w * 0.23} ${h * 0.47}L${w * 0.36} ${h * 0.24}L${w * 0.34} ${h * 0.6}ZM${w * 0.48} ${h * 0.5}L${w * 0.6} ${h * 0.32}L${w * 0.59} ${h * 0.6}ZM${w * 0.74} ${h * 0.5}L${w * 0.87} ${h * 0.3}L${w * 0.86} ${h * 0.6}Z`, "#8fa9c9")}
    ${shape(`M0 ${h * 0.60}Q${w * 0.2} ${h * 0.52} ${w * 0.45} ${h * 0.60}T${w} ${h * 0.58}V${h * 0.72}H0Z`, "#2f6b3c")}${box(0, h * 0.68, w, h * 0.32, "#2b7fa3")}
    ${list(9, (i) => box(w * 0.36 - i * 9, h * (0.70 + i * 0.022), w * 0.28 + i * 18, 3, "#ffe9b0", 1, `opacity="${0.8 - i * 0.07}"`))}
    ${lotus(w * 0.12, h * 0.84, h * 0.13)}${lotus(w * 0.88, h * 0.84, h * 0.13)}${frame(w, h, "#f3c03a", "#9c1f26")}
    ${say(w / 2, h * 0.215, "फेरि भेटौंला", h * 0.19, "#fff", "yatra", { rim: "#9c1f26", thick: 9, most: w * 0.7 })}
    ${say(w / 2, h * 0.93, "SEE YOU AGAIN", h * 0.10, "#ffe14d", "archivo", { rim: "#17303a", thick: 6, gap: 3, most: w * 0.56 })}`),
  at([0.71, 0.41, 0.84, 0.55], (w, h) => `${round(w / 2, h / 2, w * 0.485, "#f3c03a")}${round(w / 2, h / 2, w * 0.44, "#17517e")}
    ${shape(`M${w * 0.16} ${h * 0.62}L${w * 0.36} ${h * 0.34}L${w * 0.47} ${h * 0.47}L${w * 0.62} ${h * 0.27}L${w * 0.85} ${h * 0.62}Z`, "#f4f8fb")}
    ${say(w / 2, h * 0.77, "पवनपुत्र", h * 0.15, "#ffe07a", "yatra", { most: w * 0.6 })}`),
  // Two rows of panels for the bays along its sides.
  at([0.36, 0.56, 1, 0.70], (w, h) => {
    const [c, r] = [w / 6, h / 2];
    const field = ["#b8342c", "#1d6a86", "#e0a127", "#2f7a48", "#c9572f", "#23477f"];
    const cell = (i, j) => {
      const [x, y, f] = [i * c, j * r, field[(i * 2 + j * 3) % 6]];
      const mid = [x + c / 2, y + r / 2];
      const art = j === 0
        ? i % 2 ? `${rose(mid[0], mid[1], r * 0.30)}${rose(mid[0] - c * 0.30, mid[1], r * 0.18, "#f0a72c")}${rose(mid[0] + c * 0.30, mid[1], r * 0.18, "#f0a72c")}` : lotus(mid[0], mid[1], r * 0.36)
        : list(3, (k) => diamond(x + c * (0.2 + k * 0.3), mid[1], c * 0.13, r * 0.36, "#ffd95a", k % 2 ? "#1d6a86" : "#b8342c", "#fff3cf"));
      return `${box(x, y, c, r, f)}${box(x + 9, y + 9, c - 18, r - 18, "none", 6, `stroke="#ffe07a" stroke-width="4"`)}${art}`;
    };
    return list(6, (i) => cell(i, 0) + cell(i, 1));
  }),
  at([0.36, 0.71, 0.8, 0.745], (w, h) => `${box(0, 0, w, h, "#1f4f8f")}${say(w / 2, h * 0.76, "काठमाडौं · पोखरा · बुटवल · भैरहवा", h * 0.70, "#fff", "mukta", { most: w * 0.94 })}`),
  at([0.36, 0.75, 0.8, 0.785], (w, h) => `${box(0, 0, w, h, "#e8b02c")}${say(w * 0.27, h * 0.80, "HORN PLEASE", h * 0.78, "#9c1f26", "archivo", { most: w * 0.46 })}
    ${say(w * 0.75, h * 0.76, "हर्न दिनुहोस्", h * 0.80, "#17303a", "baloo", { most: w * 0.44 })}`),
  at([0.82, 0.71, 1, 0.80], (w, h) => `${say(w / 2, h * 0.46, "EVEREST", h * 0.42, "#2b2a28", "oswald", { most: w * 0.94, gap: 10 })}
    ${say(w / 2, h * 0.84, "SOUTH COL EXPEDITION", h * 0.24, "#a5341f", "oswald", { most: w * 0.94, gap: 4 })}`),
];

const faces = Object.entries(FONTS).flatMap(([name, [family, weight, scripts]]) =>
  scripts.map((script) => {
    const data = readFileSync(`node_modules/@fontsource/${family}/files/${family}-${script}-${weight}-normal.woff2`).toString("base64");
    return `@font-face{font-family:${name};src:url(data:font/woff2;base64,${data});unicode-range:${RANGES[script]}}`;
  }),
);

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: SIZE, height: SIZE } });
await page.setContent(`<style>${faces.join("")}*{margin:0}body{background:transparent}svg{display:block}text{white-space:pre}</style>
  <svg width="${SIZE}" height="${SIZE}">${plates.join("")}${pictures.join("")}</svg>`);
await page.evaluate(async () => {
  await document.fonts.ready;
  for (const words of document.querySelectorAll("[data-most]")) {
    const [most, wide] = [Number(words.dataset.most), words.getComputedTextLength()];
    if (wide > most) words.setAttribute("font-size", (Number(words.getAttribute("font-size")) * most) / wide);
  }
});
await page.screenshot({ path: process.argv[2] ?? "Prints.png", omitBackground: true });
await browser.close();
