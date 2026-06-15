using System;
using UnityEngine;

/// Pure-PCM background music synthesiser. Generates looping AudioClips from
/// additive-sine oscillators — zero external assets, zero native plugins,
/// runs on every platform Unity supports.
///
/// Each context is a distinct chord progression + bass + melody with two seeds
/// so BgmPlayer can rotate through genuinely different-sounding tracks.
public static class BgmSynth
{
    const int SR = 44100;

    // 2 clips per theme — one per context. Gives genuine harmonic variety
    // (different key, progression, tempo) without doubling startup cost.
    public static AudioClip[] GenerateMenu()
        => new[] { Build(MenuCtx(),   "bgm_menu_0",   0),
                   Build(MenuCtx2(),  "bgm_menu_1",   0) };

    public static AudioClip[] GenerateTown()
        => new[] { Build(TownCtx(),   "bgm_town_0",   0),
                   Build(TownCtx2(),  "bgm_town_1",   0) };

    public static AudioClip[] GenerateForest()
        => new[] { Build(ForestCtx(), "bgm_forest_0", 0),
                   Build(ForestCtx2(),"bgm_forest_1", 0) };

    // ── Threaded synthesis ───────────────────────────────────────────────────
    // The PCM math (Synth) is pure managed code with no Unity API, so it is safe to
    // run on a worker thread. Only ToClip touches the AudioClip API (main thread).
    // This split lets BgmPlayer synthesise off-thread instead of hanging the main
    // thread for seconds — the old Generate*() path ran a full track set per frame.

    public readonly struct Sample
    {
        public readonly string  Name;
        public readonly float[] Pcm;
        public Sample(string name, float[] pcm) { Name = name; Pcm = pcm; }
    }

    public static Sample[] SynthMenu()
        => new[] { Synth(MenuCtx(),   "bgm_menu_0",   0), Synth(MenuCtx2(),  "bgm_menu_1",   0) };

    public static Sample[] SynthTown()
        => new[] { Synth(TownCtx(),   "bgm_town_0",   0), Synth(TownCtx2(),  "bgm_town_1",   0) };

    public static Sample[] SynthForest()
        => new[] { Synth(ForestCtx(), "bgm_forest_0", 0), Synth(ForestCtx2(),"bgm_forest_1", 0) };

    /// <summary>Wrap synthesised PCM into an AudioClip. MAIN THREAD ONLY.</summary>
    public static AudioClip ToClip(in Sample s)
    {
        var clip = AudioClip.Create(s.Name, s.Pcm.Length, 1, SR, false);
        clip.SetData(s.Pcm, 0);
        return clip;
    }

    // ── Context descriptors ─────────────────────────────────────────────────

    struct Ctx
    {
        public float Bpm;
        public int   Bars;
        public int[] Bass;    // MIDI root per bar
        public int[][] Pad;   // chord MIDI notes per bar [bar][voice 0..2]
        public int[][] Mel;   // melody MIDI per beat-in-bar (-1 = rest)
        public float BV, PV, MV, DV;   // bass/pad/melody/drum volume
        public bool March, Shuffle;
    }

    // ── Menu ────────────────────────────────────────────────────────────────

    // D minor — slow orchestral overture, 8 bars @ 60 BPM ≈ 32 s
    static Ctx MenuCtx() => new Ctx {
        Bpm = 60f, Bars = 8,
        Bass = new[] { 50, 46, 53, 57,  55, 46, 53, 48 },
        Pad  = new[] {
            new[]{62,65,69}, new[]{58,62,65}, new[]{65,69,72}, new[]{69,72,76},
            new[]{67,70,74}, new[]{58,62,65}, new[]{65,69,72}, new[]{60,64,67},
        },
        Mel  = new[] {
            new[]{-1,69,-1,72}, new[]{-1,70,-1,65}, new[]{-1,69,-1,67}, new[]{-1,72,-1,74},
            new[]{-1,67,-1,70}, new[]{-1,70,-1,65}, new[]{-1,69,-1,67}, new[]{-1,72,-1,64},
        },
        BV=0.22f, PV=0.28f, MV=0.18f, DV=0f, March=false, Shuffle=false,
    };

