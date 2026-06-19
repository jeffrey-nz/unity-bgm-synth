using System;
using UnityEngine;

/// Drum/rhythm feel for a track. The engine reads this off each Ctx instead of
/// the old per-game March/Shuffle/Dance booleans.
public enum DrumPattern { None, March, Shuffle }

/// Pure-PCM background-music synthesis engine, shared by every game that consumes
/// the unity-bgm-synth submodule. Generates looping PCM from additive-sine
/// oscillators — zero asset files, zero native plugins, runs on every platform.
///
/// The engine is the generic algorithm only; each game supplies its own contexts
/// (chord progressions, tempos, mixes) and constructs the engine with its own
/// sample rate. The synthesis tuning (envelopes, drum voicing, fades) is shared.
public sealed class BgmSynthEngine
{
    readonly int _sr;
    public BgmSynthEngine(int sampleRate) { _sr = sampleRate; }

    // ── Track descriptor ─────────────────────────────────────────────────────
    public struct Ctx
    {
        public float Bpm;
        public int   Bars;
        public int[] Bass;    // MIDI root per bar
        public int[][] Pad;   // chord MIDI notes per bar [bar][voice 0..2]
        public int[][] Mel;   // melody MIDI per beat-in-bar (-1 = rest)
        public float BV, PV, MV, DV;   // bass/pad/melody/drum volume
        public DrumPattern Drums;
    }

    // ── Threaded synthesis ───────────────────────────────────────────────────
    // Synth is pure managed math (no Unity API) so it is safe on a worker thread;
    // only ToClip touches the AudioClip API (main thread). Games that want to
    // synthesise off-thread call Synth on a worker, then ToClip on the main thread.
    public readonly struct Sample
    {
        public readonly string  Name;
        public readonly float[] Pcm;
        public Sample(string name, float[] pcm) { Name = name; Pcm = pcm; }
    }

    /// <summary>Wrap synthesised PCM into an AudioClip. MAIN THREAD ONLY.</summary>
    public AudioClip ToClip(in Sample s)
    {
        var clip = AudioClip.Create(s.Name, s.Pcm.Length, 1, _sr, false);
        clip.SetData(s.Pcm, 0);
        return clip;
    }

    /// <summary>Main-thread convenience: synthesise + wrap in one call.</summary>
    public AudioClip Build(Ctx c, string name, int seed) => ToClip(Synth(c, name, seed));

    // ── Core synthesis ───────────────────────────────────────────────────────
    // Pure-math PCM synthesis — NO Unity AudioClip API, safe on a worker thread.
    public Sample Synth(Ctx c, string name, int seed)
    {
        int sr = _sr;
        bool accent = c.Drums == DrumPattern.March;   // March-style accented feel

        float spb   = 60f / c.Bpm;        // seconds per beat
        float spbar = spb * 4f;            // seconds per bar (4/4)
        int   total = (int)(c.Bars * spbar * sr);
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
            float t     = (float)si / sr;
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

                if (c.Drums == DrumPattern.March)
                {
                    if (beat4 == 0 || beat4 == 2) kickAge  = 0;
                    if (beat4 == 1 || beat4 == 3) snareAge = 0;
                }
                else if (c.Drums == DrumPattern.Shuffle)
                {
                    if (beat4 == 0) kickAge  = 0;
                    if (beat4 == 2) snareAge = 0;
                }
                lastBeat = ibeat;
            }

            if (ihalf != lastHalf) { hatAge = 0; lastHalf = ihalf; }

            // ── Phase advance ────────────────────────────────────────────────
            bassP += curBassF / sr; if (bassP >= 1.0) bassP -= 1.0;

            if (curChord != null)
            {
                if (curChord.Length > 0) { pad0P += MidiHz(curChord[0]) * 1.0000 / sr; if (pad0P >= 1) pad0P -= 1; }
                if (curChord.Length > 1) { pad1P += MidiHz(curChord[1]) * 1.0007 / sr; if (pad1P >= 1) pad1P -= 1; }
                if (curChord.Length > 2) { pad2P += MidiHz(curChord[2]) * 0.9994 / sr; if (pad2P >= 1) pad2P -= 1; }
            }

            if (curMelM > 0)
            {
                float mf  = MidiHz(curMelM);
                float vib = t > 0.15f ? 0.006f * (float)Math.Sin(t * Math.PI * 11.0) : 0f;
                mel0P += mf * (1.0 + vib) / sr;       if (mel0P >= 1) mel0P -= 1;
                mel1P += mf * 2.0 * (1.0 + vib) / sr; if (mel1P >= 1) mel1P -= 1;
            }

            // ── Bass ─────────────────────────────────────────────────────────
            float bEnv = barT < 0.018f ? barT / 0.018f
                       : barT > spbar - 0.10f ? (spbar - barT) / 0.10f : 1f;
            if (accent) bEnv *= 0.65f + 0.35f * Mathf.Exp(-beatT * 18f);

            float bass = ((float)Math.Sin(bassP * Math.PI * 2)
                        + (float)Math.Sin(bassP * Math.PI * 4) * (accent ? 0.38f : 0.26f)) * bEnv * c.BV;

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
                float kDt = kickAge  / (float)sr; kickAge++;
                float sDt = snareAge / (float)sr; snareAge++;
                float hDt = hatAge   / (float)sr; hatAge++;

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
        int fadeIn  = (int)(sr * 0.35f);
        int fadeOut = (int)(sr * 0.70f);
        for (int i = 0; i < fadeIn  && i < total; i++) buf[i]             *= (float)i / fadeIn;
        for (int i = 0; i < fadeOut && i < total; i++) buf[total - 1 - i] *= (float)i / fadeOut;

        return new Sample(name, buf);
    }

    public static float MidiHz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
}
