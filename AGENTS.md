# Luminator — agent guide

Tray program (.NET 10, WPF window + WinForms icon) that lights a Razer Ornata Chroma over USB.

- **An effect exists twice**: `preview/effects.js` (page) and `src/Luminator.Core/Effects` (program). Change both, then
  run `node tests/Luminator.Core.Tests/Golden/make-golden.mjs` and `dotnet test Luminator.slnx`.
- **Never send colours through the Chroma SDK**: 4.0.1 returns success and the keys stay black. `SynapseHold` opens an
  empty SDK session only to make Synapse stop drawing.
- **USB**: write volatile colour frames only, nothing that is stored in the keyboard. OpenRazer is GPL: use its protocol
  facts, never its code.
- **One report at a time**: the keyboard needs about 1 ms per report. `OrnataUsb.Send` waits for its answer; sending the
  seven reports of a frame in a row makes the picture jerk, without any error.
- **The engine thread stays at the Highest priority**: at 100 % CPU a normal thread took up to 440 ms per frame. Measure
  with `tools/Luminator.Play` after touching the engine.
- **Keys**: Raw Input, only while an effect needs it; never store, log or send a key.
- **Flashes** (end of the timer, lightning): always under 3 per second, never red, because of photosensitive epilepsy.
- **No keyboard shortcut** in the program for now (the owner's decision).
- **Window**: `Drawing/` turns one colour per key into light (keyboard, room, themes); every control takes its colour from
  `MainWindow.Lit`. It must stay opaque (`GlassFrameThickness` 0,0,0,1): with a full glass frame, single pixels showed what
  was behind it. Look at captures at 736x620, 1176x800, 1240x900 and maximized, and at CPU use (about 20 % of a core).
- Tests and trials: set `LUMINATOR_DATA` to a temporary folder so the real settings stay untouched.
- From the Claude desktop app, writes to `%APPDATA%` and HKCU land in a private copy: start the real program from the
  user's terminal.
- The code is public: no personal information. UI text in French, code and commits in English.
