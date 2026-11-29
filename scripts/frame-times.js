// The 3D picture's frame times (#323), the measure a PR that adds to a frame's cost states
// before and after (docs/conventions/rendering-3d.md). Chrome DevTools runs it in the game's
// page, a climb set off with ?3d&god: `evaluate_script` with `sourcePath:
// "scripts/frame-times.js"` (README → The game in 3D).
//
// At each of a few places on the route it lets the picture settle, then for a few seconds
// times every frame: how far apart the frames come (the screen's 60 a second is 16.7 ms), how
// long the page's own code ran in each, and how long the graphics card took to draw it, by
// WebGL's timer query, which costs the frame nothing. Not a DevTools trace: it takes a
// screenshot every frame, and costs the page the frames it records.
async () => {
  const SETTLE = 2500; // ms after a move: the ground's shadows drawn again, the pieces in view
  const MEASURE = 4000; // ms of frames at each place
  const LATE = 1.5 * (1000 / 60); // a frame that missed the screen's next refresh
  const slope = document.querySelector("#slope");
  const canvas = slope?.querySelector("canvas");
  const gl = canvas?.getContext("webgl2");
  if (!slope || !gl || slope.dataset.view !== "3d") {
    return { error: "no 3D picture: open the game with ?3d&god, and set off" };
  }
  const timer = gl.getExtension("EXT_disjoint_timer_query_webgl2");
  const { god, look } = window.everest;
  const places = god
    ? [
        ["Base Camp", () => god.teleport("camp:base-camp")],
        ["the maze, by day", () => (god.hour("10:00"), god.teleport("part:maze"))],
        ["the big crevasse", () => god.teleport("ladder:big-crevasse")],
        ["the Upper Icefall", () => god.teleport("face:upper-icefall")],
        ["Camp 1", () => god.teleport("camp:camp-1")],
        ["looking down", () => look(0, -1.2)],
      ]
    : [["where the climber stands (no ?god)", () => undefined]];
  const wait = (ms) => new Promise((done) => setTimeout(done, ms));
  const round = (ms) => Math.round(ms * 100) / 100;
  const spread = (values) => {
    if (values.length === 0) return null;
    const sorted = [...values].sort((a, b) => a - b);
    return { median: round(sorted[Math.floor(sorted.length / 2)]), worst: round(sorted.at(-1)) };
  };

  // Every callback of a frame shares its time: what they ran, and the card's time for what
  // they drew, add up to the frame's.
  const frames = async () => {
    const seen = new Map();
    const queries = [];
    const collect = () => {
      while (queries.length && gl.getQueryParameter(queries[0].query, gl.QUERY_RESULT_AVAILABLE)) {
        const { query, frame } = queries.shift();
        if (gl.getParameter(timer.GPU_DISJOINT_EXT)) frame.lost = true;
        else frame.card += gl.getQueryParameter(query, gl.QUERY_RESULT) / 1e6;
        frame.waiting -= 1;
        gl.deleteQuery(query);
      }
    };
    const own = window.requestAnimationFrame;
    let timing = true;
    window.requestAnimationFrame = (callback) =>
      own.call(window, (time) => {
        if (!timing) return callback(time);
        if (timer) collect();
        const frame = seen.get(time) ?? { code: 0, card: 0, waiting: 0, lost: !timer };
        seen.set(time, frame);
        const query = timer ? gl.createQuery() : null;
        if (query) gl.beginQuery(timer.TIME_ELAPSED_EXT, query);
        const start = performance.now();
        try {
          return callback(time);
        } finally {
          frame.code += performance.now() - start;
          if (query) {
            gl.endQuery(timer.TIME_ELAPSED_EXT);
            frame.waiting += 1;
            queries.push({ query, frame });
          }
        }
      });
    try {
      await wait(MEASURE);
    } finally {
      timing = false;
      window.requestAnimationFrame = own;
    }
    await wait(300);
    if (timer) collect();
    const times = [...seen.keys()].sort((a, b) => a - b);
    const gaps = times.slice(1).map((time, at) => time - times[at]);
    const timed = times.map((time) => seen.get(time));
    const drawn = timed.filter((frame) => !frame.lost && frame.waiting === 0);
    return {
      frames: gaps.length,
      frame: spread(gaps),
      late: gaps.filter((gap) => gap > LATE).length,
      code: spread(timed.map((frame) => frame.code)),
      card: spread(drawn.map((frame) => frame.card)),
    };
  };

  const measured = [];
  for (const [place, move] of places) {
    try {
      move();
      await wait(SETTLE);
      const { phase, triangles } = slope.dataset;
      measured.push({ place, phase, triangles: Number(triangles), ...(await frames()) });
    } catch (error) {
      measured.push({ place, error: String(error) });
    }
  }
  const named = gl.getExtension("WEBGL_debug_renderer_info");
  return {
    card: gl.getParameter(named ? named.UNMASKED_RENDERER_WEBGL : gl.RENDERER),
    timer: Boolean(timer),
    canvas: `${canvas.width}×${canvas.height}`,
    quality: slope.dataset.quality,
    sharpness: slope.dataset.sharpness,
    places: measured,
  };
};
