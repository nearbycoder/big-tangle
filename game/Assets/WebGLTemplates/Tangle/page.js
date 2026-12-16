'use strict'
const $ = id => document.getElementById(id)
const canvas = $('canvas'), boot = $('boot'), ball = $('ball'), message = $('message'), pen = ball.getContext('2d')
const lines = [[0, 'Finding the loose end'], [.18, 'Pulling it'], [.36, 'Pulling it some more'], [.55, 'There is a bowling ball in here'], [.74, 'Feeding the cats'], [.9, 'Opening the gate']]
const still = matchMedia('(prefers-reduced-motion: reduce)').matches, phone = matchMedia('(pointer: coarse)').matches
let goal = 0, shown = 0, over = false

/** The ball of twine gets smaller while the line gets longer: that is the loading bar, and more or less the game. */
function draw(time) {
  const w = ball.width, h = ball.height, floor = h - 34, r = 150 - 92 * shown, x = 170 + (w - 320) * shown, y = floor - r, turn = x / 70 + (still ? 0 : Math.sin(time / 900) * .015)
  pen.clearRect(0, 0, w, h); pen.lineCap = 'round'
  pen.strokeStyle = 'rgba(36,19,47,.35)'; pen.lineWidth = 10; pen.beginPath(); pen.moveTo(30, floor + 14); pen.lineTo(w - 30, floor + 14); pen.stroke()
  pen.strokeStyle = '#f0bf72'; pen.lineWidth = 11; pen.beginPath(); pen.moveTo(34, floor)
  for (let i = 34; i < x; i += 12) pen.lineTo(i, floor + Math.sin(i / 26) * 4 * Math.min(1, (x - i) / 90)); pen.lineTo(x, floor); pen.stroke()
  pen.save(); pen.translate(x, y); pen.beginPath(); pen.arc(0, 0, r, 0, 7); pen.fillStyle = '#8c5328'; pen.fill(); pen.clip(); pen.rotate(turn)
  for (let layer = 0; layer < 4; layer++) {
    pen.save(); pen.rotate(layer * 2.1 + .4)
    for (let i = -5; i < 6 - layer * 2; i++) { const o = i * r * .17 + layer * r * .2; pen.strokeStyle = ['#b9783d', '#d79a54', '#e8b36a', '#f5cc88'][layer]; pen.lineWidth = r * .135; pen.beginPath(); pen.ellipse(0, o, r * 1.05, r * .34, 0, Math.PI * .04, Math.PI * .96); pen.stroke() }
    pen.restore()
  }
  pen.restore()
}
function tick(time) {
  if (over) return
  shown += (goal - shown) * .07; draw(time); ball.setAttribute('aria-valuenow', Math.round(shown * 100))
  const line = lines.findLast(l => shown >= l[0])[1]; if (message.textContent !== line) message.textContent = line
  requestAnimationFrame(tick)
}
function failed(reason) {
  console.error(reason); over = true; boot.hidden = false; boot.classList.remove('gone'); boot.classList.add('failed'); $('retry').hidden = false
  message.textContent = typeof reason === 'string' && reason.length < 180 ? reason : 'It got tangled up while loading. Check the connection and try again.'
}

// As sharp as the screen, up to what a small graphics chip can still fill sixty times a second.
const sharp = () => Math.min(devicePixelRatio || 1, phone ? 1.75 : 2, Math.max(.75, Math.sqrt((phone ? 1.5e6 : 3.2e6) / Math.max(1, innerWidth * innerHeight))))

// Unity 7000.0.0b1 stops at every touch in browsers that can suspend WebAssembly: the touch handler enters the game loop, which is not
// allowed to wait there. Only WebGPU needs that ability, so Unity is told that this browser does not have it.
if (window.WebAssembly) WebAssembly.promising = WebAssembly.Suspending = undefined

// GitHub Pages compresses the program but not the data file. tools/build.sh packs that one, and it is unpacked here while it arrives.
const get = window.fetch
window.fetch = async (url, how) => {
  if (!build.packed || !String(url?.url ?? url).endsWith(build.config.dataUrl)) return get(url, how)
  const r = await get(build.config.dataUrl + '.pack', how); if (!r.ok || !r.body) return r
  const head = new Headers(r.headers); head.delete('Content-Encoding'); head.set('Content-Length', build.packed)
  return new Response(r.body.pipeThrough(new DecompressionStream('gzip')), { headers: head })
}

// A browser may refuse the mouse, right after Esc for example. Unity asks again at the next click, so the refusal itself is no news.
const grab = canvas.requestPointerLock?.bind(canvas)
if (grab) canvas.requestPointerLock = (...how) => { const asked = grab(...how); asked?.catch?.(() => {}); return asked }

async function start() {
  if (location.protocol === 'file:') return failed('Browsers do not start this from a file. Put the folder on a web server, for example with: python3 -m http.server')
  if (!window.WebAssembly || !window.WebGL2RenderingContext || !window.DecompressionStream) return failed('This game needs a newer browser.')
  requestAnimationFrame(tick)
  await new Promise((yes, no) => { const s = document.createElement('script'); s.src = build.loader; s.onload = yes; s.onerror = () => no('The game could not be loaded. Check the connection and try again.'); document.body.append(s) })
  const game = await createUnityInstance(canvas, { ...build.config, autoSyncPersistentDataPath: true, devicePixelRatio: sharp(), fullscreenElementID: 'game', webglContextAttributes: { alpha: false, antialias: false, powerPreference: 'high-performance' },
    showBanner: (text, kind) => { if (kind === 'error') failed(text); else console.info(text) } }, p => { goal = Math.max(goal, p) })
  window.game = game; goal = 1; canvas.focus({ preventScroll: true })
  addEventListener('resize', () => { game.Module.devicePixelRatio = sharp() })
  document.addEventListener('pointerlockchange', () => { if (!document.pointerLockElement) game.SendMessage('Game', 'MouseGone') })
  setTimeout(() => { over = true; boot.classList.add('gone'); setTimeout(() => { boot.hidden = true }, 700) }, 500)
}
$('retry').addEventListener('click', () => location.reload())
canvas.addEventListener('contextmenu', e => e.preventDefault())
addEventListener('keydown', e => { if (['Tab', ' ', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(e.key) && document.activeElement === canvas) e.preventDefault() })
start().catch(failed)
