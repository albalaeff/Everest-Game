// Paints godot/textures/asan_signs.jpg: 32 shop boards of 1024 x 96 in two columns, then 32 price
// cards of 256 x 128 in eight, read by godot/shaders/asan.gdshader. The shop names are made up.
// The lettering is in OFL fonts (godot/fonts/CREDITS.md). In an empty folder outside the repository:
//   npm i playwright @fontsource/{yatra-one,kalam,khand,baloo-2,rozha-one,mukta}
// then, with paint-asan-signs.mjs copied into that folder:
//   node paint-asan-signs.mjs asan_signs.jpg
import { readFileSync } from "node:fs";

import { chromium } from "playwright";

const FONTS = {
  yatra: ["yatra-one", 400],
  kalam: ["kalam", 700],
  khand: ["khand", 700],
  baloo: ["baloo-2", 800],
  rozha: ["rozha-one", 400],
  mukta: ["mukta", 700],
};
const RANGES = {
  devanagari: "U+0900-097F,U+200C-200D,U+25CC",
  latin: "U+0000-00FF,U+2000-206F,U+20A8",
};

// Nepali, English, board, ink, second ink, font.
const BOARDS = [
  [
    "असन किराना पसल",
    "ASAN KIRANA PASAL · Rice, Dal, Masala",
    "#b3271e",
    "#fff3d8",
    "#ffd34d",
    "yatra",
  ],
  [
    "श्री अन्नपूर्ण मसला भण्डार",
    "Shree Annapurna Masala Bhandar",
    "#f2c12e",
    "#8a1a12",
    "#173d7a",
    "rozha",
  ],
  ["बीउ बिजन भण्डार", "SEEDS · Vegetable & Flower", "#1f6b3a", "#fdf6dd", "#ffe26a", "baloo"],
  [
    "शाक्य धातु पसल",
    "Shakya Metal · Brass · Copper · Bronze",
    "#20396f",
    "#f8e9c2",
    "#f0b23c",
    "khand",
  ],
  [
    "तुलाधर कपडा पसल",
    "Tuladhar Textiles · Sari · Kurta · Suruwal",
    "#fbf3df",
    "#a01e4b",
    "#1d4d8c",
    "yatra",
  ],
  ["पोते तथा चुरा", "POTE & BANGLES", "#c2185b", "#fff", "#ffe14d", "baloo"],
  [
    "पूजा सामग्री भण्डार",
    "Puja Samagri · Dhoop · Batti · Tika",
    "#e0661a",
    "#fff7df",
    "#5e0f12",
    "rozha",
  ],
  ["ताजा म:म:", "MO:MO · Buff · Veg · Chicken", "#fff", "#c4161c", "#111", "baloo"],
  ["चिया पसल", "CHIYA · Milk Tea · Black Tea", "#7b3f1d", "#ffeec8", "#ffc94a", "kalam"],
  ["नेवारी खाजा घर", "Chatamari · Bara · Choila · Aila", "#8c1c13", "#ffefcf", "#f5c044", "yatra"],
  ["मिठाई पसल", "SWEETS · Jeri · Swari · Lakhamari", "#fbe7ef", "#b0124f", "#2b5a36", "rozha"],
  ["कंसाकार ब्रास एण्ड कपर", "KANSAKAR BRASS & COPPER", "#f6e3b0", "#5b2a0d", "#a4231a", "khand"],
  ["इलाम चिया", "ILAM TEA · Leaf · CTC · Green", "#0f5e4a", "#fff", "#ffe07a", "mukta"],
  ["सुकेको माछा", "Dried Fish · Sidra · Jhinge", "#dfeaf0", "#16325c", "#b3271e", "khand"],
  ["पश्मिना र सल", "PASHMINA · SHAWLS · SCARVES", "#4a1d5e", "#fbe9ff", "#f4c95d", "yatra"],
  ["स्टेशनरी तथा पुस्तक", "STATIONERY · BOOKS · COPY", "#1c4fa0", "#fff", "#ffd84a", "mukta"],
  ["भाँडा वर्तन पसल", "KITCHENWARE · Steel · Aluminium", "#e9eef2", "#1b3a6b", "#c4161c", "baloo"],
  ["जडिबुटी भण्डार", "HERBS · JADIBUTI · Dry Fruits", "#2f5b1e", "#fdf3cf", "#f3c13a", "rozha"],
  ["महर्जन तरकारी", "MAHARJAN FRESH VEGETABLES", "#fff6d6", "#1f7a34", "#c4161c", "kalam"],
  ["बिजुली सामान", "ELECTRICAL · Wire · Bulb · Switch", "#ffd21f", "#111", "#b3271e", "khand"],
  ["टोपी पसल", "DHAKA TOPI · Daura Suruwal", "#a01c28", "#fff", "#f7c948", "yatra"],
  ["जुत्ता चप्पल", "SHOES & SLIPPERS", "#16325c", "#fff", "#ff9d2e", "baloo"],
  ["दाल चामल गेडागुडी", "DAL · CHAMAL · GEDAGUDI", "#efe0b9", "#6b2410", "#22603a", "mukta"],
  ["साइकल पसल", "CYCLE REPAIR & PARTS", "#0b7285", "#fff", "#ffe066", "khand"],
  ["सुन चाँदी पसल", "GOLD & SILVER ORNAMENTS", "#6d0f1f", "#ffd98a", "#fff1cc", "rozha"],
  ["फलफूल पसल", "FRUITS · Orange · Apple · Banana", "#fff", "#d9480f", "#2b8a3e", "baloo"],
  ["खुकुरी तथा भाँडाकुँडा", "KHUKURI · TOOLS · HARDWARE", "#343a40", "#f1f3f5", "#ffa94d", "khand"],
  ["औषधि पसल", "PHARMACY", "#fff", "#087f5b", "#c4161c", "mukta"],
  ["ऊन तथा धागो", "WOOL · THREAD · BUTTONS", "#f8d7e3", "#6a1b4d", "#20396f", "kalam"],
  ["टेलर्स", "TAILORS · Blouse · Kurta · Daura", "#263238", "#ffe7ba", "#ff8a65", "yatra"],
  ["घ्यू चाकु पसल", "GHEE · CHAKU · TIL KO LADDU", "#fff0b8", "#7a2e0e", "#a4231a", "rozha"],
  ["प्लास्टिक सामान", "PLASTIC · BUCKETS · MATS", "#e3f6ff", "#0b4f94", "#c2185b", "baloo"],
];
const PRICES = [
  "रु ८०",
  "रु १२० के.जी.",
  "रु ६०/kg",
  "Rs 150",
  "रु ४०",
  "Rs 30",
  "रु २५०",
  "ताजा रु ९०",
  "Rs 200 kg",
  "रु १०",
  "3 for 100",
  "रु ५०",
  "रु ३६० kg",
  "Rs 80/kg",
  "रु १५",
  "मूला रु ४०",
  "आलु ५५",
  "काउली ७०",
  "सुन्तला १५०",
  "केरा १२०",
  "लसुन ३००",
  "अदुवा १८०",
  "गोलभेँडा ९०",
  "रायो साग २५",
  "जीरा ९००",
  "बेसार ४५०",
  "धुप रु २०",
  "माला रु ५०",
  "चिया रु ३०",
  "म:म: रु १२०",
  "चुरा रु ६०",
  "Fix Rate",
];
const CARDS = ["#d8c49a", "#f4f0e2", "#ffe9a0", "#cfae7c", "#fdfdf8", "#e9d4ae"];
const INKS = ["#111", "#b3130f", "#14357d", "#1d1d1d", "#0d5a2c"];