    // F major — majestic grand overture, 8 bars @ 56 BPM ≈ 34 s
    static Ctx MenuCtx2() => new Ctx {
        Bpm = 56f, Bars = 8,
        Bass = new[] { 53, 46, 48, 53,  50, 46, 48, 53 },
        Pad  = new[] {
            new[]{65,69,72}, new[]{58,62,65}, new[]{60,64,67}, new[]{65,69,72},
            new[]{62,65,69}, new[]{58,62,65}, new[]{60,64,67}, new[]{65,69,72},
        },
        Mel  = new[] {
            new[]{-1,72,-1,77}, new[]{-1,79,-1,77}, new[]{-1,72,-1,76}, new[]{-1,77,-1,-1},
            new[]{-1,74,-1,77}, new[]{-1,82,-1,79}, new[]{-1,76,-1,79}, new[]{-1,77,-1,-1},
        },
        BV=0.24f, PV=0.32f, MV=0.20f, DV=0f, March=false, Shuffle=false,
    };

    // ── Town ────────────────────────────────────────────────────────────────

    // G major — ceremonial march, 8 bars @ 96 BPM ≈ 20 s
    static Ctx TownCtx() => new Ctx {
        Bpm = 96f, Bars = 8,
        Bass = new[] { 55, 48, 50, 55,  52, 48, 50, 55 },
        Pad  = new[] {
            new[]{67,71,74}, new[]{60,64,67}, new[]{62,66,69}, new[]{67,71,74},
            new[]{64,67,71}, new[]{60,64,67}, new[]{62,66,69}, new[]{67,71,74},
        },
        Mel  = new[] {
            new[]{79,74,76,74}, new[]{72,74,72,69}, new[]{74,71,69,66}, new[]{67,69,71,72},
            new[]{76,74,71,69}, new[]{72,71,69,67}, new[]{69,71,72,74}, new[]{74,72,-1,-1},
        },
        BV=0.36f, PV=0.26f, MV=0.25f, DV=0.20f, March=true, Shuffle=false,
    };

    // F major — merry cobblestone, 8 bars @ 92 BPM ≈ 21 s
    static Ctx TownCtx2() => new Ctx {
        Bpm = 92f, Bars = 8,
        Bass = new[] { 53, 46, 48, 53,  50, 46, 48, 53 },
        Pad  = new[] {
            new[]{65,69,72}, new[]{58,62,65}, new[]{60,64,67}, new[]{65,69,72},
            new[]{62,65,69}, new[]{58,62,65}, new[]{60,64,67}, new[]{65,69,72},
        },
        Mel  = new[] {
            new[]{81,79,77,-1}, new[]{82,81,79,-1}, new[]{79,77,76,-1}, new[]{77,79,81,-1},
            new[]{81,79,-1,77}, new[]{82,-1,81,79}, new[]{77,79,81,-1}, new[]{77,-1,-1,-1},
        },
        BV=0.33f, PV=0.25f, MV=0.25f, DV=0.18f, March=false, Shuffle=false,
    };

    // ── Forest ──────────────────────────────────────────────────────────────

    // A minor — pastoral, 8 bars @ 72 BPM ≈ 27 s
    static Ctx ForestCtx() => new Ctx {
        Bpm = 72f, Bars = 8,
        Bass = new[] { 57, 53, 48, 55,  57, 52, 53, 55 },
        Pad  = new[] {
            new[]{69,72,76}, new[]{65,69,72}, new[]{60,64,67}, new[]{67,71,74},
            new[]{69,72,76}, new[]{64,67,71}, new[]{65,69,72}, new[]{67,71,74},
        },
        Mel  = new[] {
            new[]{-1,76,-1,72}, new[]{-1,72,-1,69}, new[]{-1,67,-1,64}, new[]{-1,71,-1,74},
            new[]{-1,76,-1,72}, new[]{-1,71,-1,67}, new[]{-1,69,-1,72}, new[]{-1,71,-1,-1},
        },
        BV=0.24f, PV=0.34f, MV=0.15f, DV=0.09f, March=false, Shuffle=true,
    };

