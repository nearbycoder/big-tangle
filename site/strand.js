/* One strand runs down the whole page. It unrolls as you scroll and turns into something else the deeper you get.
   Elements with class "s" are the points it passes. data-m says what it is made of from there on. */
(() => {
  const canvas = document.getElementById("strand"), g = canvas.getContext("2d"); if (!g) return;
  const still = matchMedia("(prefers-reduced-motion: reduce)").matches, INK = "#2b1a33", STEP = 5;
  const MATS = {
    twine: { w: 11, base: "#cfa468", dark: "#8f6636", light: "#ecd09a", ball: ["#cfa468", "#e8c88e", "#9e7442"] },
    wool: { w: 14, bands: ["#f29bb4", "#f2b134", "#1f8f8e", "#e2482e", "#fff0d2"], dark: "rgba(43,26,51,.35)", ball: ["#e2482e", "#f29bb4", "#f2b134"] },
    lights: { w: 4, base: "#2f7d55", ball: ["#2f7d55", "#3fa36a", "#1c5a3b"], bulbs: ["#ff5a45", "#ffd24a", "#54d7c8", "#ff8fc0", "#7fb2ff"] },
    hose: { w: 14, base: "#57b86a", dark: "#2e7a48", light: "#b9f0ae", stripe: "#f2d04a", ball: ["#57b86a", "#3e9c5b", "#b9f0ae"] },
    braid: { w: 11, base: "#f0b93a", dark: "#a8700f", light: "#fff0b0", ball: ["#f0b93a", "#ffe08a", "#b97f14"] },
    tape: { w: 9, base: "#43302f", dark: "#241619", light: "#a98a86", ball: ["#43302f", "#6b4e4b", "#241619"] },
    cable: { w: 11, base: "#9fb0ba", dark: "#5b6973", light: "#eaf2f5", ball: ["#8fa0ab", "#cdd6da", "#5b6973"] },
    knot: { w: 15, base: "#33283a", dark: "#17101c", light: "#6d5a76", ball: ["#2c2430", "#4a3d50", "#17101c"] },
    silk: { w: 5, base: "#fff0cf", dark: "#e8c98c", light: "#ffffff", ball: ["#fff0cf", "#ffffff", "#f2d9a0"], glow: true },
  };
  let P = [], runs = [], W = 0, H = 0, dpr = 1, head = 0, headTo = 0, spin = 0, plucks = [], dirty = true, last = 0, pageH = 0;

  function spline(p, i, t) {
    const a = p[Math.max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.min(p.length - 1, i + 2)], q = t * t, r = q * t, f = (k) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * q + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * r);
    return [f(0), f(1)];
  }
  function layout() {
    W = innerWidth; H = innerHeight; dpr = Math.min(2, devicePixelRatio || 1); canvas.width = W * dpr; canvas.height = H * dpr; pageH = document.documentElement.scrollHeight;
    const marks = [...document.querySelectorAll(".s")].filter((e) => e.offsetParent !== null), pts = []; let mat = "twine"; const mats = [];
    for (const e of marks) { const r = e.getBoundingClientRect(); pts.push([Math.max(9, Math.min(W - 9, r.left + scrollX)), r.top + scrollY]); if (e.dataset.m) mat = e.dataset.m; mats.push(mat); }
    P = []; runs = []; let left = 0, prev = null;
    for (let i = 0; i < pts.length - 1; i++) {
      const n = Math.max(8, Math.ceil(Math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) / 4)); if (!runs.length || runs.at(-1).mat !== mats[i]) runs.push({ mat: mats[i], from: P.length });
      for (let k = 0; k < n; k++) {
        const p = spline(pts, i, k / n); p[0] = Math.max(7, Math.min(W - 7, p[0])); if (!prev) { P.push({ x: p[0], y: p[1], nx: 1, ny: 0 }); prev = p; continue; }
        let d = Math.hypot(p[0] - prev[0], p[1] - prev[1]), from = prev; while (left + d >= STEP) { const u = (STEP - left) / d; from = [from[0] + (p[0] - from[0]) * u, from[1] + (p[1] - from[1]) * u]; P.push({ x: from[0], y: from[1], nx: 1, ny: 0 }); d = Math.hypot(p[0] - from[0], p[1] - from[1]); left = 0; } left += d; prev = p;
      }
    }
    for (let i = 1; i < P.length - 1; i++) { const dx = P[i + 1].x - P[i - 1].x, dy = P[i + 1].y - P[i - 1].y, l = Math.hypot(dx, dy) || 1; P[i].nx = -dy / l; P[i].ny = dx / l; }
    for (let r = 0; r < runs.length; r++) runs[r].to = r + 1 < runs.length ? runs[r + 1].from : P.length - 1; aim(); if (still) head = headTo; dirty = true;
  }
  function aim() {
    if (still) { headTo = P.length - 1; return; } const reach = scrollY + H * (0.62 + 0.38 * Math.min(1, Math.max(0, (scrollY - (pageH - H * 1.6)) / (H * 0.6)))); // at the end of the page the strand gets to its end, too
    let lo = 0; for (let i = 0; i < P.length; i++) if (P[i].y <= reach) lo = i; headTo = lo;
  }
  const at = (i, t) => {
    const p = P[i]; let off = 0; for (const v of plucks) { const d = (i - v.i) * STEP; if (Math.abs(d) < v.len) off += v.amp * Math.cos((d / v.len) * Math.PI / 2) * Math.sin((t - v.t) * v.f) * Math.exp(-(t - v.t) * 3.4); }
    return [p.x + p.nx * off, p.y - scrollY + p.ny * off];
  };
  function line(pts, color, width, dash) { g.strokeStyle = color; g.lineWidth = width; g.beginPath(); g.moveTo(pts[0][0], pts[0][1]); for (let i = 1; i < pts.length; i++) g.lineTo(pts[i][0], pts[i][1]); g.stroke(); }
  function side(pts, from, k) { return pts.map((p, i) => { const q = P[from + i]; return [p[0] + q.nx * k, p[1] + q.ny * k]; }); }

  function drawRun(m, a, b, t) {
    const M = MATS[m], pts = []; for (let i = a; i <= b; i++) pts.push(at(i, t)); if (pts.length < 2) return; g.lineCap = "round"; g.lineJoin = "round"; const w = W < 700 ? M.w * 0.72 : M.w;
    if (M.glow) { g.shadowColor = "#ffdf9a"; g.shadowBlur = 22; line(pts, "rgba(255,240,207,.5)", w); g.shadowBlur = 0; for (const k of [-1, 0, 1]) line(pts.map((p, i) => { const q = P[a + i], s = Math.sin((a + i) * 0.11 + k * 2.1 + t * 0.8) * 3.4; return [p[0] + q.nx * s, p[1] + q.ny * s]; }), k ? "rgba(255,246,224,.85)" : "#fff", 1.3); return; }
    if (m === "lights") {
      line(pts, INK, w + 4); line(pts, M.base, w); for (let i = a - (a % 3); i <= b; i += 3) if (i >= a) { const p = pts[i - a], q = P[i], s = (i / 3) % 2 ? 2.4 : -2.4; g.fillStyle = "#6fd39b"; g.fillRect(p[0] + q.nx * s - 1, p[1] + q.ny * s - 1, 2, 2); }
      for (let i = Math.ceil(a / 10) * 10; i <= b; i += 10) {
        const k = i / 10, p = pts[i - a], q = P[i], s = k % 2 ? 1 : -1, on = still || Math.sin(t * 2.2 + k * 1.9) > -0.35, c = M.bulbs[k % 5], x = p[0] + q.nx * s * 11, y = p[1] + q.ny * s * 11; g.strokeStyle = INK; g.lineWidth = 3; g.beginPath(); g.moveTo(p[0], p[1]); g.lineTo(x, y); g.stroke();
        if (on) { g.globalCompositeOperation = "lighter"; const r = g.createRadialGradient(x, y, 1, x, y, 30); r.addColorStop(0, c + "99"); r.addColorStop(1, c + "00"); g.fillStyle = r; g.fillRect(x - 30, y - 30, 60, 60); g.globalCompositeOperation = "source-over"; }
        g.save(); g.translate(x, y); g.rotate(Math.atan2(q.ny * s, q.nx * s)); g.fillStyle = INK; g.beginPath(); g.ellipse(3, 0, 9, 6.4, 0, 0, 7); g.fill(); g.fillStyle = c; g.globalAlpha = on ? 1 : 0.45; g.beginPath(); g.ellipse(3.4, 0, 6.8, 4.4, 0, 0, 7); g.fill(); g.globalAlpha = 1; if (on) { g.fillStyle = "rgba(255,255,255,.8)"; g.beginPath(); g.ellipse(4, -1.4, 2.6, 1.2, 0, 0, 7); g.fill(); } g.restore();
      } return;
    }
    if (m === "tape") {
      for (let i = 0; i < pts.length - 1; i++) { const k = Math.cos((a + i) * 0.085), r = Math.max(1.3, Math.abs(k) * w); line([pts[i], pts[i + 1]], INK, r + 4); } g.lineCap = "butt";
      for (let i = 0; i < pts.length - 1; i++) { const u = (a + i) * 0.085, k = Math.cos(u), r = Math.max(1.3, Math.abs(k) * w); line([pts[i], pts[i + 1]], k > 0 ? M.base : "#6d4d45", r); if (Math.sin(u * 2 + 0.8) > 0.72) line([pts[i], pts[i + 1]], "rgba(255,235,225,.55)", r * 0.35); } return;
    }
    line(pts, INK, w + 5);
    if (m === "wool") {
      for (let i = 0; i < pts.length; i += 16) { const part = pts.slice(i ? i - 1 : 0, i + 17); const real = Math.floor((a + i) / 16); if (part.length > 1) line(part, M.bands[real % 5], w); }
      g.lineWidth = 2; g.strokeStyle = M.dark; g.beginPath(); for (let i = a - (a % 2); i < b - 1; i += 2) { if (i < a) continue; const p = pts[i - a], q = P[i], n = pts[Math.min(pts.length - 1, i - a + 2)], h = w * 0.46; g.moveTo(p[0] + q.nx * h, p[1] + q.ny * h); g.lineTo(n[0], n[1]); g.lineTo(p[0] - q.nx * h, p[1] - q.ny * h); } g.stroke(); return;
    }
    line(pts, M.base, w);
    if (m === "hose") { line(side(pts, a, w * 0.30), M.dark, w * 0.28); line(side(pts, a, -w * 0.22), M.light, w * 0.16); line(side(pts, a, w * 0.06), M.stripe, 1.6); return; }
    const every = m === "knot" ? 3 : 2, h = w * 0.5; g.lineWidth = m === "knot" ? 3 : 2.2; // twisted: twine, braid, cable and the knot's tarred rope
    for (const [color, shift] of [[M.dark, 0], [M.light, 0.45]]) { g.strokeStyle = color; g.globalAlpha = shift ? 0.8 : 0.9; g.beginPath(); for (let i = a - (a % every); i < b - 1; i += every) { if (i < a) continue; const p = pts[i - a], q = P[i], n = pts[Math.min(pts.length - 1, i - a + 2)], u = P[Math.min(P.length - 1, i + 2)], x = shift * STEP; g.moveTo(p[0] + q.nx * h - q.ny * x, p[1] + q.ny * h + q.nx * x); g.lineTo(n[0] - u.nx * h - u.ny * x, n[1] - u.ny * h + u.nx * x); } g.stroke(); } g.globalAlpha = 1;
    if (m === "braid") { g.strokeStyle = M.dark; g.beginPath(); for (let i = a - (a % 2); i < b - 1; i += 2) { if (i < a) continue; const p = pts[i - a], q = P[i], n = pts[Math.min(pts.length - 1, i - a + 2)]; g.moveTo(p[0] - q.nx * h, p[1] - q.ny * h); g.lineTo(n[0] + q.nx * h, n[1] + q.ny * h); } g.stroke(); }
  }
  function knot(i, t) { const [x, y] = at(i, t), r = W < 700 ? 8 : 11; g.fillStyle = INK; g.beginPath(); g.arc(x, y, r + 3, 0, 7); g.fill(); g.fillStyle = "#f6e2b8"; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); g.strokeStyle = "#9e7442"; g.lineWidth = 2.4; for (const k of [-0.5, 0.1, 0.7]) { g.beginPath(); g.ellipse(x, y, r * 0.95, r * 0.4, k * 2.2, 0.4, 2.9); g.stroke(); } }

  function ball(i, t, m) {  // what is left of the yarn rolls ahead and gets smaller
    const done = i / Math.max(1, P.length - 1), small = W < 700 ? 0.62 : 1, r = (44 - 26 * done) * small, [x0, y0] = at(i, t), q = P[i], x = x0 + q.nx * r * 0.55, y = y0 + q.ny * r * 0.2 + r * 0.55, M = MATS[m], c = M.ball; if (done > 0.998) return;
    g.save(); g.translate(x, y); if (M.glow) { g.shadowColor = "#ffdf9a"; g.shadowBlur = 40; } g.fillStyle = INK; g.beginPath(); g.arc(0, 0, r + 3, 0, 7); g.fill(); g.shadowBlur = 0; g.fillStyle = c[0]; g.beginPath(); g.arc(0, 0, r, 0, 7); g.fill(); g.clip(); g.rotate(i * STEP / r * 0.55); const lw = Math.max(2.6, r * 0.15);
    for (let k = 0; k < 3; k++) { g.rotate(1.07); for (let j = -3; j <= 3; j++) { g.strokeStyle = j & 1 ? c[1] : c[0]; g.lineWidth = lw; g.beginPath(); g.ellipse(0, j * lw * 1.25, r * 1.02, r * 0.5, 0, 0.15, Math.PI - 0.15); g.stroke(); g.strokeStyle = c[2]; g.lineWidth = 1.2; g.beginPath(); g.ellipse(0, j * lw * 1.25 + lw * 0.55, r * 1.02, r * 0.5, 0, 0.15, Math.PI - 0.15); g.stroke(); } }
    g.restore(); g.save(); g.translate(x, y); const s = g.createRadialGradient(-r * 0.35, -r * 0.4, r * 0.1, 0, 0, r * 1.05); s.addColorStop(0, "rgba(255,250,230,.35)"); s.addColorStop(0.5, "rgba(255,250,230,0)"); s.addColorStop(1, "rgba(43,26,51,.45)"); g.fillStyle = s; g.beginPath(); g.arc(0, 0, r, 0, 7); g.fill(); g.restore();
  }

  function frame(ms) {
    requestAnimationFrame(frame); const t = ms / 1000, dt = Math.min(0.05, t - last); last = t; if (!P.length) return;
    if (document.documentElement.scrollHeight !== pageH || innerWidth !== W) layout(); aim();
    const gap = headTo - head; if (Math.abs(gap) > 0.5) { head += gap * (1 - Math.exp(-7 * dt)); dirty = true; } plucks = plucks.filter((v) => t - v.t < 1.6); if (plucks.length) dirty = true;
    const end = Math.max(1, Math.min(P.length - 1, Math.round(head))), top = scrollY - 60, bottom = scrollY + H + 60; let alive = false;
    const bits = []; for (const r of runs) { const to = Math.min(r.to, end); let a = -1; for (let i = r.from; i <= to; i++) { const v = P[i].y > top && P[i].y < bottom; if (v && a < 0) a = i; if ((!v || i === to) && a >= 0) { bits.push([r.mat, a, i]); a = -1; } } }
    for (const b of bits) if (b[0] === "lights" || b[0] === "silk") alive = !still; if (!dirty && !alive) return; dirty = false;
    g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, W, H); for (const [m, a, b] of bits) drawRun(m, a, b, t); for (const r of runs) if (r.from && r.from <= end && P[r.from].y > top && P[r.from].y < bottom) knot(r.from, t);
    const m = runs.findLast((r) => r.from <= end)?.mat ?? "twine"; if (!still && P[end].y > top - 60 && P[end].y < bottom + 60) ball(end, t, m);
  }

  /* Touch it and it twangs. It makes a sound only after you have clicked on it. */
  let sound = null, px = 0, py = 0, seen = false, quiet = 0; const SCALE = [0, 2, 4, 7, 9];
  function note(i, hard) {
    if (!sound || sound.state !== "running") return; const now = sound.currentTime; if (now - quiet < 0.05) return; quiet = now; const step = Math.floor((1 - i / P.length) * 14), hz = 98 * 2 ** ((SCALE[step % 5] + 12 * Math.floor(step / 5)) / 12), n = Math.round(sound.sampleRate / hz), len = sound.sampleRate * 1.3, buf = sound.createBuffer(1, len, sound.sampleRate), d = buf.getChannelData(0);
    let low = 0; for (let k = 0; k < n; k++) { low += (Math.random() * 2 - 1 - low) * 0.45; d[k] = low; } for (let k = n; k < len; k++) d[k] = (d[k - n] + d[k - n + 1]) * 0.4975; const src = sound.createBufferSource(), vol = sound.createGain(); src.buffer = buf; vol.gain.value = 0.16 * hard; vol.gain.setTargetAtTime(0, now + 0.8, 0.12); src.connect(vol).connect(sound.destination); src.start();
  }
  function near(x, y, far) { let best = -1, d = far * far; const end = Math.round(head); for (let i = 0; i <= end; i += 2) { const yy = P[i].y - scrollY; if (yy < -30 || yy > H + 30) continue; const k = (P[i].x - x) ** 2 + (yy - y) ** 2; if (k < d) { d = k; best = i; } } return best; }
  function pluck(i, hard, dir) { plucks.push({ i, t: performance.now() / 1000, amp: 16 * hard * dir, len: 150 + 90 * hard, f: 46 - 18 * (1 - i / P.length) }); if (plucks.length > 8) plucks.shift(); note(i, hard); dirty = true; }
  addEventListener("pointermove", (e) => {
    if (still) return; const x = e.clientX, y = e.clientY; if (seen) { const i = near((x + px) / 2, (y + py) / 2, 10 + Math.hypot(x - px, y - py) / 2); if (i > 0) { const q = P[i], a = (px - P[i].x) * q.nx + (py - P[i].y + scrollY) * q.ny, b = (x - P[i].x) * q.nx + (y - P[i].y + scrollY) * q.ny; if (a * b < 0) pluck(i, Math.min(1, 0.35 + Math.hypot(x - px, y - py) / 60), b > a ? 1 : -1); } } px = x; py = y; seen = true;
  }, { passive: true });
  addEventListener("pointerdown", (e) => { if (e.target.closest("a,button,input,summary,video")) return; const i = near(e.clientX, e.clientY, 26); if (i < 0) return; try { sound ??= new (window.AudioContext || window.webkitAudioContext)(); sound.resume().then(() => pluck(i, 1, 1)); } catch { pluck(i, 1, 1); } }, { passive: true });

  addEventListener("resize", layout); addEventListener("load", layout); document.fonts?.ready.then(layout); layout(); requestAnimationFrame(frame);
})();
