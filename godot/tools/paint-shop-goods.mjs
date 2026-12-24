// Paints godot/textures/shop_goods.jpg, the print on the goods of Kathmandu's shops, and writes
// godot/shaders/shop_prints.gdshaderinc, which says where each family of prints lies in it. The
// brands, titles and places on them are made up. The lettering is in OFL fonts
// (godot/fonts/CREDITS.md). In an empty folder outside the repository:
//   npm i playwright @fontsource/{yatra-one,khand,baloo-2,rozha-one,mukta,oswald,playfair-display,lobster,bebas-neue,abril-fatface,archivo-black,courier-prime,poppins}
// then, with paint-shop-goods.mjs copied into that folder:
//   node paint-shop-goods.mjs shop_goods.jpg shop_prints.gdshaderinc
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
function rnd(min = 0, max = 1) {
  seed = (seed * 48271) % 2147483647;
  return min + ((max - min) * seed) / 2147483647;
}
const list = (n, f) => Array.from({ length: n }, (_, i) => f(i)).join("");
const safe = (s) => String(s).replaceAll("&", "&amp;").replaceAll("<", "&lt;");

/** Words that shrink to fit `most`, with an optional outline and slant. */
const say = (x, y, words, size, fill, font, more = {}) =>
  `<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" font-family="${font}" text-anchor="${more.at ?? "middle"}"
    ${more.most ? `data-most="${more.most}"` : ""} ${more.gap ? `letter-spacing="${more.gap}"` : ""}
    ${more.rim ? `stroke="${more.rim}" stroke-width="${more.thick ?? 8}" stroke-linejoin="round" paint-order="stroke"` : ""}
    ${more.turn ? `transform="rotate(${more.turn} ${x} ${y})"` : ""}>${safe(words)}</text>`;
const box = (x, y, w, h, fill, r = 0, more = "") =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" ${more}/>`;
const round = (x, y, r, fill, more = "") =>
  `<circle cx="${x}" cy="${y}" r="${r}" fill="${fill}" ${more}/>`;
const oval = (x, y, rx, ry, fill, more = "") =>
  `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="${fill}" ${more}/>`;
const line = (d, stroke, w, more = "") =>
  `<path d="${d}" stroke="${stroke}" stroke-width="${w}" fill="none" stroke-linecap="round" ${more}/>`;