    // E minor — silver stream, mystical, 8 bars @ 66 BPM ≈ 29 s
    static Ctx ForestCtx2() => new Ctx {
        Bpm = 66f, Bars = 8,
        Bass = new[] { 52, 45, 48, 43,  52, 48, 47, 52 },
        Pad  = new[] {
            new[]{64,67,71}, new[]{57,60,64}, new[]{60,64,67}, new[]{67,71,74},
            new[]{64,67,71}, new[]{60,64,67}, new[]{59,62,66}, new[]{64,67,71},
        },
        Mel  = new[] {
            new[]{-1,83,-1,79}, new[]{-1,81,-1,76}, new[]{-1,79,-1,72}, new[]{-1,74,-1,76},
            new[]{-1,83,-1,81}, new[]{-1,79,-1,76}, new[]{-1,78,-1,74}, new[]{-1,71,-1,-1},
        },
        BV=0.22f, PV=0.36f, MV=0.14f, DV=0.06f, March=false, Shuffle=true,
    };

    // ── Core synthesis ──────────────────────────────────────────────────────

    // Main-thread convenience wrapper (kept for any direct Generate*() callers).
    static AudioClip Build(Ctx c, string name, int seed) => ToClip(Synth(c, name, seed));

    // Pure-math PCM synthesis — NO Unity API, safe to run on a worker thread.
    static Sample Synth(Ctx c, string name, int seed)
    {
        float spb   = 60f / c.Bpm;        // seconds per beat
        float spbar = spb * 4f;            // seconds per bar (4/4)
        int   total = (int)(c.Bars * spbar * SR);
        var   buf   = new float[total];

        // Phase accumulators (kept in [0,1); wrapping avoids float precision drift)
        double bassP = 0, pad0P = 0, pad1P = 0, pad2P = 0, mel0P = 0, mel1P = 0;

        int   lastBar = -1, lastBeat = -1, lastHalf = -1;
        float curBassF = 0f;
        int[] curChord = null;
        int   curMelM = -1, prevMelM = -1;
        int   kickAge = int.MaxValue / 2, snareAge = int.MaxValue / 2, hatAge = int.MaxValue / 2;
        var   rng = new System.Random(seed * 9871 + 3);

        for (int si = 0; si < total; si++)
        {
            float t     = (float)si / SR;
            int   ibar  = (int)(t / spbar);
            int   bar   = ibar % c.Bars;
            float barT  = t - ibar * spbar;
            int   ibeat = (int)(t / spb);
            int   beat4 = ibeat % 4;
            float beatT = t - ibeat * spb;
            int   ihalf = (int)(t / (spb * 0.5f));

            // ── Boundary events ──────────────────────────────────────────────
            if (bar != lastBar)
            {
                curBassF = MidiHz(c.Bass[bar]);
                curChord = c.Pad[bar];
                lastBar  = bar;
            }

            if (ibeat != lastBeat)
            {
                prevMelM = curMelM;
                curMelM  = beat4 < c.Mel[bar].Length ? c.Mel[bar][beat4] : -1;
                if (curMelM > 0 && curMelM != prevMelM) { mel0P = 0; mel1P = 0; }

                if (c.March)
                {
                    if (beat4 == 0 || beat4 == 2) kickAge  = 0;
                    if (beat4 == 1 || beat4 == 3) snareAge = 0;
                }
                else if (c.Shuffle)
                {
                    if (beat4 == 0) kickAge  = 0;
                    if (beat4 == 2) snareAge = 0;
                }
                lastBeat = ibeat;
            }

            if (ihalf != lastHalf) { hatAge = 0; lastHalf = ihalf; }

            // ── Phase advance ────────────────────────────────────────────────
            bassP += curBassF / SR; if (bassP >= 1.0) bassP -= 1.0;

            if (curChord != null)
            {
                if (curChord.Length > 0) { pad0P += MidiHz(curChord[0]) * 1.0000 / SR; if (pad0P >= 1) pad0P -= 1; }
                if (curChord.Length > 1) { pad1P += MidiHz(curChord[1]) * 1.0007 / SR; if (pad1P >= 1) pad1P -= 1; }
                if (curChord.Length > 2) { pad2P += MidiHz(curChord[2]) * 0.9994 / SR; if (pad2P >= 1) pad2P -= 1; }
            }

            if (curMelM > 0)
            {
                float mf  = MidiHz(curMelM);
                float vib = t > 0.15f ? 0.006f * (float)Math.Sin(t * Math.PI * 11.0) : 0f;
                mel0P += mf * (1.0 + vib) / SR;       if (mel0P >= 1) mel0P -= 1;
                mel1P += mf * 2.0 * (1.0 + vib) / SR; if (mel1P >= 1) mel1P -= 1;
            }

            // ── Bass ─────────────────────────────────────────────────────────
            float bEnv = barT < 0.018f ? barT / 0.018f
                       : barT > spbar - 0.10f ? (spbar - barT) / 0.10f : 1f;
            if (c.March) bEnv *= 0.65f + 0.35f * Mathf.Exp(-beatT * 18f);

            float bass = ((float)Math.Sin(bassP * Math.PI * 2)
                        + (float)Math.Sin(bassP * Math.PI * 4) * (c.March ? 0.38f : 0.26f)) * bEnv * c.BV;

            // ── Pad ──────────────────────────────────────────────────────────
            float pEnv = Mathf.Clamp01(barT / 0.45f) * Mathf.Clamp01((spbar - barT) / 0.12f);
            float pad  = 0f;
            if (curChord != null)
            {
                int n = curChord.Length;
                if (n > 0) pad += (float)Math.Sin(pad0P * Math.PI * 2) / n;
                if (n > 1) pad += (float)Math.Sin(pad1P * Math.PI * 2) / n;
                if (n > 2) pad += (float)Math.Sin(pad2P * Math.PI * 2) / n;
            }
            pad *= pEnv * c.PV;

            // ── Melody ───────────────────────────────────────────────────────
            float mel = 0f;
            if (curMelM > 0)
            {
                float mAtt = Mathf.Clamp01(beatT / 0.025f);
                float mRel = Mathf.Clamp01((spb * 0.88f - beatT) / 0.06f);
                mel = ((float)Math.Sin(mel0P * Math.PI * 2)
                     + (float)Math.Sin(mel1P * Math.PI * 2) * 0.14f) * mAtt * mRel * c.MV;
            }

            // ── Drums ────────────────────────────────────────────────────────
            float drm = 0f;
            if (c.DV > 0)
            {
                float kDt = kickAge  / (float)SR; kickAge++;
                float sDt = snareAge / (float)SR; snareAge++;
                float hDt = hatAge   / (float)SR; hatAge++;

                float kick  = kDt < 0.18f
                    ? (float)Math.Sin(Math.PI * 2 * Mathf.Lerp(130f, 48f, kDt / 0.18f) * kDt)
                      * Mathf.Exp(-kDt * 22f) : 0f;
                float snare = sDt < 0.11f
                    ? (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-sDt * 30f) * 0.65f : 0f;
                float hat   = hDt < 0.028f
                    ? (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-hDt * 95f) * 0.38f : 0f;

                drm = (kick * 0.55f + snare * 0.28f + hat * 0.22f) * c.DV;
            }

            buf[si] = Mathf.Clamp(bass + pad + mel + drm, -0.92f, 0.92f);
        }

        // Fade in 0.35 s and out 0.7 s — masks loop-point transients
        int fadeIn  = (int)(SR * 0.35f);
        int fadeOut = (int)(SR * 0.70f);
        for (int i = 0; i < fadeIn  && i < total; i++) buf[i]             *= (float)i / fadeIn;
        for (int i = 0; i < fadeOut && i < total; i++) buf[total - 1 - i] *= (float)i / fadeOut;

        return new Sample(name, buf);
    }

    static float MidiHz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
}
