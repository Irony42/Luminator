// Records reference frames from preview/effects.js, to check that the C# effects draw the same colours.
//   node tests/Luminator.Core.Tests/Golden/make-golden.mjs
import { writeFileSync } from 'node:fs';
import '../../../preview/effects.js';

const { EFFECTS, KEYS, BY_CODE } = globalThis.Luminator;
const FPS = 60, FRAMES = 1300, KEPT = [0, 1, 45, 190, 300, 1160, 1233, 1299]; // the rain: 190 is in the first lightning, 1233 in a double one
const TYPED = { 30: 'KeyA', 42: 'Space', 280: 'KeyJ', 290: 'Enter', 455: 'Numpad5', 1290: 'KeyA' };
const wanted = ['feu', 'aurore', 'pluie', 'ocean', 'nuit', 'lave', 'projections', 'chaleur', 'egaliseur'];

const golden = { fps: FPS, frames: FRAMES, typed: TYPED, keys: KEYS.map((k) => [k.code, k.legend, k.row, k.col, k.x, k.y, k.w]), effects: {} };
for (const id of wanted) {
  const frame = EFFECTS.find((e) => e.id === id).create();
  const kept = {};
  let t = 0, presses = [];
  for (let i = 0; i < FRAMES; i++) {
    const dt = 1 / FPS;
    for (const p of presses) p.age += dt;
    presses = presses.filter((p) => p.age <= 2);
    if (TYPED[i]) presses.push({ key: BY_CODE.get(TYPED[i]), age: 0 });
    t += dt;
    const out = [];
    frame({ t, dt, presses, params: {} }, (key, c) => { out[key.index] = c.map((v) => Math.round(v * 100) / 100); });
    if (KEPT.includes(i)) kept[i] = out.flat();
  }
  golden.effects[id] = kept;
}
writeFileSync(new URL('golden.json', import.meta.url), JSON.stringify(golden));
