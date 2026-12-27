// Paints godot/textures/boudha_signs.jpg: the boards round the Boudhanath Stupa, 36 of 1024 x 172 in three columns, read by
// godot/shaders/house.gdshader (Skin.Notice). BoudhaHouses says which hangs where. All names are made up.
// Every Nepali and Tibetan word was looked up in use: docs/kathmandu-boudhanath.md (The boards) has the page for each.
// The lettering is in OFL fonts (godot/fonts/CREDITS.md). In an empty folder outside the repository:
//   npm i playwright @fontsource/{yatra-one,kalam,khand,baloo-2,rozha-one,mukta,teko,laila,oswald,playfair-display,noto-serif-tibetan}
// then, with paint-boudha-signs.mjs copied into that folder:
//   node paint-boudha-signs.mjs boudha_signs.jpg
import { readFileSync } from "node:fs";

import { chromium } from "playwright";

const WIDE = 1024;
const HIGH = 172;
const COLUMNS = 3;
const ROWS = 12;

const FONTS = {
  yatra: ["yatra-one", 400],
  kalam: ["kalam", 700],
  khand: ["khand", 700],
  baloo: ["baloo-2", 800],
  rozha: ["rozha-one", 400],
  mukta: ["mukta", 800],
  teko: ["teko", 700],
  laila: ["laila", 700],
  oswald: ["oswald", 600],
  playfair: ["playfair-display", 800],
  tibetan: ["noto-serif-tibetan", 700],
};
const RANGES = {
  tibetan: "U+0F00-0FDA",
  devanagari: "U+0900-097F,U+200C-200D,U+25CC",
  latin: "U+0000-00FF,U+2000-206F",
};

// Small drawings beside the letters, in a square of 100.
const petal = (turn, fill) => `<path d="M50 78C36 62 36 40 50 22C64 40 64 62 50 78Z" transform="rotate(${turn} 50 78)" fill="${fill}"/>`;
const DRAWN = {
  lotus: (a, b) => [-62, 62, -38, 38, -16, 16, 0].map((t, i) => petal(t, i % 2 ? b : a)).join("") + `<path d="M18 82H82" stroke="${b}" stroke-width="5"/>`,
  lamp: (a, b) => `<path d="M50 12C60 26 60 36 50 42C40 36 40 26 50 12Z" fill="${b}"/><path d="M22 46H78C76 62 66 68 58 69V80H70V88H30V80H42V69C34 68 24 62 22 46Z" fill="${a}"/>`,
  cup: (a, b) => `<path d="M20 42H70V62C70 76 60 82 45 82S20 76 20 62Z" fill="${a}"/><path d="M70 48H80C90 48 90 66 78 68H69" fill="none" stroke="${a}" stroke-width="6"/><path d="M34 34C30 26 40 24 36 14M52 34C48 26 58 24 54 14" fill="none" stroke="${b}" stroke-width="5"/>`,
  book: (a, b) => `<path d="M8 38H92V52H8ZM8 60H92V74H8Z" fill="${a}"/><path d="M8 52H92V60H8ZM30 34V78M70 34V78" fill="${b}" stroke="${b}" stroke-width="6"/>`,
  bowl: (a, b) => `<path d="M12 42H88C86 70 70 84 50 84S14 70 12 42Z" fill="${a}"/><path d="M12 42H88" stroke="${b}" stroke-width="7"/><path d="M60 34L90 12" stroke="${b}" stroke-width="9" stroke-linecap="round"/>`,
  peaks: (a, b) => `<path d="M4 84L34 34L50 58L66 26L96 84Z" fill="${a}"/><path d="M34 34L42 46L34 50L27 46ZM66 26L76 45L66 42L58 46Z" fill="${b}"/>`,
  basket: (a, b) => `<path d="M12 52H88V80H12Z" fill="${a}"/><path d="M12 62H88M12 71H88" stroke="${b}" stroke-width="3"/><path d="M20 52C20 34 34 36 36 44C40 26 60 26 64 44C68 34 80 36 80 52Z" fill="${b}"/>`,
  goat: (a, b) => `<path d="M30 30C16 18 14 40 24 46M70 30C84 18 86 40 76 46" fill="none" stroke="${b}" stroke-width="7"/><path d="M34 30H66L70 48L60 84H40L30 48Z" fill="${a}"/>`,
  leaf: (a, b) => `<path d="M50 90C20 70 20 34 50 10C80 34 80 70 50 90Z" fill="${a}"/><path d="M50 90V26M50 66L34 52M50 66L66 52M50 48L38 38M50 48L62 38" stroke="${b}" stroke-width="4" fill="none"/>`,
  thread: (a, b) => `<path d="M28 14H72V24H64V76H72V86H28V76H36V24H28Z" fill="${b}"/><path d="M34 30H66V70H34Z" fill="${a}"/><path d="M34 38L66 34M34 48L66 44M34 58L66 54M34 68L66 64" stroke="${b}" stroke-width="2"/>`,
  ring: (a, b) => `<circle cx="50" cy="62" r="24" fill="none" stroke="${a}" stroke-width="9"/><path d="M50 10L66 24L50 40L34 24Z" fill="${b}"/>`,
  mask: (a, b) => `<path d="M20 24C34 8 66 8 80 24C84 60 66 90 50 90S16 60 20 24Z" fill="${a}"/><path d="M30 42H44M56 42H70M38 70C46 76 54 76 62 70M50 46V60" stroke="${b}" stroke-width="6" fill="none"/>`,
  brush: (a, b) => `<path d="M86 8L52 50L60 58L94 16Z" fill="${b}"/><path d="M50 52L58 60C52 82 30 88 12 86C26 80 28 58 50 52Z" fill="${a}"/>`,
  pot: (a, b) => `<path d="M36 16H64V26C86 38 84 78 62 88H38C16 78 14 38 36 26Z" fill="${a}"/><path d="M24 48C40 56 60 56 76 48" stroke="${b}" stroke-width="5" fill="none"/>`,
};

