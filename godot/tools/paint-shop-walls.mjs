// Paints godot/textures/shop_walls.jpg, what hangs on the walls of Kathmandu's shops: posters, menu
// and price boards, thangkas, television pictures, shirt prints, tiles, the ends of paint tins and
// shoe boxes. Writes godot/shaders/shop_walls.gdshaderinc, which says where each family lies. The
// firms, dishes' prices and rates are made up. print-kit.mjs says what to install, then:
//   node paint-shop-walls.mjs shop_walls.jpg shop_walls.gdshaderinc
import {
  bars,
  blend,
  bowl,
  box,
  hills,
  line,
  list,
  oval,
  publish,
  rnd,
  round,
  say,
  shape,
  small,
  star,
} from "./print-kit.mjs";

// The families, in the order tools/goods/form.py knows them, after those of shop_goods.jpg.
const FAMILIES = {
  poster: { at: [0, 0], cell: [512, 680], many: 24, across: 8, draw: poster },
  board: { at: [0, 2040], cell: [1024, 512], many: 8, across: 4, draw: board },
  thangka: { at: [0, 3064], cell: [384, 512], many: 6, draw: thangka },
  tv: { at: [2304, 3064], cell: [512, 256], many: 6, across: 3, draw: tv },
  tee: { at: [0, 3576], cell: [256, 256], many: 8, draw: tee },
  tile: { at: [2048, 3576], cell: [256, 256], many: 8, draw: tile },
  paint: { at: [0, 3832], cell: [512, 256], many: 4, draw: paint },
  shoebox: { at: [2048, 3832], cell: [384, 256], many: 5, draw: shoebox },
};

const strip = (w, y, h, fill, np, en, ink) =>
  box(0, y, w, h, fill) +
  say(w / 2, y + h * 0.5, np, h * 0.44, ink, "baloo", { most: w * 0.86 }) +
  say(w / 2, y + h * 0.84, en, h * 0.25, ink, "poppins", { most: w * 0.86 });
const sun = (x, y, r, c) => round(x, y, r * 1.7, c, 'opacity=".25"') + round(x, y, r, c);
const water = (w, y, h, a, b) =>
  box(0, y, w, h, a) +
  list(26, () => {
    const x = rnd(0, w);
    const q = y + rnd(0.05, 0.95) * h;
    return line(`M${x} ${q}h${rnd(20, 120)}`, b, 3, 'opacity=".5"');
  });
const trees = (w, y, n, dark) =>
  list(n, () => {
    const x = rnd(-10, w + 10);
    const h = rnd(40, 110);
    return shape(`M${x} ${y - h}L${x + h * 0.27} ${y + 8}H${x - h * 0.27}Z`, dark);
  });
const stupa = (x, y, s) =>
  shape(
    `M${x - 150 * s} ${y}Q${x - 146 * s} ${y - 118 * s} ${x} ${y - 122 * s}Q${x + 146 * s} ${y - 118 * s} ${x + 150 * s} ${y}Z`,
    "#fbf7ee",
  ) +
  shape(
    `M${x - 150 * s} ${y}Q${x - 146 * s} ${y - 118 * s} ${x} ${y - 122 * s}Q${x - 96 * s} ${y - 90 * s} ${x - 90 * s} ${y}Z`,
    "#d8cfba",
  ) +
  box(x - 38 * s, y - 172 * s, 76 * s, 56 * s, "#e9b72c") +
  list(2, (k) =>
    line(
      `M${x + (k ? 6 : -28) * s} ${y - 146 * s}q${11 * s} ${-9 * s} ${22 * s} 0`,
      "#1c2a55",
      5 * s,
    ),
  ) +
  line(`M${x} ${y - 142 * s}q${-7 * s} ${9 * s} 0 ${13 * s}`, "#b3261c", 3 * s) +
  list(9, (k) =>
    box(
      x - (32 - k * 3) * s,
      y - (182 + k * 9) * s,
      (64 - k * 6) * s,
      7 * s,
      k % 2 ? "#c98a16" : "#f0c23c",
    ),
  ) +
  shape(`M${x - 11 * s} ${y - 262 * s}h${22 * s}l${-11 * s} ${-34 * s}Z`, "#f0c23c") +
  list(18, (k) => {
    const t = (k % 9) / 9 + 0.05;
    const side = k < 9 ? -1 : 1;
    return box(
      x + side * 200 * s * t - 7 * s,
      y - (250 - 230 * t + 40 * Math.sin(t * 3)) * s,
      14 * s,
      15 * s,
      ["#2b6fc4", "#fff", "#d0302a", "#2e9a4a", "#f2c62e"][k % 5],
    );
  });
/** A head and shoulders with hair, for the salons and the studio. */
const head = (x, y, s, hair, style, coat, face = "#c98f63") =>
  (style > 2 ? oval(x, y + 24 * s, 66 * s, 96 * s, hair) : "") +
  shape(
    `M${x - 100 * s} ${y + 170 * s}Q${x - 90 * s} ${y + 98 * s} ${x} ${y + 92 * s}Q${x + 90 * s} ${y + 98 * s} ${x + 100 * s} ${y + 170 * s}Z`,
    coat,
  ) +
  box(x - 21 * s, y + 50 * s, 42 * s, 56 * s, "#a9713f", 14 * s) +
  oval(x, y + 8 * s, 47 * s, 61 * s, face) +
  oval(x + 16 * s, y + 14 * s, 28 * s, 50 * s, "#fff", 'opacity=".09"') +
  list(2, (k) => {
    const e = x + (k ? 18 : -18) * s;
    return (
      oval(e, y + 4 * s, 8.5 * s, 4.6 * s, "#fff") +
      round(e, y + 4 * s, 4.4 * s, "#20130c") +
      line(`M${e - 11 * s} ${y - 8 * s}q${11 * s} ${-7 * s} ${22 * s} 0`, hair, 4.4 * s)
    );
  }) +
  line(`M${x} ${y + 6 * s}q${-6 * s} ${16 * s} ${3 * s} ${17 * s}`, "#8f5b35", 2.6 * s) +
  shape(
    `M${x - 15 * s} ${y + 38 * s}q${15 * s} ${-7 * s} ${30 * s} 0q${-15 * s} ${15 * s} ${-30 * s} 0Z`,
    style > 2 ? "#b3202c" : "#8d4a38",
  ) +
  [
    shape(
      `M${x - 50 * s} ${y + 2 * s}Q${x - 60 * s} ${y - 74 * s} ${x + 6 * s} ${y - 76 * s}Q${x + 60 * s} ${y - 70 * s} ${x + 50 * s} ${y + 2 * s}Q${x + 44 * s} ${y - 34 * s} ${x + 10 * s} ${y - 36 * s}Q${x - 36 * s} ${y - 36 * s} ${x - 50 * s} ${y + 2 * s}Z`,
      hair,
    ),
    shape(
      `M${x - 48 * s} ${y - 12 * s}Q${x - 58 * s} ${y - 96 * s} ${x + 30 * s} ${y - 92 * s}Q${x + 66 * s} ${y - 60 * s} ${x + 47 * s} ${y - 14 * s}Q${x + 34 * s} ${y - 48 * s} ${x - 20 * s} ${y - 42 * s}Z`,
      hair,
    ),
    shape(
      `M${x - 46 * s} ${y - 14 * s}Q${x - 44 * s} ${y - 60 * s} ${x} ${y - 60 * s}Q${x + 44 * s} ${y - 60 * s} ${x + 46 * s} ${y - 14 * s}L${x + 34 * s} ${y - 100 * s}L${x + 10 * s} ${y - 82 * s}L${x - 12 * s} ${y - 104 * s}L${x - 30 * s} ${y - 84 * s}Z`,
      hair,
    ),
    shape(
      `M${x - 54 * s} ${y + 40 * s}Q${x - 66 * s} ${y - 72 * s} ${x} ${y - 74 * s}Q${x + 66 * s} ${y - 72 * s} ${x + 54 * s} ${y + 40 * s}Q${x + 48 * s} ${y - 26 * s} ${x - 6 * s} ${y - 44 * s}Q${x - 44 * s} ${y - 20 * s} ${x - 54 * s} ${y + 40 * s}Z`,
      hair,
    ),
    shape(
      `M${x - 56 * s} ${y + 60 * s}Q${x - 74 * s} ${y - 66 * s} ${x} ${y - 78 * s}Q${x + 74 * s} ${y - 66 * s} ${x + 56 * s} ${y + 60 * s}Q${x + 40 * s} ${y - 24 * s} ${x} ${y - 50 * s}Q${x - 40 * s} ${y - 24 * s} ${x - 56 * s} ${y + 60 * s}Z`,
      hair,
    ) + round(x, y - 36 * s, 6 * s, "#e8b52a"),
  ][style];
