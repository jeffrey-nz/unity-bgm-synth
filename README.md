# unity-bgm-synth

Procedural **background-music synthesiser** for Unity, extracted from the *maze*
game.

- Generates looping `AudioClip`s from additive-sine oscillators — each track is
  a distinct chord progression + bass + melody.
- **Zero external assets, zero native plugins.** Pure PCM, runs on every
  platform Unity supports.
- `BgmSynth` is a static class in the `BgmSynth.Runtime` assembly. Pair it with
  your own player/`MonoBehaviour` for scene wiring (the maze game uses a
  `BgmPlayer` that rotates the generated clips per game state).

## API

```csharp
AudioClip[] menu   = BgmSynth.GenerateMenu();    // 2 clips per context
AudioClip[] town   = BgmSynth.GenerateTown();
AudioClip[] forest = BgmSynth.GenerateForest();
```

## Use as a submodule

```
git submodule add https://github.com/jeffrey-nz/unity-bgm-synth.git Assets/BgmSynth
```

Then reference the `BgmSynth.Runtime` assembly from your own `.asmdef`.

## Licence

MIT: see [LICENSE](LICENSE).