// Look, Nepali, Tibetan, the big English line, the small one, board, ink, second colour, font, drawing.
// carved: gilded letters on dark wood. tin: brushed on sheet metal. print: a stretched banner. slat: planks. shop: raised letters.
const BOARDS = [
  ["carved", "थाङ्का चित्रकला", "ཐང་ཀ", "LOTUS BRUSH THANGKAS", "Painted by hand · Certificate given", "#43150f", "#f2cb72", "#b8791f", "yatra", "lotus"],
  ["tin", "मूर्ति भण्डार", "", "HOUSE OF STATUES", "Copper · Bronze · Fire gilding", "#7b1c17", "#f7dc8e", "#e0a23a", "rozha", "lotus"],
  ["print", "पश्मिना घर", "", "SNOW GOAT PASHMINA", "Shawls · Stoles · Blankets", "#f3ead8", "#7a1b2c", "#b98a3e", "playfair", "goat"],
  ["tin", "हस्तकला पसल", "", "SEVEN BOWLS HANDICRAFTS", "Tibetan & Nepali crafts · Export", "#1c4d74", "#fff", "#f3c43c", "mukta", "bowl"],
  ["slat", "अगरबत्ती पसल", "སྤོས།", "JUNIPER HILL INCENSE", "Hand-rolled · Herbs of the high pastures", "#e8dfc6", "#33502c", "#8c5a26", "laila", "leaf"],
  ["print", "क्याफे", "ཁ་ཕེ་ཇ་ཁང་།", "FOUR WINDS ROOFTOP CAFE", "Coffee · Breakfast · Pizza · Third floor", "#14403c", "#fdf6e2", "#f2b53a", "oswald", "cup"],
  ["tin", "गेस्टहाउस", "མགྲོན་ཁང་།", "MORNING BELL GUEST HOUSE", "Quiet rooms · Hot shower", "#f2efe6", "#1d3f7a", "#b5281f", "khand", "peaks"],
  ["carved", "पुस्तक पसल", "དཔེ་ཆ།", "PALM LEAF BOOKS", "Dharma · Himalaya · Maps", "#2a2f1d", "#ecdba4", "#b1913f", "playfair", "book"],
  ["tin", "सुनचाँदी पसल", "", "TURQUOISE & CORAL JEWELLERS", "Gold · Silver · Old beads", "#0d5a5c", "#fff3cf", "#f0b93a", "rozha", "ring"],
  ["print", "मःमः घर", "མོག་མོག", "STEAM BASKET MO:MO", "Thukpa · Thenthuk · Laphing", "#c5241c", "#fff", "#ffd23c", "baloo", "basket"],
  ["slat", "चिया पसल", "ཇ་ཁང་།", "BUTTER TEA HOUSE", "Milk tea · Ginger tea · Bread", "#f0dcae", "#6c2115", "#2f6b52", "kalam", "cup"],
  ["tin", "चाँदीका गहना", "", "SILVER MOON", "Silver rings · Amulets · Repair", "#262b33", "#e9edf0", "#8fb0c4", "teko", "ring"],
  ["carved", "काष्ठकला", "", "SAL TREE WOOD CARVING", "Masks · Windows · Boxes", "#3b2415", "#f0cf93", "#a4662c", "laila", "mask"],
  ["slat", "नेपाली कागज", "", "LOKTA PAPER HOUSE", "Notebooks · Lamps · Prints", "#efe6d0", "#4a3220", "#b4452c", "kalam", "leaf"],
  ["print", "कपडा भण्डार", "", "LOOM & WOOL", "Yak wool · Shawls · Scarves", "#6a2350", "#fff", "#f3c052", "oswald", "thread"],
  ["tin", "सिंगिङ बाउल", "", "SOUND OF BRONZE", "Singing bowls · Try before you buy", "#5a3210", "#ffe2a0", "#e8a13a", "yatra", "bowl"],
  ["print", "आम्ची क्लिनिक", "གསོ་བ་རིག་པ།", "SOWA RIGPA CLINIC", "Amchi on duty 10 to 4", "#eef3ec", "#1f5c3c", "#2d7f9c", "mukta", "leaf"],
  ["tin", "धातुकला", "", "HAMMER & WAX METAL CRAFT", "Statues · Bells · Bowls", "#5e2415", "#f5d28a", "#d68a34", "rozha", "bowl"],
  ["tin", "टेलर्स", "ཕྱུ་པ།", "CHUBA & BAKHU TAILORS", "Ready in two days · Brocade", "#1f2f63", "#fff", "#e9b23c", "khand", "thread"],
  ["carved", "पूजा सामग्री", "དཀར་མེ།", "LAMPS & KHATAS", "Butter lamps · Incense · Bells", "#5b1213", "#f6d27c", "#c1852a", "laila", "lamp"],
  ["print", "भोजनालय", "", "HOT DAL BHAT", "Veg · Non-veg · Sel roti", "#f6c21f", "#8c1713", "#1d6b3b", "baloo", "pot"],
  ["tin", "गहना घर", "", "CORAL BRANCH JEWELLERY", "Beads · Rings · Prayer beads", "#8d1f3a", "#fff0d2", "#f0bb55", "yatra", "ring"],
  ["slat", "कफी तथा बेकरी", "", "WARM OVEN COFFEE & BAKERY", "Bread · Cakes · Espresso", "#4a3324", "#f8ead2", "#d8963c", "kalam", "cup"],
  ["print", "रेस्टुरेन्ट", "", "NINE STEPS RESTAURANT", "Tibetan · Nepali · Indian · Upstairs", "#7d1d1a", "#fff4d8", "#f0b73a", "playfair", "peaks"],
  ["carved", "थाङ्का चित्रकला", "ཐང་ཀ", "SCHOOL OF THANGKA PAINTING", "Watch the painters at work", "#17324a", "#f3d58c", "#c49032", "laila", "brush"],
  ["tin", "नेपाली गलैँचा", "", "HAND-KNOTTED CARPETS", "Wool · Silk · We ship", "#8a2a1c", "#fbe7bd", "#e4b04a", "khand", "thread"],
  ["slat", "हस्तकला घर", "དར་ལྕོག", "FLAGS ON THE WIND", "Prayer flags · Door curtains", "#dfe8ea", "#1d4a86", "#c02a20", "mukta", "peaks"],
  ["tin", "नेपाली हस्तकला", "", "CRAFTS OF THE HILLS", "Felt · Paper · Wood · Bags", "#2f6a3a", "#fff", "#f7d34a", "teko", "leaf"],
  ["print", "डाँडा ट्राभल्स", "", "SNOW PATH TRAVELS", "Buses · Flights · Treks", "#1174b0", "#fff", "#ffdf3e", "oswald", "peaks"],
  ["slat", "माटाका भाँडा", "", "CLAY & WHEEL POTTERY", "Pots · Lamps · Cups", "#d9b48a", "#5a2413", "#87401f", "laila", "pot"],
  ["tin", "होटल", "མགྲོན་ཁང་།", "HOTEL CLOUD LEDGE", "Rooms with a view of the square", "#f7f2e4", "#6c1a1c", "#b88a35", "playfair", "lotus"],
  ["carved", "बौद्धनाथ महाचैत्य", "བྱ་རུང་ཁ་ཤོར།", "BOUDHANATH STUPA", "", "#7a1310", "#f8d877", "#c98f2a", "yatra", "lotus"],
  ["tin", "कपडा पसल", "", "ROBES & BROCADE", "Silk · Cotton · Monastic cloth", "#7c1e1c", "#f7c948", "#f7e7b8", "rozha", "thread"],
  ["print", "फलफूल", "", "FRESH JUICE & LASSI", "Pomegranate · Orange · Apple", "#f28a1e", "#fff", "#2f7d33", "baloo", "leaf"],
  ["tin", "मनी एक्सचेन्ज", "", "MONEY EXCHANGE", "Government licence", "#f8f8f4", "#0c3f8f", "#c2221f", "teko", "ring"],
  ["slat", "चित्रकला", "", "BLUE POPPY GALLERY", "Paintings · Old photographs · Prints", "#eae5da", "#274a7c", "#8f6a35", "playfair", "brush"],
];