const momos = (x, y, r) =>
  oval(x, y + r * 0.2, r * 1.06, r * 0.42, "#0005") +
  oval(x, y, r, r * 0.42, "#e9ebe8") +
  oval(x, y - r * 0.03, r * 0.86, r * 0.33, "#cfd3d0") +
  list(10, (k) => {
    const a = k * 0.628;
    const q = k < 9 ? 0.62 : 0;
    const X = x + Math.cos(a) * r * q;
    const Y = y - r * 0.12 + Math.sin(a) * r * q * 0.36;
    const m = r * 0.2;
    return (
      oval(X, Y, m, m * 0.72, "#f6ead0") +
      list(7, (j) =>
        line(
          `M${X} ${Y - m * 0.62}Q${X + (j - 3) * m * 0.16} ${Y - m * 0.4} ${X + (j - 3) * m * 0.28} ${Y + m * 0.1}`,
          "#cdb487",
          2,
        ),
      )
    );
  }) +
  oval(x + r * 0.05, y - r * 0.05, r * 0.22, r * 0.11, "#c8441a");

function poster(i, w, h) {
  const [sky, dusk] = [
    blend("down", "#2f7fcb", "#bfe4f7"),
    blend("down", "#432a72", "#e8743a", "#f8c65a"),
  ];
  const trip = (np, en, more, art, a = "#0d3f73", b = "#ffd84a") =>
    art +
    strip(w, 0, 132, a, np, en, "#fff") +
    box(0, h - 104, w, 104, a) +
    say(w / 2, h - 58, more, 36, b, "poppins", { most: w - 50 }) +
    say(w / 2, h - 22, "Himal Darshan Travels · Kathmandu", 21, "#fff", "poppins", {
      most: w - 50,
    });
  const study = (country, np, a, b, mark) =>
    box(0, 0, w, h, "#fbfaf6") +
    shape(`M0 0H${w}V250Q${w / 2} 330 0 262Z`, a) +
    say(w / 2, 82, "STUDY IN", 50, "#fff", "poppins") +
    say(w / 2, 172, country, 92, b, "archivo", { most: w - 60 }) +
    say(w / 2, 232, np, 44, "#fff", "mukta") +
    mark +
    list(
      3,
      (k) =>
        round(56, 506 + k * 36, 9, a) +
        say(
          80,
          516 + k * 36,
          ["Free counselling", "Scholarship up to 50 %", "Visa guidance"][k],
          27,
          "#23303c",
          "poppins",
          { at: "start" },
        ),
    ) +
    box(0, h - 62, w, 62, a) +
    say(w / 2, h - 20, "Sagarmatha Education · 3rd floor", 25, "#fff", "poppins", { most: w - 40 });
  const cap = (x, y) =>
    shape(`M${x} ${y - 60}l120 46l-120 46l-120 -46Z`, "#22324a") +
    shape(`M${x - 62} ${y + 10}v44q62 34 124 0v-44l-62 24Z`, "#31486a") +
    line(`M${x + 100} ${y - 10}v66`, "#e8b52a", 6) +
    round(x + 100, y + 62, 11, "#e8b52a");
  const tower = (x, y, c) =>
    shape(
      `M${x - 60} ${y}Q${x - 14} ${y - 70} ${x - 7} ${y - 190}h14Q${x + 14} ${y - 70} ${x + 60} ${y}h-26q-34 -56 -68 0Z`,
      c,
    ) + box(x - 38, y - 72, 76, 9, c);
  switch (i) {
    case 0:
      return trip(
        "सगरमाथा आधार शिविर",
        "EVEREST BASE CAMP",
        "14 DAYS · FROM $ 1,190",
        sky[0] +
          hills(w, 420, 270, sky[1], "#f7fafc", "#5b6f86") +
          trees(w, 590, 34, "#22402f") +
          line(`M40 590Q170 520 260 552T470 470`, "#ffd84a", 6, 'stroke-dasharray="2 16"'),
      );
    case 1:
      return trip(
        "पोखरा",
        "POKHARA · PHEWA LAKE",
        "2 NIGHTS · Rs 8,500",
        sky[0] +
          hills(w, 330, 200, sky[1], "#fff", "#7d8ea6") +
          trees(w, 410, 60, "#2d5b38") +
          water(w, 408, 180, "#2f7ea8", "#cfeaf2") +
          shape("M150 500h190q-30 40 -95 40t-95 -40Z", "#c8342a") +
          shape("M240 498V410l74 84Z", "#f7e0a0"),
        "#0b5563",
        "#ffe27a",
      );
    case 2:
      return trip(
        "चितवन जंगल सफारी",
        "CHITWAN JUNGLE SAFARI",
        "3 DAYS 2 NIGHTS",
        dusk[0] +
          box(0, 0, w, h, dusk[1]) +
          sun(372, 292, 54, "#ffe08a") +
          trees(w, 520, 26, "#1f2b1c") +
          box(0, 508, w, 90, "#33401f") +
          shape(
            "M96 536q-14 -96 60 -118q92 -24 160 8q46 -10 74 26q24 30 14 82l-20 4q-2 -34 -16 -44q-6 28 -14 42v44h-36v-50h-92v50h-38v-56q-20 -14 -26 -40q-22 26 -22 84h-22q-22 -4 -22 -32Z",
            "#4a4a4e",
          ) +
          shape("M368 470l34 -34l-6 40Z", "#efe6cf"),
        "#2f4a1c",
      );
    case 3:
      return trip(
        "मुस्ताङ",
        "UPPER MUSTANG",
        "JEEP TOUR · 9 DAYS",
        sky[0] +
          hills(w, 380, 180, sky[1], "#f4efe6", "#a08872") +
          shape(`M0 420Q120 360 250 420T${w} 390V600H0Z`, "#c58a55") +
          shape(`M0 500Q160 440 300 490T${w} 470V600H0Z`, "#a5653a") +
          list(
            7,
            (k) =>
              box(60 + k * 58, 440 - (k % 3) * 14, 44, 60, k % 2 ? "#f1e6d2" : "#b5463a") +
              box(74 + k * 58, 458 - (k % 3) * 14, 14, 18, "#3a2a20"),
          ),
        "#7a3416",
        "#ffe27a",
      );
    case 4:
      return trip(
        "काठमाडौं दर्शन",
        "KATHMANDU VALLEY TOUR",
        "FULL DAY · Rs 1,800",
        sky[0] +
          box(0, 0, w, h, sky[1]) +
          shape(`M0 470Q140 420 270 462T${w} 440V600H0Z`, "#5b7f5e") +
          stupa(w / 2, 540, 1.32) +
          box(0, 536, w, 60, "#c9b28a"),
        "#8a1f1a",
      );
    case 5:
      return trip(
        "अन्नपूर्ण परिक्रमा",
        "ANNAPURNA CIRCUIT",
        "12 DAYS · GUIDE + PORTER",
        dusk[0] + hills(w, 430, 290, dusk[1], "#ffdcb0", "#7c4a5a") + trees(w, 590, 40, "#2a1f38"),
        "#3a1f57",
      );
    case 6:
      return study("AUSTRALIA", "अस्ट्रेलिया", "#143d7a", "#ffd21f", cap(w / 2, 390));
    case 7:
      return study(
        "JAPAN",
        "जापान",
        "#b3122a",
        "#fff",
        round(w / 2, 392, 84, "#c8102e") +
          shape(`M${w / 2 - 130} 470L${w / 2} 350L${w / 2 + 130} 470Z`, "#3c4d6e") +
          shape(
            `M${w / 2 - 44} 391L${w / 2} 350L${w / 2 + 44} 391l-20 -8l-14 14l-14 -12l-14 12Z`,
            "#fff",
          ),
      );
    case 8:
      return study(
        "KOREA",
        "कोरियन भाषा · EPS",
        "#0c6b57",
        "#ffe27a",
        cap(w / 2 - 90, 390) +
          list(3, (k) => box(340 + k * 34, 440 - k * 34, 26, 40 + k * 34, "#0c6b57", 4)),
      );
    case 9:
      return study(
        "EUROPE",
        "युरोप",
        "#4a2380",
        "#7fe3d0",
        tower(150, 470, "#4a2380") + cap(330, 400),
      );
    case 10:
      return (
        box(0, 0, w, h, "#e9e4da") +
        strip(w, 0, 96, "#1d1d20", "आधुनिक केश शैली", "MEN'S HAIR STYLES", "#f2c640") +
        list(
          9,
          (k) =>
            box(
              12 + (k % 3) * 166,
              108 + Math.floor(k / 3) * 190,
              156,
              180,
              ["#bcd3dc", "#d8c3a4", "#c9ccd2"][k % 3],
              6,
            ) +
            head(
              90 + (k % 3) * 166,
              196 + Math.floor(k / 3) * 190,
              0.76,
              ["#17110d", "#2b1a10", "#0f0f12", "#3a2414"][k % 4],
              (k * 2 + Math.floor(k / 3)) % 3,
              ["#243b5c", "#7a2a2a", "#e8e8e8", "#2c4a3a"][k % 4],
            ),
        )
      );
    case 11:
      return (
        box(0, 0, w, h, "#f6dfe6") +
        strip(w, 0, 96, "#8a1a4e", "शृङ्गार ब्युटी पार्लर", "HAIR · FACIAL · MEHENDI", "#ffe2ee") +
        list(
          4,
          (k) =>
            box(
              16 + (k % 2) * 246,
              110 + Math.floor(k / 2) * 284,
              234,
              272,
              ["#f3b8c9", "#f7e3c4", "#d9cdea", "#c8e2de"][k],
              10,
            ) +
            head(
              133 + (k % 2) * 246,
              240 + Math.floor(k / 2) * 284,
              1.14,
              ["#1a0f0c", "#4a2414", "#120d12", "#6b3417"][k],
              3 + (k % 2),
              ["#b3202c", "#2f6f6a", "#d8a024", "#5a2a7a"][k],
              "#d7a176",
            ),
        )
      );
    case 12: {
      const [g, f] = blend("round", "#c2212f", "#5f0a18");
      return (
        g +
        box(0, 0, w, h, f) +
        head(w / 2, 280, 1.9, "#130c0b", 4, "#c71f2c", "#d9a479") +
        list(26, (k) =>
          round(w / 2 + Math.cos(k * 0.24) * 230, 300 - Math.sin(k * 0.24) * 270, 7, "#f0c23c"),
        ) +
        list(16, (k) =>
          round(150 + k * 14, 470 + 34 * Math.sin((k * Math.PI) / 15), 9, "#f0c23c"),
        ) +
        say(w / 2, 596, "Bridal Makeup", 74, "#ffe08a", "lobster", { most: 440 }) +
        say(w / 2, 646, "बेहुली शृङ्गार · Rs 9,000 देखि", 32, "#fff", "mukta")
      );
    }
    case 13:
      return (
        box(0, 0, w, h, "#fdfdfb") +
        list(8, (k) =>
          say(
            w / 2,
            [150, 262, 350, 420, 478, 526, 566, 598][k],
            [
              "E",
              "F P",
              "T O Z",
              "L P E D",
              "P E C F D",
              "E D F C Z P",
              "F E L O P Z D",
              "D E F P O T E C",
            ][k],
            [150, 104, 76, 58, 44, 34, 26, 20][k],
            "#111",
            "courier",
          ),
        ) +
        box(40, 492, w - 80, 5, "#1a9a3a") +
        box(40, 538, w - 80, 5, "#c8202a") +
        say(w / 2, 656, "आँखा जाँच · FREE EYE TEST", 27, "#1c4f8a", "mukta", { most: 440 })
      );
    case 14:
      return (
        box(0, 0, w, h, "#e2f3f6") +
        strip(w, 0, 110, "#0b7285", "दन्त चिकित्सा", "HEALTHY TEETH, HAPPY SMILE", "#fff") +
        shape(
          "M170 210q-70 10 -62 110q8 60 34 110q14 100 40 104q26 -4 30 -96q6 -34 44 -34t44 34q4 92 30 96q26 -4 40 -104q26 -50 34 -110q8 -100 -62 -110q-40 -4 -86 18q-46 -22 -86 -18Z",
          "#fff",
          'stroke="#9fc4cc" stroke-width="7"',
        ) +
        shape(
          "M150 250q-20 40 -8 90",
          "none",
          'stroke="#d5ecf0" stroke-width="16" stroke-linecap="round"',
        ) +
        list(3, (k) => star(410, 200 + k * 60, 26 - k * 5, 4, "#f2c62e", 0.4)) +
        list(
          4,
          (k) =>
            box(38 + k * 112, 570, 100, 70, "#fff", 10) +
            say(
              88 + k * 112,
              613,
              ["RCT", "Scaling", "Braces", "Implant"][k],
              22,
              "#0b7285",
              "poppins",
              { most: 88 },
            ),
        )
      );
    case 15: {
      const [g, f] = blend("down", "#f3d9c4", "#e4a98c");
      return (
        g +
        box(0, 0, w, h, f) +
        round(330, 300, 190, "#c8432c") +
        head(280, 300, 1.62, "#20120d", 3, "#1f5a5c", "#d29a6e") +
        say(36, 110, "NEW", 110, "#1d1c1c", "bebas", { at: "start" }) +
        say(36, 180, "ARRIVAL", 64, "#1d1c1c", "bebas", { at: "start", gap: 5 }) +
        box(0, 588, w, 92, "#1d1c1c") +
        say(w / 2, 650, "नयाँ फेसन · दशैं अफर 30 %", 40, "#f7d8a0", "mukta", { most: 460 })
      );
    }
    case 16: {
      const [g, f] = blend("down", "#160f3a", "#5a1f9a", "#e0508a");
      return (
        g +
        box(0, 0, w, h, f) +
        list(
          3,
          (k) =>
            `<g transform="translate(${100 + k * 100} ${330 - k * 26}) rotate(${-10 + k * 8})">` +
            box(0, 0, 150, 300, "#0b0b10", 24) +
            box(8, 9, 134, 282, ["#2f8fc4", "#f0a53a", "#58c49a"][k], 18) +
            round(75, 26, 6, "#0b0b10") +
            shape("M8 230l40 -60l30 34l28 -44l36 70v60H8Z", "#fff", 'opacity=".5"') +
            "</g>",
        ) +
        say(w / 2, 120, "PEAK 9 Pro", 88, "#fff", "poppins", { most: 440 }) +
        say(w / 2, 176, "Rs 34,999 · किस्तामा पनि", 38, "#ffd84a", "mukta", { most: 440 })
      );
    }
    case 17:
      return (
        box(0, 0, w, h, "#fff") +
        strip(w, 0, 96, "#d0342a", "इन्द्रेणी पेन्ट", "SHADE CARD", "#fff") +
        list(70, (k) => {
          const c = k % 7;
          const r = Math.floor(k / 7);
          return box(
            14 + c * 70,
            108 + r * 56,
            64,
            50,
            `hsl(${(r * 36 + c * 4) % 360} ${30 + c * 8}% ${84 - c * 8}%)`,
            3,
          );
        })
      );
    case 18: {
      const [g, f] = blend("down", "#f6b13c", "#d8521f");
      return (
        g +
        box(0, 0, w, h, "#fffdf5") +
        box(0, 0, w, 330, f) +
        stupa(w / 2, 326, 1.02) +
        box(0, 330, w, 54, "#a3201c") +
        say(w / 2, 371, "पुस २०८३", 42, "#fff", "mukta") +
        list(7, (k) =>
          say(
            48 + k * 69,
            420,
            ["आ", "सो", "मं", "बु", "बि", "शु", "श"][k],
            26,
            k === 6 ? "#c8202a" : "#444",
            "mukta",
          ),
        ) +
        list(30, (k) =>
          say(
            48 + ((k + 3) % 7) * 69,
            466 + Math.floor((k + 3) / 7) * 47,
            ["", "१", "२", "३"][Math.floor((k + 1) / 10)] + "०१२३४५६७८९"[(k + 1) % 10],
            34,
            (k + 3) % 7 === 6 ? "#c8202a" : "#222",
            "mukta",
          ),
        )
      );
    }
    case 19:
      return (
        box(0, 0, w, h, "#ffdd1f") +
        star(w / 2, 300, 300, 18, "#d81f26", 0.86) +
        say(w / 2, 280, "SALE", 190, "#fff", "archivo", { most: 400 }) +
        say(w / 2, 400, "50% OFF", 92, "#ffdd1f", "archivo", { most: 360 }) +
        box(0, 582, w, 98, "#d81f26") +
        say(w / 2, 650, "महा छुट", 66, "#fff", "baloo")
      );
    case 20:
      return (
        box(0, 0, w, h, "#7a1210") +
        list(16, (k) =>
          shape(
            `M256 330L${256 + 700 * Math.cos(k * 0.393)} ${330 + 700 * Math.sin(k * 0.393)}L${256 + 700 * Math.cos(k * 0.393 + 0.18)} ${330 + 700 * Math.sin(k * 0.393 + 0.18)}Z`,
            "#a01c16",
          ),
        ) +
        momos(w / 2, 370, 214) +
        say(w / 2, 160, "मम:", 150, "#ffd84a", "baloo") +
        say(w / 2, 590, "Rs 150", 96, "#fff", "archivo") +
        say(w / 2, 646, "बफ · कुखुरा · भेज", 40, "#ffd84a", "mukta")
      );
    case 21:
      return (
        box(0, 0, w, h, "#2a1a12") +
        round(w / 2, 330, 190, "#f1e7d6") +
        round(w / 2, 330, 160, "#5a321a") +
        round(w / 2, 330, 150, "#a86a38") +
        shape("M256 440q-120 -84 -96 -150q26 -56 96 0q70 -56 96 0q24 66 -96 150Z", "#f3dfbe") +
        shape("M256 400q-70 -56 -58 -92q18 -34 58 6q40 -40 58 -6q12 36 -58 92Z", "#a86a38") +
        say(w / 2, 108, "Good coffee", 82, "#f1d9a8", "lobster", { most: 430 }) +
        say(w / 2, 600, "ORGANIC · NEPAL GROWN", 34, "#f1d9a8", "bebas", { gap: 3 }) +
        say(w / 2, 644, "हिमाली कफी", 38, "#f1e7d6", "mukta")
      );
    case 22:
      return (
        box(0, 0, w, h, "#fff8da") +
        strip(w, 0, 104, "#1b4f9c", "भर्ना खुल्यो", "ADMISSION OPEN", "#fff") +
        list(
          7,
          (k) =>
            box(24, 124 + k * 66, w - 48, 58, k % 2 ? "#fff" : "#dce8f8", 6) +
            say(
              42,
              163 + k * 66,
              [
                "Computer Basic",
                "Tally + Excel",
                "Graphic Design",
                "Web Design",
                "IELTS / PTE",
                "Korean EPS",
                "Loksewa तयारी",
              ][k],
              30,
              "#1b2f52",
              "poppins",
              { at: "start", most: 270 },
            ) +
            say(
              470,
              163 + k * 66,
              ["6-7 AM", "7-8 AM", "8-9 AM", "1-2 PM", "2-4 PM", "4-6 PM", "6-7 AM"][k],
              25,
              "#b3202a",
              "poppins",
              { at: "end" },
            ),
        ) +
        say(w / 2, 642, "Limited seats · सम्पर्क गर्नुहोस्", 30, "#b3202a", "mukta")
      );
    default:
      return (
        box(0, 0, w, h, "#0f7a4a") +
        sun(110, 120, 56, "#ffd84a") +
        `<g transform="translate(110 190) skewX(-10)">` +
        box(0, 0, 330, 210, "#dfe5ea", 4) +
        list(24, (k) => box(8 + (k % 6) * 53, 8 + Math.floor(k / 6) * 49.5, 49, 45, "#15305e")) +
        "</g>" +
        box(60, 440, 180, 110, "#1b1c20", 8) +
        box(60, 440, 180, 28, "#d0302a", 6) +
        say(150, 516, "150 Ah", 40, "#fff", "archivo") +
        box(280, 430, 170, 120, "#e9ecee", 10) +
        round(330, 480, 22, "#0f7a4a") +
        small(368, 462, 60, 4, "#445") +
        say(w / 2, 616, "SURYA SOLAR", 62, "#fff", "archivo", { most: 440 }) +
        say(w / 2, 660, "लोडसेडिङबाट मुक्ति", 34, "#ffd84a", "mukta")
      );
  }
}

