(() => {
  const $ = (q, r = document) => r.querySelector(q), $$ = (q, r = document) => [...r.querySelectorAll(q)], svg = (n, a) => { const e = document.createElementNS("http://www.w3.org/2000/svg", n); for (const k in a) e.setAttribute(k, a[k]); return e; };
  const still = matchMedia("(prefers-reduced-motion: reduce)").matches;

  // ---- clips play while you can see them
  const watch = new IntersectionObserver((all) => { for (const e of all) { if (e.isIntersecting && !still) e.target.play().catch(() => {}); else e.target.pause(); } }, { threshold: 0.35 }); $$("video[data-play], .hero video").forEach((v) => watch.observe(v)); if (still) $(".hero video")?.removeAttribute("autoplay");

  // ---- the bulbs around the sign run
  const bulbs = $(".bulbs"), w = 700, h = 318, m = 18; let n = 0; const put = (x, y) => bulbs.append(svg("circle", { cx: x, cy: y, r: 6, style: `--i:${n++ % 3}` }));
  for (let k = 0; k < 18; k++) put(m + 14 + (w - 2 * m - 28) * k / 17, m); for (let k = 1; k < 8; k++) put(w - m, m + (h - 2 * m) * k / 8); for (let k = 17; k >= 0; k--) put(m + 14 + (w - 2 * m - 28) * k / 17, h - m); for (let k = 7; k > 0; k--) put(m, m + (h - 2 * m) * k / 8);

  // ---- what is in the ball. r: outer and inner radius in decimetres; the picture goes to 10 m
  const LAYERS = [
    { name: "Twine", r: [93, 85.5], what: "The part they put on the postcards. Comes off in straps, and you can hear each one go.", tool: "Shears. Dot has a pair.", deep: "The outside" },
    { name: "Wool", r: [85.5, 70], what: "Sweaters, scarves, one entire church choir’s worth of socks. Christmas lights are tangled into the upper half, and they still work.", tool: "A Hand Rake", deep: "Half a metre" },
    { name: "Garden hose", r: [70, 55], what: "They used to water the whole town with this. Look for veins of gold braid off the old opera house curtain, and tins with forty buttons in them.", tool: "A Bow Rake", deep: "Two metres" },
    { name: "Steel cable", r: [55, 40], what: "Who wraps a ball of twine in steel cable? There are nests of cassette tape in here, too. Dot played one. It’s just humming.", tool: "An Angle Grinder", deep: "Three and a half metres" },
    { name: "The Old Knot", r: [40, 30], what: "Black, tarred, hard as iron. Orla tied it herself and said never.", tool: "A firework called the Reverend", deep: "Five metres" },
    { name: "Something soft", r: [30, 0], what: "Put the tools down, hon. Just your hands now.", tool: "Nothing", deep: "All the way" },
  ];
  const rings = $(".cut svg"), card = $(".layer"), img = $(".cut img"); const R = 100;
  function pick(i) { const l = LAYERS[i]; $("h3", card).textContent = l.name; $(".what", card).textContent = l.what; $(".tool", card).textContent = l.tool; $(".deep", card).textContent = l.deep; $$("path", rings).forEach((p, k) => p.classList.toggle("on", k === i)); $$("path", rings).forEach((p, k) => p.setAttribute("aria-pressed", k === i)); card.classList.remove("in"); void card.offsetWidth; card.classList.add("in"); }
  LAYERS.forEach((l, i) => { const a = l.r[0] / 100 * R, b = l.r[1] / 100 * R, o = (r) => `M${-r} 0a${r} ${r} 0 1 0 ${2 * r} 0a${r} ${r} 0 1 0 ${-2 * r} 0z`; const p = svg("path", { d: o(a) + (b ? o(b) : ""), "fill-rule": "evenodd", tabindex: 0, role: "button", "aria-label": l.name }); const go = () => pick(i); p.addEventListener("pointerenter", go); p.addEventListener("click", go); p.addEventListener("focus", go); p.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); go(); } }); rings.append(p); }); pick(1);

  // ---- staff and goods
  const STAFF = [["bobbin", "Bobbin", "Has unravelled two sofas and a marriage."], ["purl", "Purl", "Purrs in triple time."], ["tuft", "Tuft", "Mostly fluff. Some malice."], ["selvedge", "Selvedge", "Works the edges."], ["moxie", "Moxie", "Was here before the ball, she says."], ["gus", "Gus", "Gus."], ["roly", "Roly", "Armadillo. Carries ten at a time."], ["margaret", "Margaret", "Armadillo. Do not call her Maggie."]];
  $(".people").append(...STAFF.map(([id, name, line]) => { const li = document.createElement("li"); li.innerHTML = `<img src="pictures/staff-${id}.webp" width="420" height="420" alt="" loading="lazy"><h3></h3><p></p>`; $("h3", li).textContent = name; $("p", li).textContent = line; return li; }));
  const GOODS = [["rake_1", "Hand Rake", 9, "It has five fingers. So did the last fella."], ["basket_2", "Laundry Basket", 24, "Smells like somebody’s Tuesday."], ["can_1", "Listening Can", 55, "Hold the open end to your ear. No, the other ear."], ["shears_3", "Hedge Clippers", 62, "The hedge lost."], ["pin_1", "Safety Pins", 30, "Giant ones. For giant safety."], ["rocket_1", "Cherry Bombs", 45, "Legal in this county till noon."], ["grinder_1", "Angle Grinder", 240, "It also grinds straight ahead."], ["shears_4", "Jaws of Strife", 260, "Fire department wanted them back. Fire department didn’t ask nice."], ["rake_4", "Motor Rake", 420, "Pull the cord. Stand behind it. Behind it."], ["rocket_3", "The Reverend", 160, "One of these and you’ll get religion."]];
  $(".goods").append(...GOODS.map(([id, name, price, line]) => { const li = document.createElement("li"); li.innerHTML = `<img src="pictures/goods-${id}.webp" width="420" height="420" alt="" loading="lazy"><h3></h3><b></b><p></p>`; $("h3", li).textContent = name; $("b", li).textContent = "$" + price; $("p", li).textContent = line; return li; }));
  const shelf = $(".goods"); let hold = null; shelf.addEventListener("pointerdown", (e) => { if (e.pointerType === "mouse") hold = { x: e.clientX, at: shelf.scrollLeft }; }); addEventListener("pointermove", (e) => { if (hold) { shelf.scrollLeft = hold.at - (e.clientX - hold.x); shelf.classList.add("held"); } }); addEventListener("pointerup", () => { hold = null; shelf.classList.remove("held"); });

  // ---- before and after, the postcard
  const slider = $(".slider"), range = $("input", slider); const set = () => slider.style.setProperty("--at", range.value + "%"); range.addEventListener("input", set); set();
  const post = $(".postcard"); post.addEventListener("click", () => { const on = post.classList.toggle("turned"); post.setAttribute("aria-pressed", on); });

  // ---- downloads: yours first
  const ua = navigator.userAgent, os = /android/i.test(ua) ? "android" : /iphone|ipad|ipod/i.test(ua) || /mac/i.test(ua) && navigator.maxTouchPoints > 1 ? "ios" : /win/i.test(ua) ? "windows" : /mac/i.test(ua) ? "mac" : /linux|x11/i.test(ua) ? "linux" : ""; const mine = $(`[data-os="${os}"]`); if (mine) { mine.classList.add("mine"); mine.parentNode.prepend(mine); }
  const KEYS = [["Walk, look", "W A S D, mouse", "Sticks"], ["Snip, dig, swat, throw", "Left button", "RT"], ["Pull a strap, gather yarn", "Right button", "LT"], ["Use, talk, sell, pick up", "E", "X"], ["Jump", "Space", "A"], ["Run", "Shift", "Click the left stick"], ["Velcro Boots", "R", "Y"], ["Swap what’s in your hand", "Q or the wheel", "RB"], ["Notebook", "Tab", "View"], ["Pause", "Esc", "Menu"]];
  $("#keys").append(...KEYS.map((r) => { const tr = document.createElement("tr"); r.forEach((c, i) => { const e = document.createElement(i ? "td" : "th"); if (!i) e.scope = "row"; e.textContent = c; tr.append(e); }); return tr; }));
})();