const faces = Object.entries(FONTS).flatMap(([name, [family, weight]]) =>
  Object.entries(RANGES)
    .filter(([script]) => (name === "tibetan" ? script === "tibetan" : script !== "tibetan"))
    .filter(([script]) => script !== "devanagari" || !["oswald", "playfair"].includes(name))
    .map(([script, range]) => {
      const file = `node_modules/@fontsource/${family}/files/${family}-${script}-${weight}-normal.woff2`;
      const data = readFileSync(file).toString("base64");
      return `@font-face{font-family:${name};src:url(data:font/woff2;base64,${data});unicode-range:${range}}`;
    }),
);
const safe = (text) => text.replaceAll("&", "&amp;");

const GROUND = {
  carved: (c, s) => `repeating-linear-gradient(1deg,#0000 0 9px,#0002 9px 11px,#fff1 13px,#0000 17px),linear-gradient(${c},color-mix(in srgb,${c} 78%,#000))`,
  tin: (c) => `linear-gradient(${c},color-mix(in srgb,${c} 90%,#000))`,
  print: (c, s, i) => [`linear-gradient(100deg,color-mix(in srgb,${c} 82%,#fff),${c} 40%,color-mix(in srgb,${c} 80%,#000))`, `linear-gradient(${c} 78%,${s} 78%)`, `linear-gradient(97deg,${s} 17%,${c} 17.4%)`][i % 3],
  slat: (c) => `repeating-linear-gradient(#0000 0 41px,#0006 41px 43px),repeating-linear-gradient(.7deg,#0000 0 7px,#0001 7px 8px,#fff1 11px),${c}`,
};
const EDGE = {
  carved: (c, s) => `border:9px solid ${s};box-shadow:inset 0 0 0 4px #0007,inset 0 0 0 7px ${s}99`,
  tin: (c, s, i) => (i % 2 ? `border:6px solid ${s};box-shadow:inset 0 0 0 5px ${c},inset 0 0 0 7px ${s}` : `border-top:9px solid ${s};border-bottom:9px solid ${s}`),
  print: () => ``,
  slat: (c, s) => `border:7px solid color-mix(in srgb,${s} 70%,#2a1a10)`,
};
// Letters cut into wood catch the light on one edge. Brushed ones have a shadow painted beside them.
const RELIEF = {
  carved: () => `text-shadow:0 -2px 0 #fff6,2px 3px 0 #000b`,
  tin: (c, s, i) => (i % 3 ? `text-shadow:3px 3px 0 #0005` : ``),
  print: (c, s, i) => (i % 2 ? `` : `text-shadow:0 3px 6px #0006`),
  slat: () => `opacity:.93`,
};