function board(i, w, h) {
  const rows = (items, x, y, dy, size, ink, money, wide) =>
    items
      .map(
        ([a, b], k) =>
          say(x, y + k * dy, a, size, ink, "mukta", { at: "start", most: wide - 150 }) +
          line(
            `M${x + wide * 0.62} ${y + k * dy - 6}h${wide * 0.14}`,
            ink,
            2,
            'stroke-dasharray="2 8" opacity=".6"',
          ) +
          say(x + wide, y + k * dy, b, size, money, "poppins", { at: "end" }),
      )
      .join("");
  switch (i) {
    case 0:
      return (
        box(0, 0, w, h, "#c4161c") +
        box(0, 0, w, 104, "#ffd21f") +
        say(w / 2, 76, "मम: घर · MOMO MENU", 66, "#a01016", "baloo", { most: 900 }) +
        momos(806, 330, 170) +
        rows(
          [
            ["बफ मम: Buff Momo", "150"],
            ["चिकेन मम: Chicken", "180"],
            ["भेज मम: Veg", "120"],
            ["सी मम: C-Momo", "220"],
            ["झोल मम: Jhol", "200"],
            ["फ्राइ मम: Fry", "190"],
            ["चाउमिन Chowmein", "140"],
          ],
          40,
          160,
          52,
          34,
          "#fff",
          "#ffd21f",
          540,
        )
      );
    case 1:
      return (
        box(0, 0, w, h, "#20262a") +
        box(10, 10, w - 20, h - 20, "none", 0, 'stroke="#8a6238" stroke-width="20"') +
        say(w / 2, 94, "Coffee & Bakery", 66, "#f4ecd8", "lobster") +
        rows(
          [
            ["Espresso", "120"],
            ["Americano", "150"],
            ["Cappuccino", "220"],
            ["Flat White", "230"],
            ["Mocha", "260"],
            ["Masala Tea", "60"],
          ],
          60,
          162,
          54,
          36,
          "#f4ecd8",
          "#f2c46a",
          410,
        ) +
        rows(
          [
            ["Croissant", "160"],
            ["Brownie", "180"],
            ["Carrot cake", "250"],
            ["Cinnamon roll", "190"],
            ["Yak cheese toast", "320"],
            ["Apple pie", "280"],
          ],
          540,
          162,
          54,
          36,
          "#f4ecd8",
          "#f2c46a",
          410,
        )
      );
    case 2:
      return (
        box(0, 0, w, h, "#0f5a36") +
        box(0, 0, w, 96, "#fff4cf") +
        say(w / 2, 72, "खाजा तथा भोजनालय", 66, "#0f5a36", "baloo") +
        rows(
          [
            ["दाल भात सेट", "220"],
            ["मासु भात", "320"],
            ["थकाली खाना", "380"],
            ["समोसा तरकारी", "60"],
            ["चाउचाउ सुप", "80"],
            ["पुरी तरकारी", "90"],
          ],
          50,
          160,
          58,
          38,
          "#fff",
          "#ffe27a",
          420,
        ) +
        rows(
          [
            ["सेकुवा", "250"],
            ["चिउरा सेट", "160"],
            ["आलु दम", "70"],
            ["अण्डा रोल", "110"],
            ["दुध चिया", "30"],
            ["लस्सी", "80"],
          ],
          550,
          160,
          58,
          38,
          "#fff",
          "#ffe27a",
          420,
        )
      );
    case 3:
      return (
        box(0, 0, w, h, "#0a0d10") +
        box(0, 0, w, 84, "#0d4f9c") +
        say(w / 2, 62, "FOREIGN EXCHANGE RATES · विदेशी मुद्रा", 46, "#fff", "mukta") +
        ["USD", "EUR", "GBP", "INR", "AUD", "JPY", "CNY", "KRW"]
          .map((c, k) => {
            const y = 160 + k * 46;
            const x = 40;
            return (
              say(x, y, c, 42, "#fff", "poppins", { at: "start" }) +
              say(
                x + 190,
                y,
                [
                  "US Dollar",
                  "Euro",
                  "Pound",
                  "Indian Rupee",
                  "Australian D.",
                  "Yen (10)",
                  "Yuan",
                  "Won (100)",
                ][k],
                28,
                "#9fb4c8",
                "poppins",
                { at: "start" },
              ) +
              say(
                720,
                y,
                ["133.10", "144.20", "168.90", "1.60", "87.45", "8.92", "18.30", "9.61"][k],
                42,
                "#ff5a3c",
                "courier",
                { at: "end" },
              ) +
              say(
                970,
                y,
                ["133.70", "144.85", "169.66", "1.60", "87.84", "8.96", "18.38", "9.65"][k],
                42,
                "#4be07a",
                "courier",
                { at: "end" },
              )
            );
          })
          .join("") +
        say(700, 114, "BUY", 26, "#ff5a3c", "poppins", { at: "end" }) +
        say(960, 114, "SELL", 26, "#4be07a", "poppins", { at: "end" })
      );
    case 4:
      return (
        box(0, 0, w, h, "#f3efe4") +
        box(0, 0, 210, h, "#b3202a") +
        list(12, (k) =>
          shape(
            `M0 ${k * 90 - 300}L210 ${k * 90 - 420}v44L0 ${k * 90 - 256}Z`,
            k % 2 ? "#fff" : "#1f4f9c",
          ),
        ) +
        say(620, 88, "मूल्य सूची · PRICE LIST", 58, "#b3202a", "baloo", { most: 760 }) +
        rows(
          [
            ["कपाल काट्ने Hair cut", "150"],
            ["दाह्री Shaving", "80"],
            ["कपाल रंग Hair colour", "400"],
            ["फेसियल Facial", "600"],
            ["हेड मसाज Head massage", "250"],
            ["बच्चा Children", "120"],
          ],
          260,
          160,
          58,
          36,
          "#24262c",
          "#b3202a",
          710,
        )
      );
    case 5:
      return (
        box(0, 0, w, h, "#fbd21c") +
        say(w / 2, 92, "PHOTOCOPY · PRINT · SCAN", 72, "#14181f", "archivo", { most: 940 }) +
        rows(
          [
            ["Photocopy A4", "3"],
            ["Colour print", "20"],
            ["Lamination", "40"],
            ["Passport photo 8 pcs", "150"],
            ["Online form भर्ने", "100"],
          ],
          50,
          176,
          66,
          40,
          "#14181f",
          "#b3202a",
          560,
        ) +
        box(690, 140, 290, 320, "#fff", 8) +
        list(8, (k) => box(720, 176 + k * 34, 220 * rnd(0.5, 1), 13, "#aab")) +
        say(835, 440, "A4", 64, "#1f4f9c", "archivo")
      );
    case 6:
      return (
        box(0, 0, w, h, "#0b4f7a") +
        box(0, 0, w, 92, "#f28a0f") +
        say(w / 2, 68, "बस टिकट · BUS & AIR TICKETS", 58, "#fff", "mukta") +
        rows(
          [
            ["Pokhara पोखरा", "07:00"],
            ["Chitwan चितवन", "07:30"],
            ["Lumbini लुम्बिनी", "06:30"],
            ["Jiri जिरी", "05:45"],
            ["Syabrubesi", "07:15"],
            ["Birgunj वीरगञ्ज", "20:00"],
          ],
          50,
          158,
          58,
          38,
          "#fff",
          "#ffe27a",
          440,
        ) +
        shape(
          "M560 330q210 -60 330 -150q50 -34 66 -10q8 24 -44 56l-110 66l60 130l-38 18l-92 -108l-90 50l4 52l-24 8l-24 -66l-52 -40l18 -16Z",
          "#fff",
        )
      );
    default:
      return (
        box(0, 0, w, h, "#5a0f1c") +
        box(14, 14, w - 28, h - 28, "none", 8, 'stroke="#e2b34a" stroke-width="6"') +
        say(w / 2, 102, "आजको सुन चाँदीको भाउ", 64, "#ffe08a", "rozha", { most: 900 }) +
        say(w / 2, 152, "TODAY'S RATE PER TOLA", 32, "#e2b34a", "poppins", { gap: 4 }) +
        rows(
          [
            ["छापावाल सुन Fine gold", "1,71,300"],
            ["तेजाबी सुन 22 K", "1,70,500"],
            ["चाँदी Silver", "2,035"],
          ],
          90,
          250,
          92,
          58,
          "#fff",
          "#ffd84a",
          840,
        )
      );
  }
}

