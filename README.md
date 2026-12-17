# unity-bgm-synth

Procedural **background-music synthesiser** for Unity, extracted from the *maze*
game.

- Generates looping `AudioClip`s from additive-sine oscillators — each track is
  a distinct chord progression + bass + melody.
- **Zero external assets, zero native plugins.** Pure PCM, runs on every
  platform Unity supports.
- `BgmSynthEngine` is a class in the `BgmSynth.Runtime` assembly. It holds the
  synthesis only: each game supplies its own tracks (chord progressions, tempos,
  mixes) and pairs the engine with its own player/`MonoBehaviour` for scene
  wiring (the maze game uses a `BgmPlayer` that rotates the generated clips per
  game state).

## API

```csharp
var engine = new BgmSynthEngine(44100);          // sample rate of the clips

var track = new BgmSynthEngine.Ctx
{
    Bpm   = 96f,
    Bars  = 4,
    Bass  = new[] { 48, 53, 55, 48 },             // MIDI root per bar
    Pad   = new[] {                               // chord per bar, up to 3 notes
        new[] { 60, 64, 67 }, new[] { 65, 69, 72 },
        new[] { 67, 71, 74 }, new[] { 60, 64, 67 } },
    Mel   = new[] {                               // melody per beat, -1 = rest
        new[] { 72, -1, 76, -1 }, new[] { 77, 76, 74, -1 },
        new[] { 74, -1, 71, -1 }, new[] { 72, -1, -1, -1 } },
    BV = 0.25f, PV = 0.18f, MV = 0.15f, DV = 0.2f, // bass/pad/melody/drum volume
    Drums = DrumPattern.March,                    // None, March or Shuffle
};

// Main thread: synthesise and wrap in one call.
AudioClip clip = engine.Build(track, "town", seed: 1);

// Or synthesise on a worker thread and wrap on the main thread.
BgmSynthEngine.Sample pcm = engine.Synth(track, "town", seed: 1);   // any thread
AudioClip later = engine.ToClip(pcm);                                // main thread only
```

The numbers above are only an example of the shape; `Bass`, `Pad` and `Mel`
each need one entry per bar.

## Use as a submodule

```
git submodule add https://github.com/jeffrey-nz/unity-bgm-synth.git Assets/BgmSynth
```

Then reference the `BgmSynth.Runtime` assembly from your own `.asmdef`.

## Licence

MIT: see [LICENSE](LICENSE).