const boards = BOARDS.map(([look, nepali, tibetan, big, small, board, ink, second, font, drawn], i) => {
  const place = `left:${(i % COLUMNS) * WIDE}px;top:${Math.floor(i / COLUMNS) * HIGH}px`;
  const relief = RELIEF[look](board, second, i);
  const banded = look === "print" && i % 3 === 2;
  const under = look === "print" && i % 3 === 1 ? board : second;
  const drawing = `<svg class="drawn${banded ? " banded" : ""}" viewBox="0 0 100 100">${DRAWN[drawn](banded ? board : ink, banded ? ink : second)}</svg>`;
  const local = ["oswald", "playfair"].includes(font) ? "mukta" : font;
  const line = (text, size, color, face, extra = "") => (text ? `<b class=fit style="font:${size}px/1.12 ${face};color:${color};${extra}">${safe(text)}</b>` : "");
  // The own language first on half of them: Tibetan at the side or over the name, Nepali over the English or under it.
  const side = tibetan && i % 2 === 0;
  const native = `<span class=pair>${tibetan && !side ? `<b style="font:46px/1.25 tibetan;color:${second};${relief}">${tibetan}</b>` : ""}${line(nepali, small ? 46 : 58, look === "carved" ? second : ink, local, relief)}</span>`;
  const middle = `<div class=lines>${native}${line(big, 62, ink, font, relief)}${line(small, 25, under, "mukta", `letter-spacing:1px;font-weight:800`)}</div>`;
  const aside = side ? `<b class=tibetan style="font:${tibetan.length > 9 ? 44 : 58}px/1.3 tibetan;color:${ink};${relief}">${tibetan}</b>` : i % 4 === 1 && !banded ? drawing : "";
  return `<div class=board style="${place};background:${GROUND[look](board, second, i)};${EDGE[look](board, second, i)}${banded ? ";padding-left:204px" : ""}">${drawing}${middle}${aside}</div>`;
});