/** A scroll painting: a deity on a lotus in a ring of flame, or a mandala, in its border. */
function thangka(i, w, h) {
  const [ground, ring, body, robe, sky] = [
    ["#17304f", "#c8442a", "#e0b05a", "#a3231f", "#2f5a7a"],
    ["#5a1016", "#e09a2c", "#3c8a5a", "#d8b24a", "#7a1c20"],
    ["#0f3a34", "#d8a83a", "#f0e6d2", "#c8432c", "#1f5a50"],
    ["#1b1b1f", "#d8a83a", "#d8a83a", "#d8a83a", "#26262c"],
    ["#7a2a14", "#2f5f9c", "#4a7fc0", "#d8892c", "#a3421c"],
    ["#20164a", "#e0b04a", "#f3ead2", "#a01c4a", "#3a2a6e"],
  ][i];
  const X = w / 2;
  const [g, f] = blend("down", sky, ground);
  const petals = (r, n, c, d = "#fff3") =>
    list(
      n,
      (k) =>
        `<g transform="rotate(${(k * 360) / n} ${X} 256)">` +
        shape(
          `M${X - (r * 2.6) / n} ${256 - r}Q${X} ${256 - r * 1.32} ${X + (r * 2.6) / n} ${256 - r}Z`,
          c,
          `stroke="${d}" stroke-width="1.5"`,
        ) +
        "</g>",
    );
  const middle =
    i % 2
      ? petals(158, 28, ring) +
        round(X, 256, 158, ground, `stroke="${body}" stroke-width="5"`) +
        box(X - 104, 152, 208, 208, robe, 0, `stroke="${body}" stroke-width="5"`) +
        list(
          4,
          (k) =>
            `<g transform="rotate(${k * 90} ${X} 256)">` +
            shape(
              `M${X - 104} 152L${X} 256L${X + 104} 152Z`,
              ["#c8302a", "#2f6fb0", "#e8c23a", "#2f8a4a"][k],
              'opacity=".85"',
            ) +
            box(X - 26, 128, 52, 26, body) +
            box(X - 14, 134, 28, 26, ground) +
            "</g>",
        ) +
        round(X, 256, 74, ground, `stroke="${body}" stroke-width="4"`) +
        petals(48, 12, robe, body) +
        round(X, 256, 42, body) +
        petals(24, 8, ring, body) +
        round(X, 256, 16, robe)
      : list(30, (k) =>
          shape(
            `M${X + 134 * Math.cos(k * 0.2094)} ${244 + 160 * Math.sin(k * 0.2094)}l${26 * Math.cos(k * 0.2094 - 0.5)} ${26 * Math.sin(k * 0.2094 - 0.5)}l${20 * Math.cos(k * 0.2094 + 2.3)} ${20 * Math.sin(k * 0.2094 + 2.3)}Z`,
            ring,
          ),
        ) +
        oval(X, 244, 132, 158, ground, `stroke="${ring}" stroke-width="7"`) +
        round(X, 158, 52, "#2f8a6a", `stroke="${body}" stroke-width="4"`) +
        list(9, (k) =>
          oval(
            X - 88 + k * 22,
            362,
            15,
            22,
            k % 2 ? "#e88aa0" : "#f6d2d8",
            'stroke="#8a2a4a" stroke-width="2"',
          ),
        ) +
        shape(
          `M${X - 92} 350Q${X - 84} 306 ${X - 34} 300L${X - 44} 226Q${X} 196 ${X + 44} 226L${X + 34} 300Q${X + 84} 306 ${X + 92} 350Z`,
          body,
        ) +
        shape(`M${X - 92} 350Q${X - 60} 318 ${X} 326Q${X + 60} 318 ${X + 92} 350Z`, robe) +
        shape(`M${X - 44} 226Q${X - 10} 250 ${X + 34} 300L${X - 34} 300Z`, robe) +
        line(`M${X + 42} 232Q${X + 78} 272 ${X + 16} 306`, body, 17) +
        line(`M${X - 42} 232Q${X - 76} 270 ${X - 60} 326`, body, 17) +
        oval(X, 168, 25, 31, body) +
        shape(
          `M${X - 26} 156Q${X - 22} 124 ${X} 122Q${X + 22} 124 ${X + 26} 156Q${X} 142 ${X - 26} 156Z`,
          "#1c1a2a",
        ) +
        shape(`M${X - 28} 146l8 -26l10 16l10 -26l10 26l10 -16l8 26Z`, "#f0c23c") +
        line(`M${X - 13} 168h8M${X + 5} 168h8M${X - 6} 183q6 4 12 0`, "#4a1a14", 2.4) +
        list(8, (k) =>
          round(X - 28 + k * 8, 212 + 9 * Math.sin((k * Math.PI) / 7), 3.6, "#f0c23c"),
        );
  return (
    g +
    box(0, 0, w, h, "#7a1c2a") +
    list(60, (k) => star(16 + (k % 8) * 50, 20 + Math.floor(k / 8) * 64, 9, 6, "#d8a83a", 0.45)) +
    box(26, 32, w - 52, h - 72, "#d8b04a") +
    box(34, 40, w - 68, h - 88, "#23408a") +
    box(42, 48, w - 84, h - 104, f) +
    list(7, (k) => oval(66 + k * 42, 74 + (k % 2) * 10, 26, 9, "#fff", 'opacity=".5"')) +
    middle +
    shape(
      `M42 ${h - 56}V${h - 100}Q100 ${h - 130} 150 ${h - 98}T260 ${h - 104}T${w - 42} ${h - 112}V${h - 56}Z`,
      i % 2 ? ground : "#2f7a4a",
    ) +
    list(5, (k) => round(74 + k * 58, h - 76, 9, ["#e8c23a", "#c8302a", "#fff"][k % 3]))
  );
}

