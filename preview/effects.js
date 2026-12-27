// Lighting effects for the Razer Ornata Chroma (ISO, French AZERTY).
//
// Pure code: no DOM, no Razer SDK. The preview page draws the colours on a canvas; the real program
// will send the same colours to the keyboard. Classic script on purpose, so the page also works from file://.
//
// Every key carries its cell in the 6 x 22 grid of the Chroma SDK (row, col) and its physical
// centre (x, y) in key widths, so waves and distances look right on the real keyboard.
(function (root) {
  'use strict';

  const ROWS = 6;
  const COLS = 22;
  const WIDTH = 22.5;
  const HEIGHT = 6.25;

  // ---------------------------------------------------------------- layout

  // [KeyboardEvent.code, legend, SDK column, width in key units]; a number alone is a gap.
  const LAYOUT = [
    { y: 0, keys: [['Escape', 'Échap', 1, 1], 1, ['F1', 'F1', 3, 1], ['F2', 'F2', 4, 1], ['F3', 'F3', 5, 1], ['F4', 'F4', 6, 1], 0.5,
      ['F5', 'F5', 7, 1], ['F6', 'F6', 8, 1], ['F7', 'F7', 9, 1], ['F8', 'F8', 10, 1], 0.5,
      ['F9', 'F9', 11, 1], ['F10', 'F10', 12, 1], ['F11', 'F11', 13, 1], ['F12', 'F12', 14, 1], 0.25,
      ['PrintScreen', 'Impr', 15, 1], ['ScrollLock', 'Arrêt', 16, 1], ['Pause', 'Pause', 17, 1]] },
    { y: 1.25, keys: [['Backquote', '²', 1, 1], ['Digit1', '1', 2, 1], ['Digit2', '2', 3, 1], ['Digit3', '3', 4, 1], ['Digit4', '4', 5, 1],
      ['Digit5', '5', 6, 1], ['Digit6', '6', 7, 1], ['Digit7', '7', 8, 1], ['Digit8', '8', 9, 1], ['Digit9', '9', 10, 1], ['Digit0', '0', 11, 1],
      ['Minus', ')', 12, 1], ['Equal', '=', 13, 1], ['Backspace', '←', 14, 2], 0.25,
      ['Insert', 'Inser', 15, 1], ['Home', '↖', 16, 1], ['PageUp', '⇞', 17, 1], 0.25,
      ['NumLock', 'Verr', 18, 1], ['NumpadDivide', '/', 19, 1], ['NumpadMultiply', '*', 20, 1], ['NumpadSubtract', '-', 21, 1]] },
    { y: 2.25, keys: [['Tab', 'Tab', 1, 1.5], ['KeyQ', 'A', 2, 1], ['KeyW', 'Z', 3, 1], ['KeyE', 'E', 4, 1], ['KeyR', 'R', 5, 1], ['KeyT', 'T', 6, 1],
      ['KeyY', 'Y', 7, 1], ['KeyU', 'U', 8, 1], ['KeyI', 'I', 9, 1], ['KeyO', 'O', 10, 1], ['KeyP', 'P', 11, 1], ['BracketLeft', '^', 12, 1], ['BracketRight', '$', 13, 1],
      1.75, ['Delete', 'Suppr', 15, 1], ['End', 'Fin', 16, 1], ['PageDown', '⇟', 17, 1], 0.25,
      ['Numpad7', '7', 18, 1], ['Numpad8', '8', 19, 1], ['Numpad9', '9', 20, 1], ['NumpadAdd', '+', 21, 1, 2]] },
    { y: 3.25, keys: [['CapsLock', 'Maj', 1, 1.75], ['KeyA', 'Q', 2, 1], ['KeyS', 'S', 3, 1], ['KeyD', 'D', 4, 1], ['KeyF', 'F', 5, 1], ['KeyG', 'G', 6, 1],
      ['KeyH', 'H', 7, 1], ['KeyJ', 'J', 8, 1], ['KeyK', 'K', 9, 1], ['KeyL', 'L', 10, 1], ['Semicolon', 'M', 11, 1], ['Quote', 'ù', 12, 1], ['Backslash', '*', 13, 1],
      ['Enter', '↵', 14, 1.25], 3.5, ['Numpad4', '4', 18, 1], ['Numpad5', '5', 19, 1], ['Numpad6', '6', 20, 1]] },
    { y: 4.25, keys: [['ShiftLeft', '⇧', 1, 1.25], ['IntlBackslash', '<', 2, 1], ['KeyZ', 'W', 3, 1], ['KeyX', 'X', 4, 1], ['KeyC', 'C', 5, 1], ['KeyV', 'V', 6, 1],
      ['KeyB', 'B', 7, 1], ['KeyN', 'N', 8, 1], ['KeyM', ',', 9, 1], ['Comma', ';', 10, 1], ['Period', ':', 11, 1], ['Slash', '!', 12, 1], ['ShiftRight', '⇧', 14, 2.75],
      1.25, ['ArrowUp', '↑', 16, 1], 1.25, ['Numpad1', '1', 18, 1], ['Numpad2', '2', 19, 1], ['Numpad3', '3', 20, 1], ['NumpadEnter', '↵', 21, 1, 2]] },
    { y: 5.25, keys: [['ControlLeft', 'Ctrl', 1, 1.25], ['MetaLeft', 'Win', 2, 1.25], ['AltLeft', 'Alt', 3, 1.25], ['Space', '', 7, 6.25], ['AltRight', 'AltGr', 11, 1.25],
      ['Fn', 'Fn', 12, 1.25], ['ContextMenu', '≣', 13, 1.25], ['ControlRight', 'Ctrl', 14, 1.25], 0.25,
      ['ArrowLeft', '←', 15, 1], ['ArrowDown', '↓', 16, 1], ['ArrowRight', '→', 17, 1], 0.25, ['Numpad0', '0', 19, 2], ['NumpadDecimal', '.', 20, 1]] },
  ];

  const KEYS = [];
  LAYOUT.forEach((line, row) => {
    let left = 0;
    for (const item of line.keys) {
      if (typeof item === 'number') { left += item; continue; }
      const [code, legend, col, w, h = 1] = item;
      const key = { code, legend, row, col, cell: row * COLS + col, left, top: line.y, w, h, x: left + w / 2, y: line.y + h / 2 };
      // The ISO Enter key covers two rows: its upper part is a quarter unit wider on the left.
      if (code === 'Enter') { key.iso = { left: 13.5, top: 2.25, w: 1.5 }; key.y = 3.25; }
      KEYS.push(key);
      left += w;
    }
  });
  KEYS.forEach((key, index) => { key.index = index; });
  const BY_CODE = new Map(KEYS.map((key) => [key.code, key]));

  // ---------------------------------------------------------------- maths and colour

  const clamp = (v, lo = 0, hi = 1) => Math.min(hi, Math.max(lo, v));
  const mix = (a, b, t) => a + (b - a) * t;
  const smooth = (lo, hi, v) => { const t = clamp((v - lo) / (hi - lo)); return t * t * (3 - 2 * t); };
  const mixColor = (a, b, t) => [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)];
  const scale = (c, k) => [c[0] * k, c[1] * k, c[2] * k];
  const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];

  /** Colour ramp: stops are [position, [r, g, b]] in ascending order. */
  function ramp(stops, v) {
    if (v <= stops[0][0]) return stops[0][1];
    for (let i = 1; i < stops.length; i++) {
      if (v <= stops[i][0]) return mixColor(stops[i - 1][1], stops[i][1], (v - stops[i - 1][0]) / (stops[i][0] - stops[i - 1][0]));
    }
    return stops[stops.length - 1][1];
  }

  /** Repeatable pseudo-random number in [0, 1) for a whole number. */
  function hash(n) {
    let h = Math.imul(n ^ 0x9e3779b9, 0x85ebca6b);
    h = Math.imul(h ^ (h >>> 13), 0xc2b2ae35);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
  }

  /** Smooth 3D value noise in [0, 1]. */
  function noise(x, y, z) {
    const xi = Math.floor(x), yi = Math.floor(y), zi = Math.floor(z);
    const f = (t) => t * t * (3 - 2 * t);
    const u = f(x - xi), v = f(y - yi), w = f(z - zi);
    const at = (a, b, c) => hash((xi + a) * 7919 + (yi + b) * 104729 + (zi + c) * 1299709);
    const plane = (c) => mix(mix(at(0, 0, c), at(1, 0, c), u), mix(at(0, 1, c), at(1, 1, c), u), v);
    return mix(plane(0), plane(1), w);
  }

  // ---------------------------------------------------------------- effects
  //
  // create() returns a frame function: frame({ t, dt, presses, params }, set)
  //   t, dt     seconds
  //   presses   [{ key, age }] recent key presses, age in seconds
  //   set(key, [r, g, b])   0 to 255, clamped by the caller

  const FUNCTION_KEYS = Array.from({ length: 12 }, (_, i) => BY_CODE.get('F' + (i + 1)));
  const DIGIT_KEYS = KEYS.filter((k) => k.row === 1 && k.col >= 1 && k.col <= 14);
  const isNumpad = (key) => key.x > 18.5;

  const FIRE = [[0, [6, 0, 0]], [0.25, [90, 6, 0]], [0.5, [225, 38, 0]], [0.75, [255, 85, 0]], [1, [255, 140, 8]]];
  function fire() {
    return ({ t }, set) => {
      for (const k of KEYS) {
        const up = (HEIGHT - k.y) / HEIGHT;
        const tongue = noise(k.x * 0.55, k.y * 0.6 + t * 2.1, t * 0.7);
        const flicker = noise(k.x * 1.3 + 40, k.y * 1.1 + t * 3.6, t * 1.4);
        const breath = 0.12 * Math.sin(t * 0.8 + k.x * 0.3);
        set(k, ramp(FIRE, clamp(1.12 - up * 1.45 + (tongue - 0.45) * 1.25 + (flicker - 0.5) * 0.45 + breath * up)));
      }
    };
  }

  const AURORA = [[0, [20, 255, 110]], [0.45, [0, 225, 165]], [0.75, [70, 90, 255]], [1, [175, 40, 235]]];
  function aurora() {
    return ({ t }, set) => {
      for (const k of KEYS) {
        const up = (HEIGHT - k.y) / HEIGHT;
        const drift = noise(k.x * 0.16, 3, t * 0.12) * 7;
        const fold = 0.5 + 0.5 * Math.sin(k.x * 0.62 + drift + t * 0.35 + up * 0.9);
        const ray = 0.65 + 0.35 * noise(k.x * 1.5 + t * 0.5, k.y * 0.2, t * 0.6);
        const light = Math.pow(fold, 2.2) * ray * (0.55 + 0.45 * noise(k.x * 0.2 + 9, 1, t * 0.2));
        const hue = clamp(up * 0.75 + (noise(k.x * 0.25, 8, t * 0.1) - 0.35) * 0.6);
        set(k, add([0, 5, 16], scale(ramp(AURORA, hue), light * 1.25)));
      }
    };
  }

  function rain() {
    const drops = [];
    let next = 0, seed = 1, boltAt = 3, boltX = 6, double = false;
    const flashAt = (age) => (age > 0 ? smooth(0, 0.09, age) * Math.exp(-age * 4) : 0);
    return ({ t, dt }, set) => {
      next -= dt;
      while (next <= 0) {
        drops.push({ x: hash(seed++) * WIDTH, y: -0.5, v: 5.5 + hash(seed++) * 4, tone: hash(seed++) });
        next += 0.07;
      }
      for (const d of drops) d.y += d.v * dt;
      while (drops.length && drops[0].y > HEIGHT + 6) drops.shift();
      if (t > boltAt + 1.2) { boltAt = t + 0.5 + Math.min(9, -Math.log(1 - hash(seed++)) * 3); boltX = 3 + hash(seed++) * 16; double = hash(seed++) < 1 / 12; }
      // A soft glow that fades out, now and then a second one right after: never a strobe.
      const bolt = Math.max(flashAt(t - boltAt), double ? flashAt(t - boltAt - 0.32) : 0);
      for (const k of KEYS) {
        let light = 0, tone = 0;
        for (const d of drops) {
          if (Math.abs(d.x - k.x) > k.w / 2 + 0.15) continue;
          const behind = d.y - k.y;
          const v = behind < 0 ? smooth(-0.7, 0, behind) : Math.exp(-behind * 1.1);
          if (v > light) { light = v; tone = d.tone; }
        }
        const drop = mixColor([15, 80, 255], [130, 215, 255], light * 0.8 + tone * 0.2);
        const flash = bolt * Math.exp(-Math.abs(k.x - boltX) * 0.16);
        set(k, add(add([0, 4, 16], scale(drop, light)), scale([190, 200, 255], flash)));
      }
    };
  }

  const OCEAN = [[0, [0, 8, 45]], [0.45, [0, 55, 130]], [0.72, [0, 160, 175]], [0.9, [90, 235, 215]], [1, [225, 255, 250]]];
  function ocean() {
    const waves = [];
    let seed = 900, next = 0;
    // Every wave has its own size, slant and speed. Big ones are wider and a little faster.
    const wave = (x) => {
      const size = 0.25 + 0.75 * hash(seed++) ** 1.3;
      return { x, size, speed: 1.9 + size * 0.8 + hash(seed++) * 0.4, slant: (hash(seed++) - 0.5) * 0.7, phase: hash(seed++) * 6.3 };
    };
    const gap = () => 1 + 4.2 * hash(seed++) ** 1.4; // seconds
    for (let x = WIDTH; x > -6; x -= gap() * 2.5) waves.push(wave(x));
    return ({ t, dt }, set) => {
      next -= dt;
      if (next <= 0) { waves.push(wave(-7)); next += gap(); }
      for (const w of waves) w.x += w.speed * dt;
      for (let i = waves.length - 1; i >= 0; i--) if (waves[i].x > WIDTH + 12) waves.splice(i, 1);
      for (const k of KEYS) {
        let calm = 1;
        for (const w of waves) {
          const ahead = k.x - w.x - k.y * w.slant - Math.sin(k.y * 0.75 + t * 0.4 + w.phase) * 0.8;
          const width = ahead > 0 ? 1.1 + w.size * 0.7 : 1.8 + w.size * 2.4; // steep front, long back
          calm *= 1 - w.size * Math.exp(-((ahead / width) ** 2));
        }
        const chop = 0.5 + 0.5 * Math.sin(k.x * 1.15 - k.y * 0.9 - t * 1.9);
        const foam = noise(k.x * 0.9 - t * 0.8, k.y * 0.9, t * 0.5);
        set(k, ramp(OCEAN, clamp((1 - calm) * 0.74 + chop * 0.12 + foam * 0.2)));
      }
    };
  }

  function night() {
    let from = null, seed = 500, nextAt = 2.5;
    return ({ t }, set) => {
      if (!from && t > nextAt) {
        const right = hash(seed++) > 0.5;
        from = { t, x: right ? 1 + hash(seed++) * 6 : 21 - hash(seed++) * 6, y: hash(seed++) * 1.5, vx: (right ? 1 : -1) * 13, vy: 3.6 };
      }
      if (from && t - from.t > 1.8) { from = null; nextAt = t + 3 + hash(seed++) * 5; }
      for (const k of KEYS) {
        const own = hash(k.index * 31 + 7);
        const twinkle = own > 0.45 ? Math.pow(0.5 + 0.5 * Math.sin(t * (0.5 + own * 1.1) + own * 60), 5) : 0;
        const star = mixColor([255, 205, 140], [175, 205, 255], hash(k.index * 17 + 3));
        let c = add(scale([14, 10, 62], 0.55 + 0.45 * noise(k.x * 0.25, k.y * 0.3, t * 0.08)), scale(star, twinkle * 0.85));
        if (from) {
          const age = t - from.t, speed = Math.hypot(from.vx, from.vy);
          const ux = from.vx / speed, uy = from.vy / speed;
          const dx = k.x - (from.x + from.vx * age), dy = k.y - (from.y + from.vy * age);
          const along = dx * ux + dy * uy, across = Math.abs(dx * uy - dy * ux);
          const tail = along > 0 ? Math.exp(-along * 2.5) : Math.exp(along * 0.42);
          c = add(c, scale([255, 250, 235], tail * smooth(0.95, 0.15, across)));
        }
        set(k, c);
      }
    };
  }

  // How far each key is from the border, counted in keys: 0 all around the keyboard.
  const RING = new Map();
  for (let row = 0; row < 6; row++) {
    // the tall keys of the row above count too: numpad + stands between 6 and the border
    const line = KEYS.filter((k) => k.row === row || (k.row === row - 1 && k.h > 1)).sort((a, b) => a.x - b.x);
    line.forEach((k, i) => { if (k.row === row) RING.set(k, Math.min(row, 5 - row, i, line.length - 1 - i)); });
  }

  function projections() {
    const cx = WIDTH / 2, cy = 3.1, DARK = [3, 3, 7], WHITE = [255, 255, 255];
    const EVERY = 0.17, SPEED = 30, HOLD = 1.2, FADE = 0.7, PAUSE = 0.4; // seconds, key widths per second
    const REST = 1; // seconds between two colours crossing the same key: never more than 3 flashes a second, even at 200 %
    const empty = () => KEYS.map(() => ({ color: null, wanted: false, at: 0, bolt: null, crossed: 0 }));
    let bolts = [], cells = empty();
    let seed = 4000, next = 0, full = 0, hue = 0;

    const vivid = () => {
      hue = (hue + 70 + hash(seed++) * 220) % 360; // never close to the previous one
      const channel = (n) => { const k = (n + hue / 60) % 6; return 255 * (1 - clamp(Math.min(k, 4 - k))); };
      return [channel(5), channel(3), channel(1)];
    };
    const shoot = () => {
      const free = KEYS.filter((k) => !cells[k.index].color && !cells[k.index].wanted);
      if (!free.length) return;
      const ring = Math.min(...free.map((k) => RING.get(k)));
      const outer = free.filter((k) => RING.get(k) === ring);
      const key = outer[Math.floor(hash(seed++) * outer.length)];
      const dx = key.x - cx, dy = key.y - cy, length = Math.max(0.01, Math.hypot(dx, dy));
      cells[key.index].wanted = true;
      bolts.push({ key, color: vivid(), ux: dx / length, uy: dy / length, length, gone: 0 });
    };

    return ({ t, dt }, set) => {
      if (cells.every((c) => c.color)) {
        full += dt;
        if (full > HOLD + FADE + PAUSE) { cells = empty(); full = 0; next = 0; }
      } else {
        next -= dt;
        while (next <= 0) { shoot(); next += EVERY; }
      }
      for (const b of bolts) {
        b.gone += SPEED * dt;
        if (b.gone >= b.length) Object.assign(cells[b.key.index], { color: b.color, at: t });
      }
      bolts = bolts.filter((b) => b.gone < b.length);

      const lit = 1 - clamp((full - HOLD) / FADE);
      for (const k of KEYS) {
        const cell = cells[k.index];
        let c = cell.color ? mixColor(DARK, cell.color, lit) : DARK;
        if (cell.color) c = mixColor(c, WHITE, 0.75 * clamp(1 - (t - cell.at) / 0.3)); // arrival
        for (const b of bolts) {
          const x = k.x - cx, y = k.y - cy, along = x * b.ux + y * b.uy, behind = b.gone - along;
          const across = Math.max(0, Math.abs(x * b.uy - y * b.ux) - ((k.w - 1) / 2) * Math.abs(b.uy));
          if (along < -0.6 || across > 0.75 || behind < -0.5) continue;
          if (cell.bolt !== b) {
            if (cell.bolt && t - cell.crossed < REST) continue;
            cell.bolt = b; cell.crossed = t;
          }
          c = mixColor(c, b.color, (behind < 0 ? 1 : Math.exp(-behind * 0.55)) * (1 - across * 0.6));
        }
        set(k, c);
      }
    };
  }

  const LAVA = [[0, [5, 0, 26]], [0.35, [26, 0, 58]], [0.6, [225, 12, 45]], [0.82, [255, 65, 5]], [1, [255, 135, 15]]];
  function lava() {
    const blobs = Array.from({ length: 6 }, (_, i) => ({ x: 1.5 + i * 3.9, p: hash(i + 80) * 6.3, s: 0.22 + hash(i + 90) * 0.2, r: 1.4 + hash(i + 70) * 0.9 }));
    return ({ t }, set) => {
      for (const k of KEYS) {
        let field = 0;
        for (const b of blobs) {
          const bx = b.x + Math.sin(t * b.s * 0.8 + b.p * 2) * 2.1;
          const by = HEIGHT / 2 + Math.sin(t * b.s * 1.7 + b.p) * 3.2;
          field += (b.r * b.r) / ((k.x - bx) ** 2 + (k.y - by) ** 2 + 0.7);
        }
        set(k, ramp(LAVA, smooth(0.35, 2.1, field)));
      }
    };
  }

  /** Rings leaving each pressed key. Also used on top of another effect. */
  function rippleLight(key, presses) {
    let out = [0, 0, 0];
    for (const p of presses) {
      if (p.age > 1.7) continue;
      const radius = p.age * 11;
      const gap = Math.hypot(key.x - p.key.x, key.y - p.key.y) - radius;
      const ring = Math.exp(-gap * gap * 0.75) * Math.pow(1 - p.age / 1.7, 1.4);
      out = add(out, scale(mixColor([190, 240, 255], [0, 120, 255], clamp(p.age * 2.6)), ring));
    }
    return out;
  }
  function ripple() {
    return ({ presses }, set) => {
      for (const k of KEYS) set(k, add([0, 5, 20], rippleLight(k, presses)));
    };
  }

  const HEAT = [[0, [0, 10, 40]], [0.25, [0, 90, 190]], [0.5, [0, 210, 120]], [0.75, [255, 170, 0]], [1, [255, 30, 0]]];
  function heatmap() {
    const heat = new Float32Array(KEYS.length);
    const seen = new WeakSet();
    return ({ dt, presses }, set) => {
      for (const p of presses) {
        if (seen.has(p)) continue;
        seen.add(p);
        for (const k of KEYS) heat[k.index] += 0.42 * Math.exp(-(((k.x - p.key.x) ** 2 + (k.y - p.key.y) ** 2) * 0.9));
      }
      const cool = Math.exp(-dt * 0.16);
      for (const k of KEYS) {
        heat[k.index] = Math.min(1.15, heat[k.index]) * cool;
        set(k, ramp(HEAT, heat[k.index]));
      }
    };
  }

  const TEMPERATURE = [[30, [0, 110, 255]], [50, [0, 215, 150]], [65, [150, 220, 0]], [78, [255, 140, 0]], [90, [255, 15, 0]]];
  function gauge(keys, value, lo, hi, set) {
    const filled = ((value - lo) / (hi - lo)) * keys.length;
    keys.forEach((k, i) => set(k, scale(ramp(TEMPERATURE, value), mix(0.07, 1, clamp(filled - i)))));
  }
  function temperature() {
    return ({ t, params }, set) => {
      const { cpu, gpu } = params;
      const hottest = Math.max(cpu, gpu);
      const alert = hottest >= 85 ? 0.75 + 0.25 * Math.sin(t * 3) : 1;
      for (const k of KEYS) {
        const wave = 0.3 + 0.07 * Math.sin(k.x * 0.4 - t * 0.9);
        set(k, scale(ramp(TEMPERATURE, hottest), wave * alert));
      }
      gauge(FUNCTION_KEYS, cpu, 30, 95, set);
      gauge(DIGIT_KEYS, gpu, 30, 95, set);
    };
  }

  const TEMPO = { bleu: [0, 70, 255], blanc: [235, 235, 225], rouge: [255, 12, 0] };
  function tempo() {
    return ({ t, params }, set) => {
      for (const k of KEYS) {
        const day = isNumpad(k) ? params.tomorrow : params.today;
        const pulse = day === 'rouge' ? 0.72 + 0.28 * Math.sin(t * 1.5) : 0.9 + 0.06 * Math.sin(t * 0.7 + k.x * 0.35);
        set(k, scale(TEMPO[day], pulse * (isNumpad(k) ? 0.55 : 0.85)));
      }
    };
  }

  function timer() {
    return ({ t, params }, set) => {
      const loop = params.duration + 4;
      const elapsed = t % loop;
      const left = clamp(1 - elapsed / params.duration);
      const done = elapsed > params.duration;
      const color = ramp([[0, [255, 20, 0]], [0.3, [255, 130, 0]], [0.6, [40, 220, 80]], [1, [0, 200, 120]]], left);
      const end = done ? 0.5 + 0.5 * Math.sin((elapsed - params.duration) * 4.7 - Math.PI / 2) : 0;
      for (const k of KEYS) set(k, done ? scale([255, 70, 0], 0.08 + end * 0.85) : scale(color, 0.1));
      if (!done) FUNCTION_KEYS.forEach((k, i) => set(k, scale(color, mix(0.05, 1, clamp(left * 12 - i)))));
    };
  }

  const BARS = [[0, [0, 200, 255]], [0.4, [60, 90, 255]], [0.7, [200, 30, 255]], [1, [255, 40, 110]]];
  /** Stand-in for the PC sound: a 118 bpm beat. The real program will read the sound card instead. */
  function fakeSpectrum(t, band) {
    const beat = (t * 118) / 60;
    const kick = Math.exp(-(beat % 1) * 5) * Math.exp(-band * 5);
    const snare = Math.floor(beat) % 2 ? Math.exp(-(beat % 1) * 6) * Math.exp(-((band - 0.45) ** 2) * 16) : 0;
    const hat = Math.exp(-((beat * 2) % 1) * 7) * smooth(0.6, 1, band) * 0.55;
    const melody = noise(band * 7, Math.floor(beat * 2) * 1.7, t * 1.5) * 0.75 * (1 - band * 0.35);
    return clamp(kick + snare * 0.8 + hat + melody * 0.75);
  }
  function equalizer() {
    const level = new Float32Array(23);
    return ({ t, dt }, set) => {
      for (let i = 0; i < level.length; i++) level[i] = Math.max(fakeSpectrum(t, i / 22), level[i] - dt * 1.9);
      for (const k of KEYS) {
        const up = (5 - k.row + 0.5) / 6;
        const v = level[Math.min(22, Math.round(k.x))];
        set(k, add([3, 0, 12], scale(ramp(BARS, up), smooth(up - 0.12, up + 0.06, v))));
      }
    };
  }

  // ---------------------------------------------------------------- mock-ups, not in the program yet

  /** Distance from a point to a key, along the whole length of the wide ones. */
  const near = (k, x, y) => Math.hypot(Math.max(0, Math.abs(x - k.x) - (k.w - 1) / 2), Math.max(0, Math.abs(y - k.y) - (k.h - 1) / 2));
  /** Cuts a long frame into short steps, for the effects that simulate something. */
  const steps = (dt, step) => { const n = Math.max(1, Math.ceil(dt / 0.05)); for (let i = 0; i < n; i++) step(dt / n); };
  const pick = (list, r) => list[Math.floor(r * list.length)];

  function snow() {
    const NIGHT = [0, 3, 20], FLAKE = [130, 205, 255], PILE = [50, 135, 255], N = 24;
    const depth = new Float32Array(N), flakes = [];
    let seed = 11, next = 0, melting = false;
    const step = (dt) => {
      next -= dt;
      if (next <= 0 && !melting) { flakes.push({ x: hash(seed++) * WIDTH, y: -0.6, v: 1.7 + hash(seed++) * 1.1, sway: hash(seed++) * 6 }); next = 0.15; }
      for (const f of flakes) {
        f.y += f.v * dt; f.sway += dt * 1.6;
        const i = Math.min(N - 1, Math.floor(f.x));
        if (f.y > HEIGHT - depth[i]) { f.gone = true; if (!melting) for (const [j, a] of [[i - 1, 0.12], [i, 0.24], [i + 1, 0.12]]) if (j >= 0 && j < N) depth[j] += a; }
      }
      for (let i = flakes.length - 1; i >= 0; i--) if (flakes[i].gone) flakes.splice(i, 1);
      for (let i = 1; i < N; i++) { const slide = (depth[i] - depth[i - 1]) * Math.min(1, dt) * 0.4; depth[i] -= slide; depth[i - 1] += slide; } // the piles level out
      const mean = depth.reduce((a, b) => a + b) / N;
      if (mean > 3.3) melting = true;
      if (melting) { for (let i = 0; i < N; i++) depth[i] = Math.max(0, depth[i] - dt * (0.5 + 0.3 * hash(i))); if (mean < 0.02) melting = false; }
    };
    return ({ t, dt }, set) => {
      steps(dt, step);
      for (const k of KEYS) {
        const cover = clamp(depth[Math.min(N - 1, Math.floor(k.x))] - (HEIGHT - k.y - 0.5));
        let light = 0;
        for (const f of flakes) light = Math.max(light, clamp(1.15 - near(k, f.x + Math.sin(f.sway) * 0.35, f.y)));
        const sparkle = 0.75 + 0.25 * noise(k.x, k.y, t * 0.6);
        set(k, mixColor(mixColor(NIGHT, FLAKE, light * (1 - cover)), PILE, cover * sparkle));
      }
    };
  }

  function fireflies() {
    const GLOW = [185, 255, 10], flies = Array.from({ length: 11 }, (_, i) => ({ i, period: 3.2 + hash(i + 50) * 3.5, shift: hash(i + 80) * 9 }));
    return ({ t }, set) => {
      const now = flies.map((f) => ({
        x: (noise(f.i * 7.3, 1, t * 0.13) * 1.7 - 0.35) * WIDTH, y: (noise(f.i * 5.1, 9, t * 0.16) * 1.7 - 0.35) * HEIGHT,
        light: Math.pow(Math.max(0, Math.sin(((t + f.shift) / f.period) * Math.PI * 2)), 1.6),
      }));
      for (const k of KEYS) {
        let light = 0;
        for (const f of now) light += f.light * Math.exp(-((near(k, f.x, f.y) / 0.85) ** 2));
        const grass = noise(k.x * 0.5 + t * 0.15, k.y * 0.6, t * 0.12);
        set(k, mixColor([0, 5 + grass * 26, 4 + grass * 9], GLOW, clamp(light)));
      }
    };
  }

  function bloom() {
    const PETALS = [[255, 10, 110], [150, 20, 255], [255, 75, 0], [0, 90, 255], [255, 0, 200]], HEART = [255, 175, 0];
    const LIFE = 7.5, flowers = [];
    let seed = 300, next = 0, clock = 0, last = -1;
    const step = (dt) => {
      clock += dt; next -= dt;
      while (flowers.length && clock - flowers[0].born > LIFE) flowers.shift();
      if (next > 0) return;
      const away = (k) => Math.min(9, ...flowers.map((f) => near(f.key, k.x, k.y)));
      const key = Array.from({ length: 8 }, () => pick(KEYS, hash(seed++))).filter((k) => k.w === 1).sort((a, b) => away(b) - away(a))[0];
      next = 1.5;
      if (!key) return;
      last = (last + 1 + Math.floor(hash(seed++) * (PETALS.length - 1))) % PETALS.length;
      flowers.push({ key, color: PETALS[last], born: clock, size: 1.7 + hash(seed++) * 0.9 });
    };
    return ({ t, dt }, set) => {
      steps(dt, step);
      for (const k of KEYS) {
        let c = [0, 9 + 14 * noise(k.x * 0.6, k.y * 0.7, t * 0.15), 3];
        for (const f of flowers) {
          const age = clock - f.born, open = smooth(0.4, 2.4, age) * f.size, fade = 1 - smooth(LIFE - 2.8, LIFE, age);
          const d = Math.hypot(k.x - f.key.x, k.y - f.key.y);
          c = mixColor(c, f.color, clamp((open - d) / 0.7 + 0.2) * smooth(0.4, 1, age) * fade * (d > open + 0.2 ? 0 : 1 - 0.3 * clamp(d / 2.6)));
          if (k === f.key) c = mixColor(c, HEART, smooth(0, 0.6, age) * fade);
        }
        set(k, c);
      }
    };
  }

  // Hour, top of the sky, bottom of the sky.
  const SKY = [[0, [1, 2, 24], [2, 6, 44]], [5, [4, 3, 40], [30, 6, 70]], [6.5, [60, 15, 130], [255, 60, 50]], [8.5, [0, 70, 220], [40, 140, 255]], [13, [0, 85, 255], [0, 150, 255]],
    [18, [0, 60, 210], [60, 110, 230]], [20, [90, 0, 120], [255, 50, 0]], [21.5, [20, 2, 70], [110, 5, 50]], [23, [1, 2, 24], [2, 6, 44]], [24, [1, 2, 24], [2, 6, 44]]];
  function sun() {
    const DAY = 60, tops = SKY.map((s) => [s[0], s[1]]), bottoms = SKY.map((s) => [s[0], s[2]]); // the mock-up runs a day in 60 s
    return ({ t }, set) => {
      const hour = (6 + (t / DAY) * 24) % 24, day = (hour - 6) / 14.5, night = ((hour - 20.5 + 24) % 24) / 9.5;
      const top = ramp(tops, hour), bottom = ramp(bottoms, hour), dark = 1 - clamp(Math.min(Math.abs(hour - 5), Math.abs(hour - 22))) * (hour > 5 && hour < 22 ? 1 : 0);
      const orb = day >= 0 && day <= 1 ? { x: day * WIDTH, y: 6 - Math.sin(day * Math.PI) * 4.9, r: 1.5, c: mixColor([255, 75, 0], [255, 190, 0], smooth(0, 0.6, Math.sin(day * Math.PI))) }
        : { x: night * WIDTH, y: 5.6 - Math.sin(clamp(night) * Math.PI) * 4.4, r: 0.9, c: [110, 170, 255] };
      const edge = day >= 0 && day <= 1 ? smooth(0, 0.05, day) * (1 - smooth(0.95, 1, day)) : smooth(0, 0.08, night) * (1 - smooth(0.92, 1, night));
      for (const k of KEYS) {
        let c = mixColor(top, bottom, smooth(0.1, 1, k.y / HEIGHT));
        const star = hash(k.index * 31 + 7);
        if (star > 0.8) c = add(c, scale([90, 120, 255], dark * (0.45 + 0.45 * Math.sin(t * (0.7 + star) + star * 40))));
        const d = near(k, orb.x, orb.y);
        c = mixColor(c, orb.c, clamp(Math.exp(-((d / orb.r) ** 2)) * edge + (orb.r > 1 ? 0.3 * Math.exp(-d / 3) * edge : 0)));
        set(k, c);
      }
    };
  }

  function inks() {
    const INKS = [[0, 170, 255], [255, 0, 120], [255, 150, 0], [120, 20, 255], [0, 230, 90]], drops = [];
    let seed = 700, next = 0, clock = 0, last = 0;
    const step = (dt) => {
      clock += dt; next -= dt;
      while (drops.length && clock - drops[0].born > 13) drops.shift();
      if (next > 0) return;
      last = (last + 1 + Math.floor(hash(seed++) * (INKS.length - 1))) % INKS.length;
      drops.push({ x: 1 + hash(seed++) * (WIDTH - 2), y: 0.8 + hash(seed++) * (HEIGHT - 1.6), color: INKS[last], born: clock, amount: 0.8 + hash(seed++) * 0.7 });
      next = 1 + hash(seed++) * 1.1;
    };
    return ({ t, dt }, set) => {
      steps(dt, step);
      for (const k of KEYS) {
        const x = k.x + (noise(k.x * 0.35, k.y * 0.5, t * 0.16) - 0.5) * 3.2, y = k.y + (noise(k.x * 0.35 + 30, k.y * 0.5, t * 0.16) - 0.5) * 2.4;
        let sum = 0, c = [0, 0, 0];
        for (const d of drops) {
          const age = clock - d.born, spread = 0.5 + age * 0.85;
          const ink = smooth(0, 0.35, age) * d.amount * Math.min(1.3, 2.6 / (1 + spread)) * Math.exp(-((x - d.x) ** 2 + (y - d.y) ** 2) / (1.6 * spread)) * (1 - smooth(9, 13, age));
          sum += ink; c = add(c, scale(d.color, ink));
        }
        c = sum > 0 ? scale(c, 1 / sum) : c;
        const grey = Math.min(...c) * 0.8; // two inks mixed stay bright, not muddy
        set(k, mixColor([0, 2, 14], c.map((v) => v - grey), clamp(sum * 1.25)));
      }
    };
  }

  function fireworks() {
    const COLORS = [[255, 120, 0], [0, 255, 70], [0, 160, 255], [170, 30, 255], [255, 0, 140], [255, 180, 0]], shots = [], space = BY_CODE.get('Space');
    let seed = 900, next = 0, last = 0;
    const RISE = 0.75;
    const step = (dt) => {
      next -= dt;
      if (next <= 0) {
        last = (last + 1 + Math.floor(hash(seed++) * (COLORS.length - 1))) % COLORS.length;
        shots.push({ age: 0, x: 2.5 + hash(seed++) * (WIDTH - 5), y: 1.3 + hash(seed++) * 1.8, color: COLORS[last], sparks: null });
        next = hash(seed++) < 0.25 ? 0.45 : 1.5 + hash(seed++) * 0.9;
      }
      for (const s of shots) {
        s.age += dt;
        if (s.age > RISE && !s.sparks) s.sparks = Array.from({ length: 16 }, (_, i) => { const a = (i / 16) * Math.PI * 2, v = i % 2 ? 7.5 : 4.5; return { x: s.x, y: s.y, vx: Math.cos(a) * v, vy: Math.sin(a) * v * 0.8 }; });
        for (const p of s.sparks || []) { const drag = Math.exp(-dt * 2.4); p.vx *= drag; p.vy = p.vy * drag + 2.6 * dt; p.x += p.vx * dt; p.y += p.vy * dt; }
      }
      while (shots.length && shots[0].age > RISE + 2.4) shots.shift();
    };
    return ({ dt }, set) => {
      steps(dt, step);
      for (const k of KEYS) {
        let c = [1, 1, 12];
        for (const s of shots) {
          if (!s.sparks) {
            const p = s.age / RISE, e = 1 - (1 - p) ** 1.6, x = mix(space.x, s.x, e), y = mix(space.y, s.y, e);
            c = mixColor(c, [255, 150, 20], Math.exp(-((near(k, x, y) / 0.6) ** 2)) * 0.9);
            continue;
          }
          const age = s.age - RISE, fade = 1 - smooth(0.7, 2.3, age);
          let light = Math.exp(-((near(k, s.x, s.y) / (0.9 + age * 2)) ** 2)) * Math.exp(-age * 3);
          for (const p of s.sparks) light += 0.75 * Math.exp(-((near(k, p.x, p.y) / 0.6) ** 2));
          c = mixColor(c, s.color, clamp(light) * fade);
        }
        set(k, c);
      }
    };
  }

  const EFFECTS = [
    { id: 'neige', name: 'Neige', group: 'essai', create: snow, text: 'Des flocons bleutés tombent et s’accumulent sur les rangées du bas, puis tout fond et ça recommence.' },
    { id: 'lucioles', name: 'Lucioles', group: 'essai', create: fireflies, text: 'Des points jaune-vert se promènent dans l’herbe sombre et s’allument doucement, chacun à son rythme.' },
    { id: 'floraison', name: 'Floraison', group: 'essai', create: bloom, text: 'Des fleurs s’ouvrent au hasard, étalent leurs pétales, puis fanent pendant que d’autres éclosent.' },
    { id: 'soleil', name: 'Course du soleil', group: 'essai', create: sun, text: 'Le ciel suit l’heure : aube, plein jour, coucher, puis nuit avec la lune et les étoiles.' },
    { id: 'encres', name: 'Encres', group: 'essai', create: inks, text: 'Des gouttes de couleur tombent dans une eau sombre, s’étalent et se mélangent.' },
    { id: 'artifice', name: 'Feu d’artifice', group: 'essai', create: fireworks, text: 'Une fusée monte de la barre d’espace, éclate en cercle coloré et retombe en étincelles.' },
    { id: 'feu', name: 'Feu de camp', group: 'ambiance', create: fire, text: 'Des flammes montent de la barre d’espace et s’éteignent vers les touches F.' },
    { id: 'aurore', name: 'Aurore boréale', group: 'ambiance', create: aurora, text: 'Des voiles verts et violets glissent lentement sur un fond de nuit.' },
    { id: 'pluie', name: 'Pluie d’orage', group: 'ambiance', create: rain, text: 'Des gouttes tombent de haut en bas. De temps en temps, un éclair doux.' },
    { id: 'ocean', name: 'Océan', group: 'ambiance', create: ocean, text: 'La houle traverse le clavier, avec un peu d’écume sur les crêtes.' },
    { id: 'nuit', name: 'Nuit étoilée', group: 'ambiance', create: night, text: 'Les touches scintillent une à une, et une étoile filante passe parfois. Le plus discret du lot.' },
    { id: 'lave', name: 'Lampe à lave', group: 'ambiance', create: lava, text: 'De grosses bulles rouges et orange montent, se rejoignent et se séparent.' },
    { id: 'projections', name: 'Projections', group: 'ambiance', create: projections, text: 'Des couleurs au hasard partent du centre et allument les touches une à une, des bords vers le milieu.' },
    { id: 'ondulation', name: 'Ondulation', group: 'frappe', create: ripple, reactive: true, text: 'Chaque touche enfoncée lance un cercle de lumière, comme un caillou dans l’eau.' },
    { id: 'chaleur', name: 'Traces de chaleur', group: 'frappe', create: heatmap, reactive: true, text: 'Les touches que tu utilises chauffent du bleu au rouge, puis refroidissent.' },
    { id: 'temperature', name: 'Température du PC', group: 'utile', create: temperature, text: 'Jauge du processeur sur les touches F, de la carte graphique sur les chiffres. Le reste prend la couleur du plus chaud.' },
    { id: 'tempo', name: 'Jour Tempo', group: 'utile', create: tempo, text: 'Le clavier prend la couleur EDF du jour, le pavé numérique celle de demain. Le rouge respire pour qu’on le remarque.' },
    { id: 'minuteur', name: 'Minuteur', group: 'utile', create: timer, text: 'Les touches F s’éteignent une à une jusqu’à la fin, puis tout le clavier pulse en orange.' },
    { id: 'egaliseur', name: 'Égaliseur', group: 'musique', create: equalizer, text: 'Les graves à gauche, les aigus à droite. Ici, le rythme est simulé ; le vrai programme écoutera le son du PC.' },
  ];

  root.Luminator = { ROWS, COLS, WIDTH, HEIGHT, KEYS, BY_CODE, EFFECTS, rippleLight };
})(globalThis);