const shape = (d, fill, more = "") => `<path d="${d}" fill="${fill}" ${more}/>`;
let ids = 0;
/** A gradient, top to bottom or from the middle out. */
function blend(kind, ...stops) {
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
const bars = (x, y, w, h) =>
  box(x - 6, y - 5, w + 12, h + 18, "#fff") +
  list(34, (i) => box(x + (i * w) / 34, y, (rnd(0.25, 0.95) * w) / 34, h, "#111")) +
  say(x + w / 2, y + h + 11, "8 901030 " + Math.floor(rnd(100000, 999999)), 11, "#111", "courier");
const small = (x, y, w, rows, fill, size = 7) =>
  list(rows, (i) =>
    box(x, y + i * size * 1.6, w * rnd(0.7, 1), size * 0.55, fill, 1, 'opacity=".75"'),
  );
const star = (x, y, r, n, fill, inner = 0.8) =>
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
const hills = (w, y, h, sky, snow, rock, more = 1) => {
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
const bowl = (x, y, r, dish, broth) => {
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

// The families, in the order tools/goods/form.py knows them: where, cell, how many across, and
// what is on number i. `clear` cells are pictures that repeat to their edge.
const FAMILIES = {
  noodles: { at: [0, 0], cell: [384, 512], many: 8, draw: noodles },
  biscuit: { at: [0, 3072], cell: [512, 224], many: 8, draw: biscuit },
  carton: { at: [0, 512], cell: [384, 512], many: 8, draw: carton },
  jar: { at: [0, 3296], cell: [512, 192], many: 8, draw: jar },
  bottle: { at: [0, 3488], cell: [512, 192], many: 8, draw: bottle },
  medicine: { at: [0, 3680], cell: [256, 192], many: 16, draw: medicine },
  cover: { at: [0, 1536], cell: [256, 384], many: 16, draw: cover },
  spine: { at: [2304, 1024], cell: [64, 512], many: 28, draw: spine },
  map: { at: [3072, 0], cell: [256, 512], many: 4, draw: map },
  screen: { at: [3072, 2304], cell: [256, 384], many: 4, draw: screen },
  handset: { at: [3072, 2688], cell: [256, 384], many: 4, draw: handset },
  cloth: { at: [0, 1920], cell: [384, 384], many: 10, draw: cloth },
  sachet: { at: [0, 3872], cell: [192, 224], many: 8, draw: sachet },
  dial: { at: [1536, 2304], cell: [384, 384], many: 4, draw: dial },
  gear: { at: [0, 2688], cell: [384, 384], many: 8, draw: gear },
  sack: { at: [0, 2304], cell: [384, 384], many: 4, draw: sack },
  soap: { at: [1536, 3872], cell: [320, 224], many: 8, draw: soap },
  price: { at: [3840, 1920], cell: [128, 96], many: 8, across: 2, draw: price },
  coffee: { at: [0, 1024], cell: [384, 512], many: 6, draw: coffee },
  tin: { at: [3072, 512], cell: [256, 512], many: 4, draw: tin },
};

function noodles(i, w, h) {
  const [name, np, a, b, c, taste] = [
    ["HIMALI", "हिमाली", "#e01f1a", "#8e0c12", "#ffd21f", "Chicken Flavour"],
    ["YETI", "यति", "#1268c4", "#0a2f74", "#ffe14a", "Vegetable"],
    ["LALI", "लाली", "#f28a0f", "#c0420a", "#fff3c4", "Masala"],
    ["GORKHA", "गोर्खा", "#12823c", "#07441f", "#ffd21f", "Achari"],
    ["SATHI", "साथी", "#d9156b", "#7d0846", "#ffe66b", "Spicy Chicken"],
    ["CHIYA TIME", "खाजा", "#f6c414", "#e07b00", "#c4161c", "Curry"],
    ["JUNGLI", "जंगली", "#5d1f8a", "#2d0b4d", "#ffb52e", "Hot Pepper"],
    ["HIMALI GOLD", "हिमाली", "#c89222", "#7a4c08", "#fff7d8", "Chicken Pizza"],
  ][i];
  const [g, fill] = blend("down", a, a, b);
  return (
    g +
    box(0, 0, w, h, fill) +
    list(14, (k) =>
      shape(
        `M${w / 2} 330L${w / 2 + 520 * Math.cos((k * Math.PI) / 7)} ${330 + 520 * Math.sin((k * Math.PI) / 7)}L${w / 2 + 520 * Math.cos((k * Math.PI) / 7 + 0.2)} ${330 + 520 * Math.sin((k * Math.PI) / 7 + 0.2)}Z`,
        c,
        'opacity=".16"',
      ),
    ) +
    box(0, 0, w, 26, b) +
    box(0, h - 26, w, 26, b) +
    oval(w / 2, 118, 180, 74, c) +
    oval(w / 2, 114, 172, 66, "#fff") +
    say(w / 2, 142, name, 78, a, "archivo", { most: 300, turn: -4, rim: "#fff", thick: 10 }) +
    say(w / 2, 214, np, 54, "#fff", "baloo", { rim: b, thick: 10, most: 260 }) +
    bowl(w / 2, 340, 142, ["#fff", "#f1f1ee", "#1b1b1b", "#fff"][i % 4], "#e88a1c") +
    star(322, 256, 46, 14, "#fff200") +
    say(322, 253, "FREE", 21, "#c4161c", "archivo") +
    say(322, 272, "मसला", 20, "#c4161c", "mukta") +
    box(24, 446, 210, 34, "#0005", 17) +
    say(129, 471, taste, 25, "#fff", "poppins", { most: 190 }) +
    say(306, 460, "INSTANT NOODLES", 15, "#fff", "poppins", { most: 130 }) +
    say(306, 480, "Net Wt. 75 g", 15, "#fff", "poppins") +
    round(38, 58, 14, "#fff") +
    box(29, 49, 18, 18, "none", 0, 'stroke="#118a2c" stroke-width="3"') +
    round(38, 58, 6, i % 2 ? "#118a2c" : "#a3301c")
  );
}

function biscuit(i, w, h) {
  const [name, sub, a, b, dough] = [
    ["Glucose Plus", "ग्लुकोज", "#ffd21f", "#c4161c", "#d79a4c"],
    ["Digestive", "WHEAT · OATS", "#b5121b", "#f7e3b8", "#b9803e"],
    ["Coconut Crunch", "नरिवल", "#0e8a5f", "#fff", "#e0b56e"],
    ["Choco Cream", "SANDWICH", "#3b1a10", "#f2b134", "#4a2413"],
    ["Marie Sun", "मारी", "#1756a9", "#ffe9a0", "#d9a65c"],
    ["Butter Bake", "बटर", "#f6e7c1", "#a4231a", "#e2b25c"],
    ["Orange Bite", "सुन्तला", "#f07f13", "#fff", "#e7b567"],
    ["Milk Rusk", "टोस्ट", "#c8e4f4", "#143f8a", "#c98d47"],
  ][i];
  const [g, fill] = blend("down", "#fff5", "#fff0", "#0004");
  const light = ["#f6e7c1", "#ffd21f", "#c8e4f4"].includes(a);
  return (
    g +
    box(0, 0, w, h, a) +
    shape(`M0 ${h * 0.72}Q${w * 0.35} ${h * 0.5} ${w} ${h * 0.86}V${h}H0Z`, b, 'opacity=".9"') +
    list(4, (k) => {
      const x = 352 + (k % 2) * 82 + k * 6;
      const y = 74 + (k >> 1) * 78;
      return (
        round(x + 4, y + 6, 46, "#0005") +
        round(x, y, 46, dough) +
        round(x, y, 38, "none", 'stroke="#0003" stroke-width="3" stroke-dasharray="4 5"') +
        list(9, (q) => round(x + 22 * Math.cos(q * 0.7), y + 22 * Math.sin(q * 0.7), 2.6, "#0005"))
      );
    }) +
    say(26, 106, name, 74, light ? b : "#fff", "lobster", {
      at: "start",
      most: 272,
      rim: light ? "#fff" : "#0006",
      thick: 8,
    }) +
    say(30, 150, sub, 32, light ? "#333" : "#ffe9b0", "mukta", { at: "start" }) +
    say(30, 204, "BISCUITS · 100 g e", 18, "#fff", "poppins", {
      at: "start",
      rim: "#0007",
      thick: 3,
    }) +
    box(0, 0, w, h, fill)
  );
}

function carton(i, w, h) {
  const [np, en, a, b, ink, bits] = [
    ["गरम मसला", "GARAM MASALA", "#b3201a", "#ffc93c", "#fff", "#6b3a1a"],
    ["बेसार", "TURMERIC", "#f0a90f", "#7b1a12", "#5a120c", "#d98a0b"],
    ["जीरा", "CUMIN POWDER", "#7a4a1e", "#ffe2a0", "#fff", "#a8793f"],
    ["धनियाँ", "CORIANDER", "#2f7a2f", "#fff1b8", "#fff", "#a6a04a"],
    ["इलाम चिया", "ILAM TEA", "#0c5a44", "#e8c25a", "#fff", "#2c1a10"],
    ["मासु मसला", "MEAT MASALA", "#7d0f1f", "#ff9f1c", "#fff", "#a83218"],
    ["खुर्सानी", "CHILLI POWDER", "#d11a12", "#fff", "#fff", "#c01a0c"],
    ["हरियो चिया", "GREEN TEA", "#cfe3a2", "#1d6a35", "#154a26", "#6c8a34"],
  ][i];
  const [g, fill] = blend("round", "#fff", b);
  return (
    g +
    box(0, 0, w, h, a) +
    box(14, 14, w - 28, h - 28, "none", 6, `stroke="${b}" stroke-width="5"`) +
    list(9, (k) => shape(`M${30 + k * 40.5} 14q20 34 0 40q-20 -6 0 -40`, b)) +
    say(w / 2, 138, np, 78, ink, "rozha", { most: 316, rim: "#0003", thick: 5 }) +
    say(w / 2, 184, en, 38, b === "#fff" ? "#ffd21f" : b, "bebas", { most: 300, gap: 3 }) +
    round(w / 2, 316, 104, fill) +
    round(w / 2, 316, 104, "none", `stroke="${b}" stroke-width="6"`) +
    oval(w / 2, 358, 86, 30, "#e8e8e4") +
    shape(
      `M${w / 2 - 80} 354Q${w / 2 - 30} 270 ${w / 2} 262Q${w / 2 + 34} 272 ${w / 2 + 80} 354Q${w / 2} 378 ${w / 2 - 80} 354Z`,
      bits,
    ) +
    list(90, () => {
      const y = rnd(0, 1);
      return round(
        w / 2 + rnd(-1, 1) * (12 + 62 * y),
        276 + y * 82,
        rnd(1, 3.6),
        rnd() > 0.5 ? "#fff" : "#000",
        'opacity=".22"',
      );
    }) +
    (i === 4 || i === 7
      ? list(6, (k) => shape(`M${w / 2 - 90 + k * 36} 412q16 -30 34 -10q-12 22 -34 10`, "#4e9a3a"))
      : list(6, (k) =>
          shape(
            `M${w / 2 - 92 + k * 34} 402q26 -16 40 12q-26 6 -40 -12`,
            ["#c4161c", "#7a4a1e", "#4e8a2a"][k % 3],
          ),
        )) +
    say(w / 2, 458, "काठमाडौं मसला उद्योग", 23, ink, "mukta") +
    say(w / 2, 484, "Net Weight 100 g · MRP Rs " + (95 + i * 20), 17, ink, "poppins")
  );
}

function jar(i, w, h) {
  const [np, en, a, b, ink] = [
    ["आँपको अचार", "MANGO PICKLE", "#f2a516", "#8c1a10", "#fff"],
    ["लप्सी", "LAPSI CANDY", "#7a3b12", "#ffd34d", "#fff"],
    ["मह", "WILD HONEY", "#fff1c2", "#b86a08", "#5b2c04"],
    ["घिउ", "PURE COW GHEE", "#0f5e9c", "#ffe066", "#fff"],
    ["खुर्सानीको अचार", "CHILLI PICKLE", "#b3151a", "#ffe066", "#fff"],
    ["कफी", "COFFEE", "#2c1710", "#d8a24a", "#fff"],
    ["मिश्री", "ROCK SUGAR", "#f7f3ea", "#c2185b", "#8a1040"],
    ["बदाम", "PEANUT", "#2f7a3a", "#ffe9b0", "#fff"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    box(0, 0, w, 12, b) +
    box(0, h - 12, w, 12, b) +
    list(2, (k) => small(k ? 402 : 18, 34, 92, 11, ink)) +
    oval(w / 2, h / 2, 146, 78, b) +
    oval(w / 2, h / 2, 138, 71, a) +
    say(w / 2, 100, np, 62, ink, "yatra", { most: 236 }) +
    say(w / 2, 136, en, 28, b, "bebas", { most: 210, gap: 2 }) +
    say(w / 2, 158, "HOME MADE · KATHMANDU", 11, ink, "poppins")
  );
}

function bottle(i, w, h) {
  const [name, sub, a, b, ink] = [
    ["Kola Peak", "COLA DRINK 250 ml", "#c4161c", "#fff", "#fff"],
    ["AQUA HIMAL", "प्राकृतिक पानी · 1 L", "#1277c9", "#bfe6ff", "#fff"],
    ["Santra", "ORANGE DRINK", "#f47b10", "#fff200", "#fff"],
    ["Lemo", "LEMON & LIME", "#16964a", "#e6ff3c", "#fff"],
    ["तोरीको तेल", "MUSTARD OIL 1 L", "#f3c614", "#a4161c", "#a4161c"],
    ["Rosa", "SHAMPOO", "#f7d3e2", "#a01e62", "#8a1552"],
    ["SHERPA", "PREMIUM LAGER 650 ml", "#f4ead0", "#8c1a14", "#1d2d50"],
    ["खुर्सानी सस", "CHILLI SAUCE", "#b51212", "#ffd21f", "#fff"],
  ][i];
  const font = /[a-z]/i.test(name[0]) ? (i % 2 ? "archivo" : "lobster") : "baloo";
  return (
    box(0, 0, w, h, a) +
    shape(
      `M0 ${h}Q${w * 0.3} ${h * 0.5} ${w * 0.55} ${h * 0.82}T${w} ${h * 0.62}V${h}Z`,
      b,
      'opacity=".55"',
    ) +
    (i === 1 || i === 6
      ? hills(
          w,
          92,
          70,
          null,
          b === "#bfe6ff" ? "#e9f7ff" : "#c9b78a",
          a === "#1277c9" ? "#5aaee0" : "#8d8466",
        )
      : "") +
    say(w / 2, 112, name, 76, ink, font, {
      most: 280,
      rim: a === "#f4ead0" || a === "#f7d3e2" ? "#fff" : "#0004",
      thick: 8,
      turn: i === 0 ? -5 : 0,
    }) +
    say(w / 2, 152, sub, 26, ink, "mukta", { most: 260 }) +
    small(16, 30, 84, 12, ink) +
    bars(414, 44, 78, 80)
  );
}

function medicine(i, w, h) {
  const [name, sub, a, b] = [
    ["Paramol 500", "10 x 10 TABLETS", "#1463b0", "#f3b51b"],
    ["Cetriz", "ANTI-ALLERGIC", "#c2185b", "#7ed0e8"],
    ["Rehydra ORS", "पुनर्जल", "#f07f13", "#1c8f4a"],
    ["Vitaplex B", "30 CAPSULES", "#d3202a", "#ffcf33"],
    ["Altizide", "MOUNTAIN CARE", "#16407a", "#9fc7ea"],
    ["Ibuwell 400", "10 x 15 TABLETS", "#7a1f8f", "#f29ad0"],
    ["Gastrol", "ANTACID GEL", "#0d8b78", "#f6f0a2"],
    ["Coldex", "DAY & NIGHT", "#1c4fa0", "#e63946"],
    ["Zinkora", "SYRUP 100 ml", "#e8590c", "#ffd8a8"],
    ["Dermora", "SKIN CREAM 15 g", "#2b8a3e", "#b2f2bb"],
    ["Bandex", "STERILE GAUZE", "#0b7285", "#e3fafc"],
    ["Thermo+", "DIGITAL", "#495057", "#74c0fc"],
    ["Calciwin D3", "60 TABLETS", "#5f3dc4", "#ffd43b"],
    ["Eyelube", "EYE DROPS 10 ml", "#1098ad", "#c5f6fa"],
    ["Tusnil", "COUGH SYRUP", "#a61e4d", "#ffe3e3"],
    ["Surgi-Tape", "2.5 cm x 5 m", "#364fc7", "#ff8787"],
  ][i];
  const flip = i % 3;
  return (
    box(0, 0, w, h, "#fbfbf9") +
    (flip === 0
      ? shape(`M0 0H${w}V62Q${w / 2} 100 0 70Z`, a) +
        shape(`M0 70Q${w / 2} 100 ${w} 62V74Q${w / 2} 112 0 82Z`, b)
      : flip === 1
        ? box(0, 0, 58, h, a) + box(58, 0, 10, h, b)
        : box(0, h - 56, w, 56, a) + shape(`M${w} 0V${h - 56}H${w - 96}Z`, b)) +
    say(flip === 1 ? 160 : 128, flip === 0 ? 142 : 88, name, 38, a, "poppins", {
      most: flip === 1 ? 164 : 220,
    }) +
    say(flip === 1 ? 160 : 128, flip === 0 ? 164 : 114, sub, 15, "#444", "mukta") +
    (flip === 0
      ? say(24, 40, "Rx", 28, "#fff", "playfair")
      : small(flip === 1 ? 84 : 16, 136, 90, flip === 1 ? 4 : 0, "#666", 6)) +
    say(210, h - 12, "Mfg. Lic. 18/" + (40 + i), 9, flip === 2 ? "#fff" : "#555", "poppins")
  );
}

const TITLES = [
  ["The Snow Line", "R. Thapa Hale", "#1d3557", "#f1faee", "#e63946"],
  ["हिमालको गीत", "सुमन राई", "#9b2226", "#ffe8b0", "#ee9b00"],
  ["Trekking in the Khumbu", "FIELD GUIDE", "#f4a261", "#1b2a33", "#264653"],
  ["Kathmandu Stories", "A. Shakya", "#5a189a", "#ffe5ec", "#ffb703"],
  ["The Base Camp Diaries", "M. Ellery", "#e9edc9", "#283618", "#bc6c25"],
  ["Birds of the Valley", "NATURE", "#588157", "#f8f9e6", "#dda15e"],
  ["नेपाली शब्दकोश", "DICTIONARY", "#0a3d62", "#fff", "#f6b93b"],
  ["Thin Air Kitchen", "Recipes above 3,000 m", "#d62828", "#fdf0d5", "#fcbf49"],
  ["Yak & Other Poems", "D. Lama", "#faf3dd", "#3d405b", "#81b29a"],
  ["Monsoon Road", "a novel", "#006d77", "#edf6f9", "#ffddd2"],
  ["काठको घर", "कथा सङ्ग्रह", "#6f4518", "#ffedd8", "#d68c45"],
  ["Newar Timber", "ARCHITECTURE", "#2b2d42", "#edf2f4", "#ef8354"],
  ["Learn Nepali", "60 LESSONS", "#ffd60a", "#001d3d", "#d00000"],
  ["The Ice Doctors", "K. Bright", "#caf0f8", "#03045e", "#0077b6"],
  ["Rivers of Nepal", "ATLAS", "#1b4332", "#d8f3dc", "#95d5b2"],
  ["Last Bus to Pokhara", "J. Moreno", "#ff7b00", "#fff", "#7f1d1d"],
];
const FACES = [
  "playfair",
  "yatra",
  "oswald",
  "abril",
  "playfair",
  "abril",
  "mukta",
  "lobster",
  "playfair",
  "abril",
  "rozha",
  "bebas",
  "archivo",
  "oswald",
  "playfair",
  "bebas",
];

/** Break a title over lines of about n letters. */
function wrap(words, n) {
  const out = [""];
  for (const w of words.split(" ")) {
    if ((out.at(-1) + " " + w).trim().length > n && out.at(-1)) out.push("");
    out[out.length - 1] = (out.at(-1) + " " + w).trim();
  }
  return out;
}

function cover(i, w, h) {
  const [title, by, a, ink, b] = TITLES[i];
  const rows = wrap(title, 11);
  const art = [
    () => hills(w, 250, 120, null, "#fff", b, 1.1) + round(190, 120, 26, b),
    () =>
      list(6, (k) =>
        shape(
          `M0 ${230 + k * 26}Q64 ${190 + k * 26} 128 ${230 + k * 26}T256 ${230 + k * 26}V384H0Z`,
          k % 2 ? b : a,
          'opacity=".8"',
        ),
      ),
    () =>
      hills(w, 260, 110, null, "#fdfcf7", b) +
      line("M20 372Q90 330 120 344T236 300", "#e63946", 5, 'stroke-dasharray="10 8"'),
    () =>
      list(5, (k) =>
        shape(
          `M${30 + k * 16} ${370 - k * 38}H${226 - k * 16}L${206 - k * 16} ${340 - k * 38}H${50 + k * 16}Z`,
          b,
        ),
      ) + round(128, 190, 10, b),
    () =>
      list(7, (k) =>
        shape(`M${10 + k * 38} 340l24 -44l24 44Z`, ["#f4a300", "#e63946", "#457b9d"][k % 3]),
      ) + hills(w, 230, 70, null, "#b7b7a4", "#6b705c"),
    () =>
      shape(
        "M60 300q40 -90 110 -60q40 -10 50 10q-20 0 -34 14q-10 60 -80 64l-36 34q-4 -30 -10 -62Z",
        b,
      ) +
      round(176, 254, 5, "#222") +
      line("M20 340Q120 320 240 344", "#3a5a40", 7),
  ][i % 6]();
  const y = i % 2 ? 66 : 74;
  return (
    box(0, 0, w, h, a) +
    art +
    rows.map((r, k) => say(w / 2, y + k * 44, r, 42, ink, FACES[i], { most: 220 })).join("") +
    say(w / 2, i % 4 === 1 ? 362 : y + rows.length * 44 - 8, by, 18, ink, "mukta", {
      most: 200,
      rim: i % 4 === 1 ? a : undefined,
      thick: 6,
    }) +
    box(0, 0, 7, h, "#0003")
  );
}

function spine(i, w, h) {
  const [title, by, a, ink, b] = TITLES[i % 16];
  const [c, d] = i < 16 ? [a, ink] : [b, i % 2 ? "#fff" : "#1b1b1b"];
  const words =
    i < 16
      ? title
      : [
          "ATLAS OF PEAKS",
          "Everest 1953",
          "कथा",
          "Cooking",
          "SHERPA",
          "भूगोल",
          "Verses",
          "Grammar",
          "NEPAL",
          "उपन्यास",
          "Maps",
          "Trails",
        ][i - 16];
  return (
    box(0, 0, w, h, c) +
    (i % 3
      ? box(0, 40, w, 6, d, 0, 'opacity=".7"') + box(0, h - 70, w, 6, d, 0, 'opacity=".7"')
      : box(0, 0, w, 84, b)) +
    `<g transform="translate(${w / 2} ${h / 2 - 8}) rotate(90)">${say(0, 13, words, 38, d, FACES[(i * 5) % 16], { most: 300 })}</g>` +
    `<g transform="translate(${w / 2} ${h - 36})">${round(0, 0, 15, d, 'opacity=".85"')}${shape("M-10 7L-2 -8L3 0L6 -4L11 7Z", c)}</g>` +
    `<g transform="translate(${w / 2} 24) rotate(0)">${say(0, 0, by.split(" ").at(-1).slice(0, 8), 13, i % 3 ? d : "#fff", "mukta", { most: 56 })}</g>`
  );
}

function map(i, w, h) {
  const [np, en, a] = [
    ["सगरमाथा", "EVEREST BASE CAMP", "#c1121f"],
    ["अन्नपूर्ण", "ANNAPURNA CIRCUIT", "#0b6e4f"],
    ["लाङटाङ", "LANGTANG · HELAMBU", "#1d4e89"],
    ["काठमाडौं", "KATHMANDU VALLEY", "#e07a00"],
  ][i];
  return (
    hills(w, 300, 130, "#7fb7dc", "#fbfdff", "#6b7f92", 1.15) +
    box(0, 0, w, 118, a) +
    say(w / 2, 58, np, 48, "#fff", "yatra", { most: 220 }) +
    say(w / 2, 98, en, 28, "#ffe9a0", "bebas", { most: 226, gap: 1 }) +
    box(0, 372, w, 140, "#f4ecd2") +
    list(7, (k) =>
      line(
        `M0 ${386 + k * 17}Q${60 + k * 8} ${366 + k * 14} 128 ${392 + k * 15}T256 ${380 + k * 17}`,
        "#b08a4a",
        1.6,
      ),
    ) +
    line("M12 500Q70 440 120 452T246 392", "#c1121f", 4, 'stroke-dasharray="8 6"') +
    list(5, (k) => round(30 + k * 48, 484 - k * 20 + (k % 2) * 8, 5, "#c1121f")) +
    line("M0 420Q90 470 256 440", "#3d8bc4", 4) +
    box(12, 330, 118, 32, "#fff") +
    say(71, 353, "1 : 50 000", 20, "#111", "poppins")
  );
}

function screen(i, w, h) {
  const [g, fill] = blend(
    "down",
    ...[
      ["#0b2545", "#8da9c4", "#f4a261"],
      ["#240046", "#9d4edd", "#ff9e00"],
      ["#003049", "#2a9d8f", "#e9f5db"],
      ["#111", "#333", "#777"],
    ][i],
  );
  return (
    g +
    (i < 3
      ? box(0, 0, w, h, fill) + hills(w, 230, 90, null, "#ffffffcc", "#4a5d73")
      : box(0, 0, w, h, "#f6f7f9") + box(0, 0, w, 58, "#1277c9")) +
    say(20, 24, "9:41", 17, "#fff", "poppins", { at: "start" }) +
    box(208, 12, 26, 12, "#fff", 3) +
    (i < 3
      ? say(w / 2, 100, "9:41", 66, "#fff", "poppins") +
        say(w / 2, 128, "बुधबार, पुस ८", 20, "#fff", "mukta") +
        list(12, (k) =>
          box(
            24 + (k % 4) * 54,
            232 + Math.floor(k / 4) * 50,
            38,
            38,
            ["#25d366", "#1877f2", "#ff3b30", "#ffcc00", "#fff", "#5856d6", "#ff9500", "#34c759"][
              (k * 3 + i) % 8
            ],
            10,
          ),
        )
      : list(
          6,
          (k) =>
            round(34, 92 + k * 50, 17, ["#e63946", "#2a9d8f", "#f4a261"][k % 3]) +
            box(62, 78 + k * 50, 110, 10, "#333", 4) +
            box(62, 96 + k * 50, 160, 8, "#aaa", 4),
        ))
  );
}

function handset(i, w, h) {
  const [name, a, b] = [
    ["PEAK 9", "#fafafa", "#1d3557"],
    ["Lumo X", "#141414", "#e0b15a"],
    ["YETI Note", "#e4572e", "#fff"],
    ["Sona 5G", "#dfe9f3", "#5a189a"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    box(70, 76, 116, 214, "#111", 16) +
    box(76, 82, 104, 202, b, 12) +
    hills(w, 0, 0, null, "none", "none") +
    shape(
      "M76 250l30 -50l20 24l26 -44l28 60v32a12 12 0 0 1 -12 12h-80a12 12 0 0 1 -12 -12Z",
      "#fff",
      'opacity=".55"',
    ) +
    say(w / 2, 48, name, 40, b, "poppins", { most: 200 }) +
    say(
      w / 2,
      330,
      "Dual SIM · 128 GB",
      20,
      i === 1 ? "#ccc" : i === 2 ? "#fff" : "#333",
      "poppins",
      { most: 200 },
    ) +
    bars(150, 346, 80, 16)
  );
}

/** Threads: red is how light the dye lies (128 as it is), green pale thread, blue gold thread. */
function cloth(i, w, h) {
  const base = "#800000";
  const pale = (o = 1) => `rgba(128,255,0,${o})`;
  const gold = (o = 1) => `rgba(128,0,255,${o})`;
  const dark = "#4a0000";
  const step = (n) => Array.from({ length: n }, (_, k) => k);
  const art = [
    // Dhaka: stepped diamonds in bands
    () =>
      step(4)
        .flatMap((r) =>
          step(4).map((c) => {
            const x = c * 96 + 48;
            const y = r * 96 + 48;
            return step(5)
              .map((k) =>
                box(
                  x - 40 + k * 8,
                  y - 8 - (4 - k) * 0 - k * 8,
                  80 - k * 16,
                  16 + k * 16,
                  k % 2 ? dark : (r + c) % 2 ? pale() : gold(),
                ),
              )
              .join("");
          }),
        )
        .join("") +
      step(4)
        .map((r) => box(0, r * 96 - 3, w, 6, pale()))
        .join(""),
    // Fine stripes
    () =>
      step(12)
        .map((k) => box(k * 32, 0, k % 3 ? 5 : 14, h, k % 3 ? pale(0.9) : dark))
        .join(""),
    // Sari border: running mangoes
    () =>
      box(0, 0, w, h, base) +
      box(0, 236, w, 148, dark) +
      box(0, 236, w, 9, gold()) +
      box(0, 366, w, 10, gold()) +
      step(4)
        .map(
          (k) =>
            shape(`M${k * 96 + 26} 350q-14 -74 40 -92q-8 22 12 40q12 44 -52 52Z`, gold()) +
            round(k * 96 + 50, 326, 9, dark),
        )
        .join("") +
      step(16)
        .map((k) => round(((k * 7) % 16) * 24 + 12, (k % 5) * 46 + 22, 5, gold()))
        .join(""),
    // Checks
    () =>
      step(4)
        .map(
          (k) =>
            box(k * 96, 0, 44, h, dark, 0, 'opacity=".55"') +
            box(0, k * 96, w, 44, dark, 0, 'opacity=".55"') +
            box(k * 96 + 68, 0, 4, h, pale(0.8)) +
            box(0, k * 96 + 68, w, 4, pale(0.8)),
        )
        .join(""),
    // Block-printed flowers
    () =>
      step(5)
        .flatMap((r) =>
          step(4).map((c) => {
            const x = c * 96 + (r % 2 ? 48 : 0) + 24;
            const y = r * 76.8 + 38;
            return (
              step(6)
                .map((k) =>
                  oval(
                    x + 13 * Math.cos(k * 1.047),
                    y + 13 * Math.sin(k * 1.047),
                    10,
                    6,
                    pale(0.95),
                    `transform="rotate(${k * 60} ${x + 13 * Math.cos(k * 1.047)} ${y + 13 * Math.sin(k * 1.047)})"`,
                  ),
                )
                .join("") +
              round(x, y, 6, gold()) +
              line(`M${x} ${y + 18}q14 10 6 26`, dark, 4)
            );
          }),
        )
        .join(""),
    // Pashmina: a soft two-tone twill
    () =>
      step(96)
        .map((k) => line(`M${k * 8 - 384} ${h}L${k * 8} 0`, dark, 2.4, 'opacity=".5"'))
        .join(""),
    // Ikat zigzags
    () =>
      step(6)
        .map((r) =>
          line(
            "M-16 " +
              (r * 64 + 40) +
              step(13)
                .map((k) => `L${k * 32 + 16} ${r * 64 + (k % 2 ? 40 : 8)}`)
                .join(""),
            [pale(), dark, gold(0.9)][r % 3],
            13,
          ),
        )
        .join(""),
    // Brocade medallions
    () =>
      step(2)
        .flatMap((r) =>
          step(2).map((c) => {
            const x = c * 192 + 96;
            const y = r * 192 + 96;
            return (
              round(x, y, 70, "none", `stroke="${gold()}" stroke-width="6"`) +
              step(8)
                .map((k) =>
                  shape(
                    `M${x} ${y}q18 -26 0 -56q-18 30 0 56`,
                    gold(),
                    `transform="rotate(${k * 45} ${x} ${y})"`,
                  ),
                )
                .join("") +
              round(x, y, 9, dark)
            );
          }),
        )
        .join("") +
      step(4)
        .map((k) => star((k % 2) * 192, (k >> 1) * 192, 24, 8, gold(), 0.5))
        .join(""),
    // Tartan wool
    () =>
      step(2)
        .map(
          (k) =>
            box(k * 192 + 20, 0, 60, h, dark, 0, 'opacity=".6"') +
            box(0, k * 192 + 20, w, 60, dark, 0, 'opacity=".6"') +
            box(k * 192 + 120, 0, 10, h, gold(0.7)) +
            box(0, k * 192 + 120, w, 10, gold(0.7)) +
            box(k * 192 + 150, 0, 6, h, pale(0.8)) +
            box(0, k * 192 + 150, w, 6, pale(0.8)),
        )
        .join(""),
    // Woven blanket bands
    () =>
      step(3)
        .map(
          (r) =>
            box(0, r * 128, w, 22, dark) +
            box(0, r * 128 + 30, w, 7, pale()) +
            step(12)
              .map((c) =>
                shape(`M${c * 32} ${r * 128 + 84}l16 -28l16 28l-16 28Z`, c % 2 ? gold() : pale()),
              )
              .join("") +
            box(0, r * 128 + 118, w, 5, gold()),
        )
        .join(""),
  ][i]();
  return box(0, 0, w, h, base) + art;
}

function sachet(i, w, h) {
  const [name, np, a, b] = [
    ["Rosa", "शेम्पू", "#e6397f", "#fff"],
    ["Kesha", "SHAMPOO", "#0b6fc2", "#ffe14a"],
    ["PAAN MIX", "मुखवास", "#0f7a3a", "#ffd21f"],
    ["Titaura", "तितौरा", "#7b1fa2", "#ffcf33"],
    ["Chatpate", "चटपटे", "#e8420c", "#fff200"],
    ["Coffee 3in1", "कफी", "#4a1f10", "#f3c179"],
    ["Bright", "सर्फ", "#1546b8", "#fff"],
    ["Lapsi", "लप्सी", "#c67a09", "#fff3c4"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    star(w / 2, 104, 88, 18, b, 0.86) +
    say(w / 2, 104, name, 44, a, "lobster", { most: 142 }) +
    say(w / 2, 142, np, 32, a, "baloo", { most: 130 }) +
    box(0, 0, w, 16, "#fff8") +
    box(0, h - 16, w, 16, "#fff8") +
    box(12, 180, 74, 24, "#ffef3a", 5) +
    say(49, 199, "Rs " + [5, 5, 2, 10, 10, 10, 5, 2][i], 19, "#c4161c", "archivo") +
    small(104, 180, 70, 2, "#fff")
  );
}

function dial(i, w, h) {
  const c = w / 2;
  const mark = (n, from, to, r, long, wide, ink) =>
    list(n + 1, (k) => {
      const a = from + ((to - from) * k) / n;
      const q = k % 5 ? long * 0.55 : long;
      return line(
        `M${c + r * Math.sin(a)} ${c - r * Math.cos(a)}L${c + (r - q) * Math.sin(a)} ${c - (r - q) * Math.cos(a)}`,
        ink,
        k % 5 ? wide * 0.5 : wide,
      );
    });
  const say_at = (words, a, r, size, ink) =>
    say(c + r * Math.sin(a), c - r * Math.cos(a) + size * 0.35, words, size, ink, "oswald");
  if (i === 3)
    return (
      box(0, 0, w, h, "#fff") +
      mark(60, 0, 6.283, 180, 22, 6, "#111") +
      list(12, (k) => say_at(String(k || 12), k * 0.5236, 134, 38, "#111")) +
      line(`M${c} ${c}L${c - 60} ${c - 52}`, "#111", 11) +
      line(`M${c} ${c}L${c + 18} ${c - 122}`, "#111", 7) +
      round(c, c, 9, "#b3130f")
    );
  const [face, ink, unit, top, name] = [
    ["#fbfbf6", "#111", "kg", 10, "ACHARYA SCALE WORKS"],
    ["#f6f7f7", "#14213d", "bar", 300, "OXYGEN · USE NO OIL"],
    ["#10151c", "#f4f4f4", "L/min", 4, "FLOW"],
  ][i];
  const n = i === 2 ? 8 : 10;
  return (
    box(0, 0, w, h, face) +
    (i === 1
      ? line(
          `M${c + 150 * Math.sin(-2.3)} ${c - 150 * Math.cos(-2.3)}A150 150 0 0 1 ${c + 150 * Math.sin(-1.6)} ${c - 150 * Math.cos(-1.6)}`,
          "#d00000",
          20,
        )
      : "") +
    mark(n * 5, -2.35, 2.35, 178, 34, 7, ink) +
    list(n + 1, (k) =>
      n > 8 && k % 2 && i === 1
        ? ""
        : say_at(String((top * k) / n), -2.35 + (4.7 * k) / n, 116, 32, ink),
    ) +
    say(c, c + 78, unit, 36, ink, "oswald") +
    say(c, c + 136, name, 19, ink, "poppins", { most: 170 })
  );
}

function gear(i, w, h) {
  const peak = (x, y, s, ink) =>
    shape(
      `M${x - 60 * s} ${y + 34 * s}L${x - 12 * s} ${y - 40 * s}L${x + 8 * s} ${y - 12 * s}L${x + 22 * s} ${y - 28 * s}L${x + 60 * s} ${y + 34 * s}Z`,
      ink,
    );
  const [a, ink, name, sub] = [
    ["#111418", "#fff", "KHUMBU", "ALPINE"],
    ["#c1121f", "#fff", "SAGAR", "EXPEDITION 800"],
    ["#0b3d91", "#ffd60a", "SUMMIT O2", "OXYGEN SYSTEMS"],
    ["#f5f1e6", "#1d3557", "STORM SHELL", "WATERPROOF · BREATHABLE"],
    ["#ff7b00", "#111", "NAMCHE", "-20 °C  COMFORT"],
    ["#f7f7f5", "#b3130f", "EN 12277", "TESTED"],
    ["#245c3a", "#f3f0dc", "YAK TRAIL", "MERINO"],
    ["#fdfdfb", "#0b3d91", "O2  4 L · 300 BAR", "MEDICAL GRADE"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    peak(w / 2, 118, 1.7, ink) +
    say(w / 2, 262, name, 74, ink, i % 2 ? "bebas" : "archivo", { most: 330 }) +
    say(w / 2, 306, sub, 26, ink, "poppins", { most: 300, gap: 2 }) +
    box(40, 326, w - 80, 5, ink) +
    small(60, 342, 260, 3, ink, 6)
  );
}

function sack(i, w, h) {
  const [np, en, ink, b] = [
    ["बासमती चामल", "BASMATI RICE", "#b3130f", "#1d6a35"],
    ["मुसुरो दाल", "RED LENTIL", "#1546b8", "#e07a00"],
    ["गहुँको पिठो", "WHEAT FLOUR", "#0c5a44", "#b3130f"],
    ["चिनी", "SUGAR", "#b3130f", "#1546b8"],
  ][i];
  return (
    box(0, 0, w, h, "#ebe6d8") +
    round(w / 2, 176, 120, "none", `stroke="${ink}" stroke-width="9"`) +
    round(w / 2, 176, 104, "none", `stroke="${b}" stroke-width="4"`) +
    list(9, (k) =>
      line(
        `M${w / 2 - 6} 262Q${w / 2 - 70 + k * 15} 200 ${w / 2 - 76 + k * 18} ${120 + Math.abs(k - 4) * 9}`,
        b,
        5,
      ),
    ) +
    say(w / 2, 206, np, 58, ink, "rozha", { most: 320, rim: "#ebe6d8", thick: 12 }) +
    say(w / 2, 334, en, 46, ink, "bebas", { most: 300, gap: 3 }) +
    say(w / 2, 366, "NET 30 KG · NEPAL", 24, b, "oswald")
  );
}

function soap(i, w, h) {
  const [name, sub, a, b, ink] = [
    ["Neem", "HERBAL SOAP", "#2f8a3a", "#fff3a6", "#fff"],
    ["Rosa", "BEAUTY SOAP", "#f29ab8", "#fff", "#8a1040"],
    ["BRIGHT", "DETERGENT BAR", "#1546b8", "#ffe600", "#fff"],
    ["Sagun", "MATCHES · सलाई", "#c4161c", "#ffd21f", "#fff"],
    ["Dhoop", "धुप · INCENSE", "#5a1846", "#f0b84a", "#ffe9b8"],
    ["Fresh", "TOOTHPASTE", "#fff", "#d11a2a", "#0b5fb0"],
    ["Candle", "मैनबत्ती", "#fff7d8", "#e07a00", "#7a2e0e"],
    ["Mishri", "SUGAR CUBES", "#e8f1f8", "#1756a9", "#1756a9"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    shape(`M0 0H${w * 0.34}Q${w * 0.2} ${h * 0.5} ${w * 0.4} ${h}H0Z`, b, 'opacity=".9"') +
    say(w * 0.7, 112, name, 78, ink, i % 2 ? "lobster" : "archivo", { most: 190, at: "middle" }) +
    say(w * 0.7, 152, sub, 25, ink, "mukta", { most: 170 }) +
    say(w * 0.78, 202, "75 g", 20, ink, "poppins") +
    star(50, h / 2, 34, 9, i === 5 ? "#fff" : a, 0.5)
  );
}

function price(i, w, h) {
  return (
    box(0, 0, w, h, ["#fff8d8", "#ffe14a", "#fff", "#ffd9b8"][i % 4]) +
    say(
      w / 2,
      66,
      ["Rs 120", "रु ४५", "Rs 850", "रु २२०", "Rs 60", "रु १५", "Rs 1450", "रु ३६०"][i],
      46,
      i % 2 ? "#c4161c" : "#16325c",
      i % 2 ? "baloo" : "oswald",
      { most: 112, turn: rnd(-4, 4) },
    )
  );
}

function coffee(i, w, h) {
  const [name, sub, a, b] = [
    ["Himalayan Beans", "MEDIUM ROAST · 250 g", "#2a1a12", "#d9a45b"],
    ["Hill Café", "HOUSE BLEND · 250 g", "#e9dcc3", "#6b2d14"],
    ["Ilam Orthodox", "FIRST FLUSH TEA · 100 g", "#17493a", "#e9cf8a"],
    ["Mustang Apple", "DRIED FRUIT · 200 g", "#a32a1c", "#fbe3b4"],
    ["Patan Dhoop", "INCENSE · 50 STICKS", "#6d1a4a", "#f3b85a"],
    ["Lokta", "HANDMADE PAPER NOTEBOOK", "#c9a877", "#3a2012"],
  ][i];
  const [g, fill] = blend("across", "#0005", "#0000", "#fff2", "#0000", "#0004");
  const rows = wrap(name, 10);
  return (
    g +
    box(0, 0, w, h, a) +
    box(52, 118, w - 104, 300, b, 10) +
    box(62, 128, w - 124, 280, a, 6) +
    (i < 2
      ? list(
          3,
          (k) =>
            oval(
              132 + k * 60,
              190 + (k % 2) * 14,
              25,
              33,
              b,
              `transform="rotate(${-20 + k * 20} ${132 + k * 60} 190)"`,
            ) + line(`M${124 + k * 60} 166q14 24 4 48`, a, 5),
        )
      : i === 5
        ? list(8, (k) =>
            shape(`M192 190q22 -34 0 -62q-22 28 0 62`, b, `transform="rotate(${k * 45} 192 190)"`),
          )
        : list(5, (k) =>
            shape(
              `M192 236q-30 -50 0 -98q30 48 0 98`,
              b,
              `transform="rotate(${-56 + k * 28} 192 236)"`,
            ),
          )) +
    rows
      .map((r, k) =>
        say(w / 2, 290 + k * 46, r, 44, b, i % 2 ? "abril" : "playfair", { most: 230 }),
      )
      .join("") +
    say(w / 2, 396, sub, 17, b, "poppins", { most: 220 }) +
    say(w / 2, 470, "काठमाडौं · नेपाल", 28, b, "mukta") +
    box(0, 0, w, h, fill)
  );
}

function tin(i, w, h) {
  const [np, en, a, b] = [
    ["घिउ", "PURE GHEE 1 L", "#f7d23a", "#b3130f"],
    ["तेल", "SUNFLOWER OIL 5 L", "#fff4c8", "#e07a00"],
    ["दूध पाउडर", "MILK POWDER 400 g", "#1b63b5", "#fff"],
    ["बेबी", "TALCUM POWDER", "#f8dbe6", "#c2185b"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    box(0, 0, w, 30, b) +
    box(0, h - 30, w, 30, b) +
    round(w / 2, 336, 92, "#fff") +
    list(12, (k) =>
      oval(
        w / 2 + 62 * Math.cos(k * 0.5236),
        336 + 62 * Math.sin(k * 0.5236),
        26,
        11,
        i % 2 ? "#ffcf33" : "#e9b21c",
        `transform="rotate(${k * 30} ${w / 2 + 62 * Math.cos(k * 0.5236)} ${336 + 62 * Math.sin(k * 0.5236)})"`,
      ),
    ) +
    round(w / 2, 336, 34, b) +
    say(w / 2, 138, np, 92, b, "rozha", { most: 220 }) +
    say(w / 2, 194, en, 30, b, "bebas", { most: 220, gap: 1 }) +
    say(w / 2, 460, "ISO 22000 · NS", 16, b, "poppins")
  );
}

const names = Object.keys(FAMILIES);
const art = names.map((name) => {
  const { at, cell, many, across = many, draw } = FAMILIES[name];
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
    const range = script === "latin" ? "U+0000-00FF,U+2000-206F" : "U+0900-097F,U+200C-200D,U+25CC";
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
await page.screenshot({ path: process.argv[2] ?? "shop_goods.jpg", type: "jpeg", quality: 91 });
await browser.close();

const f = (n) => (n / SIZE).toFixed(8);
const rows = names.map((n) => {
  const { at, cell } = FAMILIES[n];
  return `    vec4(${[...at, ...cell].map(f).join(", ")}) // ${n}`;
});
const counts = names.map(
  (n) => `ivec2(${FAMILIES[n].across ?? FAMILIES[n].many}, ${FAMILIES[n].many})`,
);
writeFileSync(
  process.argv[3] ?? "shop_prints.gdshaderinc",
  `// Written by tools/paint-shop-goods.mjs: where each family of prints lies in textures/shop_goods.jpg.
const vec4 PRINT_CELL[${names.length}] = vec4[](
${rows.map((r, i) => (i < rows.length - 1 ? r.replace(") //", "), //") : r)).join("\n")}
);
const ivec2 PRINT_COUNT[${names.length}] = ivec2[](
    ${counts.join(", ")}
);
const int PRINT_CLOTH = ${names.indexOf("cloth")};

vec4 print_at(sampler2D prints, int family, int number, vec2 uv) {
    vec4 cell = PRINT_CELL[family];
    ivec2 many = PRINT_COUNT[family];
    number = number % many.y;
    // Cloth repeats. Everything else ends at its edge.
    vec2 at = family == PRINT_CLOTH ? .012 + .976 * fract(uv) : clamp(uv, .004, .996);
    vec2 corner = cell.xy + cell.zw * vec2(float(number % many.x), float(number / many.x));
    vec2 dx = dFdx(uv) * cell.zw, dy = dFdy(uv) * cell.zw;
    // Stop before a coarse level mixes the neighbours in.
    float most = min(cell.z, cell.w) * .12;
    dx *= min(1., most / max(length(dx), 1e-7));
    dy *= min(1., most / max(length(dy), 1e-7));
    return textureGrad(prints, corner + at * cell.zw, dx, dy);
}
`,
);