function tv(i, w, h) {
  const [g, f] = blend("down", "#2a7fd0", "#cfeaf8");
  switch (i) {
    case 0:
      return (
        g +
        hills(w, 150, 120, f, "#fff", "#4a6484") +
        box(0, 206, w, 50, "#b3121c") +
        say(20, 240, "समाचार · हिमालमा हिउँ", 30, "#fff", "mukta", { at: "start" }) +
        box(430, 14, 66, 28, "#b3121c") +
        say(463, 36, "LIVE", 20, "#fff", "poppins")
      );
    case 1:
      return (
        box(0, 0, w, h, "#2f8a3a") +
        list(8, (k) => box(k * 64, 0, 32, h, "#379a43")) +
        oval(256, 128, 60, 46, "none", 'stroke="#fff" stroke-width="3"') +
        box(254, 0, 4, h, "#fff") +
        list(14, (k) => {
          const x = rnd(30, 480);
          const y = rnd(40, 220);
          return (
            round(x, y - 16, 5, "#7a4a2a") +
            box(x - 5, y - 11, 10, 14, k % 2 ? "#c8202a" : "#f3f3f3") +
            box(x - 5, y + 3, 4, 11, "#222") +
            box(x + 1, y + 3, 4, 11, "#222")
          );
        }) +
        box(12, 10, 150, 26, "#111c") +
        say(87, 30, "NEP 2 - 1 IND", 18, "#fff", "poppins")
      );
    case 2: {
      const [a, b] = blend("down", "#f6a53a", "#c8325a");
      return (
        a +
        box(0, 0, w, h, b) +
        head(170, 110, 0.86, "#140d0c", 4, "#b3202c", "#d29a6e") +
        head(350, 104, 0.9, "#100c0b", 0, "#1f3a5c", "#b97f52")
      );
    }
    case 3:
      return (
        g +
        box(0, 0, w, h, f) +
        shape(`M0 160Q128 120 256 158T${w} 140V${h}H0Z`, "#4a9a3a") +
        round(330, 120, 40, "#f2c62e") +
        round(316, 112, 6, "#111") +
        round(344, 112, 6, "#111") +
        line("M314 134q16 14 32 0", "#111", 4) +
        list(4, (k) =>
          box(
            60 + k * 34,
            150 - k * 10,
            28,
            70,
            ["#e23a3a", "#3a7ae2", "#e2a23a", "#8a3ae2"][k],
            8,
          ),
        )
      );
    case 4:
      return (
        box(0, 0, w, h, "#e9eef4") +
        box(0, 0, w, 30, "#24507a") +
        list(5, (k) => box(16, 46 + k * 40, 90, 28, "#c8d6e4", 4)) +
        box(122, 46, 372, 190, "#fff") +
        list(9, (k) => box(138, 62 + k * 19, rnd(180, 340), 8, "#9aa8b8"))
      );
    default:
      return (
        box(0, 0, w, h, "#174a86") +
        list(12, (k) =>
          box(
            16 + (k % 2) * 52,
            14 + Math.floor(k / 2) * 40,
            26,
            26,
            ["#f2b53a", "#58b46a", "#e2573a", "#e9ecf0"][k % 4],
            4,
          ),
        ) +
        hills(w, 190, 90, null, "#dfe9f4", "#3a6ea6")
      );
  }
}

