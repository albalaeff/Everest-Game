// Paints godot/textures/city_signs.jpg for the newer streets: 48 shop boards of 1024 x 128 in four
// columns, then 32 square hanging signs of 256 in sixteen, read by godot/shaders/house.gdshader. The
// first 32 boards and the hanging signs belong together. All businesses are made up.
// The lettering is in OFL fonts (godot/fonts/CREDITS.md). In an empty folder outside the repository:
//   npm i playwright @fontsource/{yatra-one,kalam,khand,baloo-2,rozha-one,mukta,teko}
// then, with paint-city-signs.mjs copied into that folder:
//   node paint-city-signs.mjs city_signs.jpg
import { readFileSync } from "node:fs";

import { chromium } from "playwright";

const FONTS = {
  yatra: ["yatra-one", 400],
  kalam: ["kalam", 700],
  khand: ["khand", 700],
  baloo: ["baloo-2", 800],
  rozha: ["rozha-one", 400],
  mukta: ["mukta", 800],
  teko: ["teko", 700],
};
const RANGES = {
  devanagari: "U+0900-097F,U+200C-200D,U+25CC",
  latin: "U+0000-00FF,U+2000-206F,U+20A8",
};

// Nepali, English, board, ink, second colour, font, words on the hanging sign.
const BOARDS = [
  ["श्री गणेश किराना पसल", "SHREE GANESH KIRANA PASAL", "#c8201c", "#fff", "#ffdb3a", "mukta", "किराना"],
  ["हिमाल इलेक्ट्रोनिक्स", "HIMAL ELECTRONICS · TV · Fridge", "#123f94", "#fff", "#ffd21f", "khand", "TV"],
  ["सगरमाथा मोबाइल सेन्टर", "SAGARMATHA MOBILE CENTRE", "#f7c600", "#c4161c", "#14306e", "mukta", "MOBILE"],
  ["उज्ज्वल भविष्य एजुकेशन", "UJJWAL FUTURE EDUCATION · Japan · Korea", "#0b57a4", "#fff", "#ff5a36", "mukta", "STUDY ABROAD"],
  ["मनकामना मेडिकल हल", "MANAKAMANA MEDICAL HALL", "#fff", "#0a7a45", "#d11f26", "mukta", "+"],
  ["न्यू लालीगुराँस साडी सेन्टर", "NEW LALIGURANS SAREE CENTRE", "#a3134f", "#fff", "#ffcf4a", "yatra", "SAREE"],
  ["कालिका हार्डवेयर", "KALIKA HARDWARE · Paint · Pipe", "#f3f4ef", "#1b2f6b", "#e3601b", "khand", "PAINTS"],
  ["पोखरेली खाजा घर", "POKHARELI KHAJA GHAR", "#7a1712", "#ffe9b8", "#ffb81f", "baloo", "खाजा"],
  ["गौरी ब्युटी पार्लर", "GAURI BEAUTY PARLOUR", "#f6bcd2", "#8c1150", "#fff", "kalam", "BEAUTY"],
  ["वाग्मती अप्टिक्स", "BAGMATI OPTICS · Eye Test", "#0f3d4c", "#fff", "#7fe0ea", "teko", "OPTICS"],
  ["ॐ शान्ति ज्वेलर्स", "OM SHANTI JEWELLERS", "#5b0a18", "#ffdc8a", "#ffdc8a", "rozha", "GOLD"],
  ["नमस्ते फोटोकपी", "NAMASTE PHOTOCOPY & CYBER", "#19804a", "#fff", "#ffe84a", "mukta", "COPY"],
  ["शुभलक्ष्मी फेन्सी स्टोर", "SHUVA LAXMI FANCY STORE", "#e2601b", "#fff", "#fff0a0", "baloo", "FANCY"],
  ["त्रिवेणी स्टेशनरी", "TRIVENI STATIONERY · Books", "#ffe14a", "#133a86", "#c4161c", "mukta", "BOOKS"],
  ["सिटी डेन्टल क्लिनिक", "CITY DENTAL CLINIC", "#e8f5fb", "#0c5aa0", "#19a0c8", "khand", "DENTAL"],
  ["गोर्खा टायर हाउस", "GORKHA TYRE HOUSE", "#161616", "#ffd200", "#e02020", "teko", "TYRES"],
  ["माउन्ट भ्यू होटल", "HOTEL MOUNT VIEW & LODGE", "#1d4e2f", "#fff", "#f1c34d", "rozha", "HOTEL"],
  ["शेर्पा मनी एक्सचेन्ज", "MONEY EXCHANGE · No Commission", "#fff", "#0c3f8f", "#d3202b", "teko", "MONEY EXCHANGE"],
  ["तुलसी फलफूल", "TULSI FRUIT & JUICE CENTRE", "#f58a1c", "#fff", "#1c7a35", "baloo", "JUICE"],
  ["मिलन फेसन", "MILAN FASHION · Jeans · Kurta", "#111", "#fff", "#ff3d6e", "teko", "FASHION"],
  ["लुम्बिनी सहकारी संस्था", "LUMBINI SAVING & CREDIT CO-OP", "#0f6a3b", "#fff", "#f7d14a", "mukta", "सहकारी"],
  ["संगम फर्निचर", "SANGAM FURNITURE · Sofa · Bed", "#6a3414", "#ffe6bf", "#f0a040", "khand", "SOFA"],
  ["आराम जुत्ता पसल", "AARAM SHOES · Bag · Belt", "#d8232a", "#fff", "#111", "baloo", "SHOES"],
  ["कोरियन भाषा कक्षा", "KOREAN LANGUAGE CLASS · EPS", "#fafafa", "#c4161c", "#123f94", "mukta", "EPS"],
  ["सुनकोशी मासु पसल", "SUNKOSHI FRESH HOUSE", "#fff", "#c1121f", "#2b8a3e", "kalam", "FRESH"],
  ["मार्सल मोटर पार्टस्", "MARSHAL MOTOR PARTS", "#0f2f5e", "#ffd21f", "#ff4d2e", "teko", "PARTS"],
  ["पासाङ कफी", "PASANG COFFEE & BAKERY", "#33211a", "#f7e7cf", "#d9903d", "kalam", "COFFEE"],
  ["डाँफे ट्राभल्स", "DANPHE TRAVELS · Air Ticket", "#0b7fb5", "#fff", "#ffde3d", "khand", "TICKET"],
  ["राम टेलर्स", "RAM TAILORS · Suit · Daura", "#2f2a55", "#fff", "#f4b942", "yatra", "TAILOR"],
  ["सेनेटरी एण्ड टायल्स", "SANITARY & TILES HOUSE", "#dff1fa", "#0c4a86", "#d3202b", "khand", "TILES"],
  ["नयाँ सडक घडी पसल", "WATCH HOUSE · Repair", "#101b3a", "#fff", "#e8b84a", "rozha", "WATCH"],
  ["दिदीको मम", "DIDI KO MO:MO", "#ffd43b", "#c4161c", "#111", "baloo", "मम"],
  ["शिशु निकेतन स्कूल", "SHISHU NIKETAN SCHOOL", "#1a4fa0", "#fff", "#ffd84a", "mukta"],
  ["अन्नपूर्ण भोजनालय", "ANNAPURNA BHOJANALAYA · Dal Bhat", "#f8efe0", "#8a1a12", "#1f6b3a", "yatra"],
  ["कम्प्युटर इन्स्टिच्युट", "COMPUTER INSTITUTE · Tally · Design", "#d3202b", "#fff", "#ffe14d", "khand"],
  ["जनता कपडा भण्डार", "JANATA KAPADA BHANDAR", "#0b6e6e", "#fff", "#ffd98a", "rozha"],
  ["प्लाईवुड तथा सिसा", "PLYWOOD · GLASS · ALUMINIUM", "#eee7d2", "#1f3f1f", "#c4161c", "teko"],
  ["रेडिमेड पसल", "READYMADE · Kids · Ladies", "#ff5d8f", "#fff", "#fff27a", "baloo"],
  ["ग्यास तथा चुलो", "GAS & STOVE", "#f05a1a", "#fff", "#14306e", "khand"],
  ["हस्तकला", "HANDICRAFT · THANGKA · STATUE", "#3a1410", "#f6cf7a", "#d9822b", "yatra"],
  ["पानी टंकी डिलर", "WATER TANK · PIPE · FITTINGS", "#143d8a", "#fff", "#ffd21f", "khand"],
  ["कानूनी सेवा", "LAW FIRM · NOTARY PUBLIC", "#fdfdfb", "#1c1c1c", "#8a1a12", "rozha"],
  ["ब्याट्री तथा इन्भर्टर", "BATTERY · INVERTER · SOLAR", "#1e8f3e", "#fff", "#ffea3a", "teko"],
  ["मःमः तथा चाउमिन", "MO:MO · CHOWMEIN · THUKPA", "#b3141a", "#fff", "#ffc31f", "kalam"],
  ["ड्राई क्लिनर्स", "DRY CLEANERS · 24 HOURS", "#cfeaf6", "#0c3f8f", "#d3202b", "teko"],
  ["सिंगिङ बाउल हाउस", "SINGING BOWL · INCENSE", "#4a1f0c", "#ffdf9c", "#e08a2a", "rozha"],
  ["टेन्ट हाउस", "TENT HOUSE · PARTY · CATERING", "#6b1d8a", "#fff", "#ffe14d", "baloo"],
  ["गाडी वासिङ", "CAR & BIKE WASH", "#ffe600", "#111", "#d3202b", "teko"],
];
const ENGLISH_FIRST = new Set([3, 16, 17, 26, 34, 39, 41, 45]);