let seed = 77;
/** Seeded, so that a repaint comes out the same. */
function tilt() {
  seed = (Math.imul(seed ^ (seed >>> 15), 2246822519) + 0x9e3779b9) | 0;
  return (((seed >>> 0) / 4294967296) * 6 - 3).toFixed(1);
}

const faces = Object.entries(FONTS).flatMap(([name, [family, weight]]) =>
  Object.entries(RANGES).map(([script, range]) => {
    const file = `node_modules/@fontsource/${family}/files/${family}-${script}-${weight}-normal.woff2`;
    const data = readFileSync(file).toString("base64");
    return `@font-face{font-family:${name};src:url(data:font/woff2;base64,${data});unicode-range:${range}}`;
  }),
);

const boards = BOARDS.map(([nepali, english, board, ink, second, font], i) => {
  const kind = i % 4;
  const fill = kind === 1 ? `linear-gradient(${board},${board} 78%,${second} 78%)` : board;
  const rim =
    kind === 2
      ? `border:7px solid ${second}`
      : kind === 3
        ? `border-bottom:9px double ${second};border-top:9px double ${second}`
        : "";
  const shadow = i % 3 === 0 ? `text-shadow:3px 3px 0 ${second}66` : "";
  const small = font === "rozha" || font === "yatra" ? font : "mukta";
  const dot = `<span style="width:58px;height:58px;border-radius:50%;background:${second};flex:none"></span>`;
  return `<div class=board style="left:${(i % 2) * 1024}px;top:${(i >> 1) * 96}px;background:${fill};${rim}">
    ${kind === 0 ? dot : ""}
    <span class=fit style="font:60px ${font};color:${ink};line-height:1.15;${shadow}">${nepali}</span>
    <span class=fit style="font:${i % 5 === 0 ? 30 : 27}px ${small};color:${kind === 1 ? ink : second};letter-spacing:1px">${english.replaceAll("&", "&amp;")}</span></div>`;
});