function tee(i, w, h) {
  const paper = box(0, 0, w, h, "#fff");
  return (
    paper +
    [
      () =>
        say(128, 150, "नेपाल", 84, "#c8102e", "baloo") +
        say(128, 190, "SINCE 1768", 24, "#20304a", "bebas", { gap: 4 }),
      () =>
        hills(w, 130, 90, null, "#e8edf2", "#2f4866") +
        box(0, 0, w, 30, "#fff") +
        box(0, 219, w, 40, "#fff") +
        say(128, 214, "EVEREST", 50, "#20304a", "archivo", { most: 210, rim: "#fff", thick: 8 }),
      () =>
        round(128, 110, 70, "#f0a020") +
        shape("M58 128l40 -44l26 28l30 -48l44 64Z", "#1f3a4a") +
        say(128, 226, "KATHMANDU", 38, "#1f3a4a", "bebas", { gap: 3 }),
      () =>
        say(128, 120, "YAK YAK", 54, "#26292e", "archivo", { most: 210 }) +
        say(128, 180, "YAK", 80, "#c8432c", "archivo"),
      () =>
        list(
          6,
          (k) =>
            `<g transform="rotate(${k * 60} 128 124)">` +
            oval(128, 74, 16, 38, ["#c8302a", "#2f6fb0", "#e8c23a"][k % 3]) +
            "</g>",
        ) + round(128, 124, 18, "#2f8a4a"),
      () =>
        box(20, 88, 216, 20, "#1f4f9c") +
        box(20, 118, 216, 20, "#c8202a") +
        say(128, 188, "SPORT 07", 44, "#26292e", "bebas"),
      () =>
        say(128, 142, "हिमाल", 74, "#1f5a5c", "yatra") + line("M50 170q80 26 156 0", "#d8892c", 6),
      () => stupa(128, 200, 0.62),
    ][i]()
  );
}

