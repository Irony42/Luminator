// Plays one effect on the real keyboard: node dev/play.mjs <effect id> [seconds]
// Colours go out exactly as effects.js computes them, without the screen correction of the preview page.
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import '../effects.js';

const { EFFECTS, KEYS, ROWS, COLS } = globalThis.Luminator;
const TICK = 25; // Windows rounds timers up to 15.6 ms steps: 25 gives about 32 frames a second
const [id, seconds = '60'] = process.argv.slice(2);
const effect = EFFECTS.find((e) => e.id === id);
const duration = Number(seconds);
if (!effect || !(duration > 0)) {
  console.error(`Usage: node dev/play.mjs <${EFFECTS.map((e) => e.id).join('|')}> [seconds]`);
  process.exit(1);
}

const bridge = spawn('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', fileURLToPath(new URL('usb.ps1', import.meta.url))],
  { stdio: ['pipe', 'pipe', 'inherit'] });
bridge.stdin.on('error', () => {}); // the bridge may close first
bridge.on('exit', (code) => process.exit(code ?? 1));

const params = { cpu: 62, gpu: 48, today: 'bleu', tomorrow: 'bleu', duration: 20 };
const channel = (v) => Math.round(Math.min(255, Math.max(0, v))).toString(16).padStart(2, '0');

// A cell without a key copies the nearest key of its row, in case the hardware lights a wide key from another cell.
const source = Array.from({ length: ROWS * COLS }, (_, cell) => {
  const row = Math.floor(cell / COLS), col = cell % COLS;
  return KEYS.filter((k) => k.row === row).reduce((a, b) => (Math.abs(b.col - col) < Math.abs(a.col - col) ? b : a)).cell;
});

function play() {
  console.log(`${effect.name}, ${duration} s`);
  const frame = effect.create();
  const start = performance.now();
  let last = start;
  const timer = setInterval(() => {
    const now = performance.now();
    const t = (now - start) / 1000;
    if (t > duration) { clearInterval(timer); bridge.stdin.end(); return; }
    const grid = [];
    frame({ t, dt: Math.min(0.1, (now - last) / 1000), presses: [], params }, (key, [r, g, b]) => {
      grid[key.cell] = channel(r) + channel(g) + channel(b);
    });
    last = now;
    bridge.stdin.write(source.map((cell) => grid[cell]).join('') + '\n');
  }, TICK);
}

bridge.stdout.setEncoding('utf8');
bridge.stdout.on('data', (text) => {
  process.stdout.write(text);
  if (/^ready/m.test(text)) play();
});