const faces = Object.entries(FONTS).flatMap(([name, [family, weight]]) =>
  Object.entries(RANGES).map(([script, range]) => {
    const file = `node_modules/@fontsource/${family}/files/${family}-${script}-${weight}-normal.woff2`;
    const data = readFileSync(file).toString("base64");
    return `@font-face{font-family:${name};src:url(data:font/woff2;base64,${data});unicode-range:${range}}`;
  }),
);
const safe = (text) => text.replaceAll("&", "&amp;");

const boards = BOARDS.map(([nepali, english, board, ink, second, font], i) => {
  const kind = (i * 7) % 6;
  const fill = [
    board,
    `linear-gradient(${board} 70%,${second} 70%)`,
    `linear-gradient(100deg,${second} 13%,${board} 13.3%,${board} 87%,${second} 87.3%)`,
    `radial-gradient(ellipse at 50% 0%,${board},${board} 55%,color-mix(in srgb,${board} 72%,#000))`,
    `linear-gradient(${second} 6%,${board} 6%,${board} 94%,${second} 94%)`,
    board,
  ][kind];
  const [big, small] = ENGLISH_FIRST.has(i) ? [english, nepali] : [nepali, english];
  const badge = kind === 0 || kind === 3 ? `<i style="border-color:${second};background:${ink}22"></i>` : "";
  const under = kind === 1 ? board : second;
  const low = kind === 1 ? `color:${board === "#fff" || board === "#fafafa" ? ink : board}` : `color:${under === ink ? ink : under}`;
  const shadow = i % 3 === 0 ? `text-shadow:3px 3px 0 rgb(0 0 0/.28)` : "";
  return `<div class=board style="left:${(i % 4) * 1024}px;top:${(i >> 2) * 128}px;background:${fill}">${badge}
    <div class=lines><b class=fit style="font:70px/80px ${font};color:${ink};${shadow}">${safe(big)}</b>
    <b class=fit style="font:33px/34px mukta;letter-spacing:1px;${low}">${safe(small)}</b></div>${badge}</div>`;
});