function tile(i, w, h) {
  const grout = (n, a, b, more = () => "") =>
    box(0, 0, w, h, "#b9b4a8") +
    list(n * n, (k) => {
      const s = w / n;
      const x = (k % n) * s;
      const y = Math.floor(k / n) * s;
      return (
        box(x + 1.5, y + 1.5, s - 3, s - 3, (k + Math.floor(k / n)) % 2 ? a : b, 2) +
        more(x, y, s, k)
      );
    });
  const marble = (base, vein) => () =>
    box(0, 0, w, h, base) +
    list(9, () =>
      line(
        `M${rnd(0, w)} ${rnd(0, h)}q${rnd(-60, 60)} ${rnd(-40, 40)} ${rnd(-90, 90)} ${rnd(-80, 80)}`,
        vein,
        rnd(1, 4),
        'opacity=".35"',
      ),
    ) +
    box(0, 0, w, h, "none", 0, 'stroke="#a8a294" stroke-width="4"');
  return [
    () =>
      grout(
        2,
        "#eef2f2",
        "#eef2f2",
        (x, y, s) =>
          shape(
            `M${x + s / 2} ${y + 10}L${x + s - 10} ${y + s / 2}L${x + s / 2} ${y + s - 10}L${x + 10} ${y + s / 2}Z`,
            "#2f6f9f",
          ) + round(x + s / 2, y + s / 2, 16, "#e8c23a"),
      ),
    marble("#ece7dc", "#8a7a66"),
    () => grout(4, "#26292e", "#eceae4"),
    () =>
      list(
        4,
        (k) =>
          box(0, k * 64, w, 62, ["#9a6a3e", "#8a5a32", "#a87848", "#7d5230"][k]) +
          list(6, () =>
            line(
              `M0 ${k * 64 + rnd(6, 58)}q${w / 2} ${rnd(-8, 8)} ${w} 0`,
              "#4a2c16",
              1.6,
              'opacity=".5"',
            ),
          ),
      ),
    () =>
      grout(
        2,
        "#f3ede0",
        "#f3ede0",
        (x, y, s) =>
          list(4, (q) =>
            oval(
              x + s / 2 + [0, 28, 0, -28][q],
              y + s / 2 + [-28, 0, 28, 0][q],
              q % 2 ? 24 : 12,
              q % 2 ? 12 : 24,
              "#b3452c",
            ),
          ) + round(x + s / 2, y + s / 2, 9, "#2f6a4a"),
      ),
    marble("#3a4148", "#c8ccd0"),
    () => grout(4, "#3f8a8a", "#63a8a2"),
    () => grout(2, "#d8b48c", "#cfa67a"),
  ][i]();
}