// What the years leave: sun along the top, dust running down, rust at the nails, dirt in the corners.
const size = `width="${WIDE * COLUMNS}" height="${HIGH * ROWS}"`;
const nails = BOARDS.map(([look], i) =>
  look === "print"
    ? ""
    : [14, WIDE - 14]
        .flatMap((x) => [15, HIGH - 15].map((y) => [(i % COLUMNS) * WIDE + x, Math.floor(i / COLUMNS) * HIGH + y]))
        .map(([x, y], n) => `<circle cx=${x} cy=${y} r=4 fill="#2b1a12"/><rect x=${x - 3} y=${y} width=6 height=${14 + ((i * 7 + n * 5) % 22)} fill="#6a3517" opacity=".35"/>`)
        .join(""),
).join("");
const grime = `<svg class=over ${size}><filter id=n><feTurbulence type=fractalNoise baseFrequency=".034 .004" numOctaves=4 seed=5 />
  <feColorMatrix values="0 0 0 0 .37  0 0 0 0 .30  0 0 0 0 .21  1.9 0 0 0 -.80"/></filter>
  <filter id=m><feTurbulence type=fractalNoise baseFrequency=".013 .02" numOctaves=5 seed=11 /><feColorMatrix values="0 0 0 0 .42  0 0 0 0 .35  0 0 0 0 .26  1.8 0 0 0 -.84"/></filter>
  <rect ${size} filter=url(#n) opacity=.5 /><rect ${size} filter=url(#m) opacity=.42 />${nails}</svg>`;
const sun = BOARDS.map((_, i) => `<div class=sun style="left:${(i % COLUMNS) * WIDE}px;top:${Math.floor(i / COLUMNS) * HIGH}px;opacity:${0.1 + 0.05 * ((i * 5) % 4)}"></div>`).join("");

const style = `${faces.join("")}
  *{box-sizing:border-box;margin:0}
  body{width:${WIDE * COLUMNS}px;height:${HIGH * ROWS}px;background:#7d6e58;position:relative;overflow:hidden}
  .board{position:absolute;width:${WIDE}px;height:${HIGH}px;display:flex;align-items:center;justify-content:center;gap:26px;padding:0 24px;overflow:hidden;white-space:nowrap}
  .lines{display:flex;flex-direction:column;align-items:center;justify-content:center;flex:0 1 auto}
  .pair{display:flex;align-items:center;gap:26px}
  .drawn{width:112px;height:112px;flex:none}
  .banded{position:absolute;left:26px}
  .tibetan{flex:none}
  .over{position:absolute;inset:0;mix-blend-mode:multiply}
  .sun{position:absolute;width:${WIDE}px;height:${HIGH}px;background:linear-gradient(#f4ead6,#f4ead600 62%)}`;

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: WIDE * COLUMNS, height: HIGH * ROWS } });
await page.setContent(`<style>${style}</style>${boards.join("")}${sun}${grime}`);
await page.evaluate(async () => {
  await document.fonts.ready;
  // Shrink each line until the board holds it.
  for (const board of document.querySelectorAll(".board")) {
    const { paddingLeft, paddingRight } = getComputedStyle(board);
    let taken = parseFloat(paddingLeft) + parseFloat(paddingRight);
    for (const other of board.children) if (!other.matches(".lines,.banded")) taken += other.getBoundingClientRect().width + 26;
    for (const line of board.querySelectorAll(".fit")) {
      const beside = line.parentElement.classList.contains("pair") && line.parentElement.children.length > 1 ? line.parentElement.children[0].getBoundingClientRect().width + 26 : 0;
      const most = board.clientWidth - taken - beside - 8;
      for (let k = 0; k < 60 && line.getBoundingClientRect().width > most; k++) line.style.fontSize = `${parseFloat(getComputedStyle(line).fontSize) * 0.96}px`;
    }
    const lines = board.querySelector(".lines");
    for (let k = 0; k < 40 && lines.getBoundingClientRect().height > board.clientHeight - 14; k++)
      for (const line of lines.querySelectorAll("b")) line.style.fontSize = `${parseFloat(getComputedStyle(line).fontSize) * 0.97}px`;
  }
});
await page.screenshot({ path: process.argv[2] ?? "boudha_signs.jpg", type: "jpeg", quality: 91 });
await browser.close();