const blades = BOARDS.slice(0, 32).map(([, , board, ink, second, font, word], i) => {
  const words = word.split(" ").map((w) => `<b class=fit style="font:${word === "+" ? 230 : 92}px/.95 ${font};color:${word === "+" ? second : ink}">${w}</b>`);
  const rim = i % 3 === 0 ? `border:12px solid ${second}` : i % 3 === 1 ? `border-bottom:58px solid ${second}` : `border-top:22px solid ${second};border-bottom:22px solid ${second}`;
  return `<div class=blade style="left:${(i % 16) * 256}px;top:${1536 + (i >> 4) * 256}px;background:${board};${rim}">${words.join("")}</div>`;
});

const grime = `<svg><filter id=n><feTurbulence type=fractalNoise baseFrequency=".011 .04" numOctaves=5 seed=9 />
  <feColorMatrix values="0 0 0 0 .36  0 0 0 0 .29  0 0 0 0 .2  1.7 0 0 0 -.76"/></filter>
  <rect width=4096 height=2048 filter=url(#n) opacity=.38 /></svg>`;

const style = `${faces.join("")}
  *{box-sizing:border-box;margin:0}
  body{width:4096px;height:2048px;background:#8a7a62;position:relative;overflow:hidden}
  .board,.blade{position:absolute;display:flex;align-items:center;justify-content:center;overflow:hidden;white-space:nowrap}
  .board{width:1024px;height:128px;gap:24px}
  .lines{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:2px}
  .blade{width:256px;height:256px;flex-direction:column}
  i{width:84px;height:84px;border-radius:50%;border:9px solid;flex:none}
  svg{position:absolute;inset:0;width:4096px;height:2048px;mix-blend-mode:multiply}`;

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 4096, height: 2048 } });
await page.setContent(`<style>${style}</style>${boards.join("")}${blades.join("")}${grime}`);
await page.evaluate(async () => {
  await document.fonts.ready;
  // Shrink each line until it fits its board.
  for (const line of document.querySelectorAll(".fit")) {
    const most = line.closest(".blade") ? 212 : line.closest(".board").querySelector("i") ? 760 : 850;
    for (let k = 0; k < 50 && line.getBoundingClientRect().width > most; k++) line.style.fontSize = `${parseFloat(getComputedStyle(line).fontSize) * 0.95}px`;
  }
});
await page.screenshot({ path: process.argv[2] ?? "city_signs.jpg", type: "jpeg", quality: 90 });
await browser.close();