function paint(i, w, h) {
  const [np, en, a, b] = [
    ["इन्द्रेणी", "WEATHER SHIELD", "#d0342a", "#ffd21f"],
    ["हिमशिखर", "PREMIUM EMULSION", "#1f5aa8", "#fff"],
    ["रंगोली", "GLOSS ENAMEL", "#f0a020", "#7a1a5a"],
    ["पहाड", "WALL PRIMER", "#2f7a4a", "#f3ecd2"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    list(6, (k) =>
      shape(
        `M0 ${h - 8 - k * 16}Q${w * 0.3} ${h - 90 - k * 16} ${w * 0.55} ${h - 30 - k * 16}T${w} ${h - 60 - k * 16}v14Q${w * 0.8} ${h - 20 - k * 16} ${w * 0.55} ${h - 14 - k * 16}T0 ${h + 6 - k * 16}Z`,
        ["#e23a3a", "#f08a2a", "#f2d23a", "#3aa24a", "#2f6fc4", "#6a3aa0"][k],
      ),
    ) +
    say(w / 2, 104, np, 96, b, "baloo", { most: 440, rim: "#0004", thick: 8 }) +
    say(w / 2, 146, en, 34, "#fff", "poppins", { most: 440 }) +
    say(470, 236, "20 L", 34, "#fff", "archivo", { at: "end", rim: "#0006", thick: 6 })
  );
}

function shoebox(i, w, h) {
  const [name, a, b] = [
    ["SHIKHAR", "#1d1f24", "#f2622a"],
    ["Paila", "#c8202a", "#fff"],
    ["YATRI", "#f3efe6", "#1f4f9c"],
    ["Goldmoon", "#1f3f7a", "#e8c25a"],
    ["CHAAL", "#e8b81c", "#1d1f24"],
  ][i];
  return (
    box(0, 0, w, h, a) +
    shape(`M0 ${h}L${w * 0.7} ${h}L${w} 60V${h}Z`, b, 'opacity=".25"') +
    say(34, 104, name, 64, b, i % 2 ? "lobster" : "archivo", { at: "start", most: 300 }) +
    box(30, 140, 200, 90, "#fff", 4) +
    bars(44, 152, 110, 50) +
    say(196, 208, ["42", "39", "41", "37", "43"][i], 46, "#111", "archivo") +
    shape(`M262 200q26 4 46 -26q16 22 50 24v18h-96Z`, b)
  );
}

await publish({
  families: FAMILIES,
  picture: process.argv[2] ?? "shop_walls.jpg",
  include: process.argv[3] ?? "shop_walls.gdshaderinc",
  by: "paint-shop-walls.mjs",
  prefix: "WALL",
  cloth: "tile",
});