const cards = PRICES.map(
  (price, i) =>
    `<div class=card style="left:${(i % 8) * 256}px;top:${1536 + (i >> 3) * 128}px;background:${CARDS[i % 6]}"><span class=fit
      style="font:70px ${i % 3 ? "kalam" : "yatra"};color:${INKS[i % 5]};transform:rotate(${tilt()}deg)">${price}</span></div>`,
);

const grime = `<svg><filter id=n><feTurbulence type=fractalNoise baseFrequency=".013 .05" numOctaves=5 seed=4 />
  <feColorMatrix values="0 0 0 0 .35  0 0 0 0 .27  0 0 0 0 .18  1.7 0 0 0 -.72"/></filter>
  <rect width=2048 height=2048 filter=url(#n) opacity=.62 /></svg>`;

const style = `${faces.join("")}
  *{box-sizing:border-box;margin:0}
  body{width:2048px;height:2048px;background:#8a7a62;position:relative;overflow:hidden}
  .board,.card{position:absolute;display:flex;align-items:center;justify-content:center;white-space:nowrap;overflow:hidden}
  .board{width:1024px;height:96px;gap:26px}
  .card{width:256px;height:128px}
  svg{position:absolute;inset:0;width:2048px;height:2048px;mix-blend-mode:multiply}`;

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 2048, height: 2048 } });
await page.setContent(`<style>${style}</style>${boards.join("")}${cards.join("")}${grime}`);
await page.evaluate(async () => {
  await document.fonts.ready;
  // Shrink each line until it fits its board.
  for (const sign of document.querySelectorAll(".board,.card")) {
    const most = sign.className === "board" ? 960 : 236;
    const width = () =>
      [...sign.children].reduce((sum, c) => sum + c.getBoundingClientRect().width, 0) +
      (sign.children.length - 1) * 26;
    for (let k = 0; k < 40 && width() > most; k++)
      for (const line of sign.querySelectorAll(".fit"))
        line.style.fontSize = `${parseFloat(getComputedStyle(line).fontSize) * 0.95}px`;
  }
});
await page.screenshot({ path: process.argv[2] ?? "asan_signs.jpg", type: "jpeg", quality: 90 });
await browser.close();
