using System;

/// <summary>
/// All sounds of the app, generated in code (no audio files needed).
/// Each method returns raw samples (mono, -1..1). SoundBank turns them into Unity AudioClips.
///   Clapping     - one person clapping: short noise bursts ~4 times per second
///   Murmur       - whispery "babble": noise shaped by moving vowel-like resonances, syllable rhythm
///   Cough        - two short filtered noise bursts
///   RoomTone     - very quiet low rumble of a big room, loops seamlessly
///   Click / Tick / Go / Success - interface sounds
/// Plain C# (no UnityEngine), so it can be tested outside Unity.
/// </summary>
public static class ProceduralSounds
{
    public const int Rate = 22050;

    public static float[] Clapping(int seed, float seconds = 3.2f)
    {
        var rnd = new Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float tempo = 3.6f + (float)rnd.NextDouble() * 1.6f;            // claps per second
        float tone = 0.25f + (float)rnd.NextDouble() * 0.35f;            // hand shape: darker / brighter
        float t = (float)rnd.NextDouble() * 0.2f;
        while (t < seconds - 0.05f)
        {
            float fade = Math.Min(1f, t / 0.25f) * Math.Min(1f, (seconds - t) / 1.2f);   // start and fade out
            float amp = fade * (0.55f + 0.45f * (float)rnd.NextDouble());
            AddBurst(x, (int)(t * Rate), amp, 0.009f + 0.004f * (float)rnd.NextDouble(), tone, rnd);
            t += 1f / tempo * (0.85f + 0.3f * (float)rnd.NextDouble());
        }
        return Normalize(x, 0.8f);
    }

    public static float[] Murmur(int seed, float seconds = 1.6f)
    {
        var rnd = new Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        var f1 = new Resonator(); var f2 = new Resonator();
        float syllable = 3.5f + (float)rnd.NextDouble() * 2f;            // syllables per second
        float phase = (float)rnd.NextDouble();
        float formant1 = 500f, formant2 = 1500f, target1 = 500f, target2 = 1500f;
        float pink = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            // every syllable: move the "mouth" to a new vowel
            float sp = t * syllable + phase;
            if ((int)sp != (int)((i - 1) / (float)Rate * syllable + phase))
            {
                target1 = 300f + (float)rnd.NextDouble() * 500f;
                target2 = 900f + (float)rnd.NextDouble() * 1300f;
            }
            formant1 += (target1 - formant1) * 0.002f;
            formant2 += (target2 - formant2) * 0.002f;
            float frac = sp - (float)Math.Floor(sp);
            float syllEnv = (float)Math.Pow(Math.Sin(Math.PI * frac), 2);  // loud in the middle of a syllable
            float phrase = Math.Min(1f, t / 0.15f) * Math.Min(1f, (seconds - t) / 0.3f);
            float noise = (float)(rnd.NextDouble() * 2 - 1);
            pink = pink * 0.9f + noise * 0.1f;
            float s = f1.Process(pink, formant1, 6f) + 0.6f * f2.Process(pink, formant2, 8f);
            x[i] = s * syllEnv * phrase;
        }
        return Normalize(x, 0.5f);
    }

    public static float[] Cough(int seed)
    {
        var rnd = new Random(seed);
        int n = (int)(0.7f * Rate);
        var x = new float[n];
        var r = new Resonator();
        float centre = 500f + (float)rnd.NextDouble() * 300f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = Burst(t, 0.0f, 0.16f) + 0.6f * Burst(t, 0.24f, 0.13f);
            float noise = (float)(rnd.NextDouble() * 2 - 1);
            x[i] = (r.Process(noise, centre, 2.5f) + 0.25f * noise) * env;
        }
        return Normalize(x, 0.6f);
    }

    public static float[] RoomTone(float seconds = 6f)
    {
        var rnd = new Random(7);
        int n = (int)(seconds * Rate), fade = Rate / 2;
        var raw = new float[n + fade];
        float brown = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            brown = (brown + (float)(rnd.NextDouble() * 2 - 1) * 0.02f) * 0.995f;
            raw[i] = brown;
        }
        // crossfade the extra tail into the start so the loop has no click
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = raw[i];
        for (int i = 0; i < fade; i++)
        {
            float a = i / (float)fade;
            x[i] = raw[i] * a + raw[n + i] * (1f - a);
        }
        return Normalize(x, 0.35f);
    }

    /// <summary>A phone ringing in the audience: classic two-tone trill, two rings.</summary>
    public static float[] Ringtone()
    {
        int n = (int)(3.2f * Rate);
        var x = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float ring = t % 1.6f;                            // 1.0 s ringing, 0.6 s quiet
            if (ring > 1.0f) continue;
            float f = (int)(ring * 20f) % 2 == 0 ? 1318f : 1046f;   // switch tone 20 times per second
            float env = Math.Min(1f, ring / 0.01f) * Math.Min(1f, (1.0f - ring) / 0.02f);
            x[i] = (float)(Math.Sin(2 * Math.PI * f * t) + 0.3 * Math.Sin(4 * Math.PI * f * t)) * env;
        }
        return Normalize(x, 0.5f);
    }

    /// <summary>A door banging shut somewhere in the hall: low thump + short rattle.</summary>
    public static float[] DoorBang()
    {
        var rnd = new Random(11);
        int n = (int)(1.2f * Rate);
        var x = new float[n];
        var body = new Resonator();
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = (float)(rnd.NextDouble() * 2 - 1);
            lp += (noise - lp) * 0.08f;
            float thump = (float)Math.Sin(2 * Math.PI * 70 * t) * (float)Math.Exp(-t * 9) * Math.Min(1f, t / 0.003f);
            float crack = lp * (float)Math.Exp(-t * 25);
            float rattle = t > 0.08f ? body.Process(noise, 900f, 12f) * (float)Math.Exp(-(t - 0.08f) * 14) * 0.6f : 0f;
            x[i] = thump + crack * 2.5f + rattle;
        }
        return Normalize(x, 0.9f);
    }

    /// <summary>Outdoor air: soft wind noise that rises and falls slowly, loops seamlessly.</summary>
    public static float[] Wind(float seconds = 8f)
    {
        var rnd = new Random(21);
        int n = (int)(seconds * Rate), fade = Rate;
        var raw = new float[n + fade];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)Rate;
            float gust = 0.6f + 0.4f * (float)Math.Sin(t * 0.7) * (float)Math.Sin(t * 0.23 + 1.3);
            lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * 0.03f;
            lp2 += (lp - lp2) * 0.2f;
            raw[i] = lp2 * gust;
        }
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = raw[i];
        for (int i = 0; i < fade; i++) { float a = i / (float)fade; x[i] = raw[i] * a + raw[n + i] * (1f - a); }
        return Normalize(x, 0.3f);
    }

    /// <summary>A little bird: a few quick chirps sweeping up and down in pitch.</summary>
    public static float[] Bird(int seed)
    {
        var rnd = new Random(seed);
        int chirps = 2 + rnd.Next(4);
        float gap = 0.09f + (float)rnd.NextDouble() * 0.08f, len = 0.06f + (float)rnd.NextDouble() * 0.05f;
        float baseF = 2600f + (float)rnd.NextDouble() * 1800f, sweep = 600f + (float)rnd.NextDouble() * 1400f;
        int n = (int)((chirps * (len + gap) + 0.1f) * Rate);
        var x = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float local = t % (len + gap);
            if (t > chirps * (len + gap) || local > len) continue;
            float k = local / len;
            double f = baseF + sweep * Math.Sin(Math.PI * k);
            phase += 2 * Math.PI * f / Rate;
            x[i] = (float)Math.Sin(phase) * (float)Math.Sin(Math.PI * k);
        }
        return Normalize(x, 0.35f);
    }

    public static float[] Click() => Tone(new[] { 1100f }, 0.06f, 70f, 0.25f);
    public static float[] Tick() => Tone(new[] { 880f }, 0.12f, 30f, 0.35f);
    public static float[] Go() => Tone(new[] { 880f, 1320f }, 0.7f, 6f, 0.4f);

    public static float[] Success()
    {
        // little rising arpeggio C5 - E5 - G5 - C6
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        int step = (int)(0.09f * Rate), n = step * notes.Length + Rate;
        var x = new float[n];
        for (int k = 0; k < notes.Length; k++)
        {
            var note = Tone(new[] { notes[k], notes[k] * 2f }, 0.9f, 5f, 0.3f);
            for (int i = 0; i < note.Length && k * step + i < n; i++) x[k * step + i] += note[i];
        }
        return Normalize(x, 0.45f);
    }

    // ---------- building blocks ----------

    static float[] Tone(float[] freqs, float seconds, float decay, float level)
    {
        int n = (int)(seconds * Rate);
        var x = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = Math.Min(1f, t / 0.004f) * (float)Math.Exp(-t * decay);
            float s = 0f;
            for (int k = 0; k < freqs.Length; k++) s += (float)Math.Sin(2 * Math.PI * freqs[k] * t) / (k + 1);
            x[i] = s * env;
        }
        return Normalize(x, level);
    }

    // one clap: a sharp attack, fast decay, filtered noise
    static void AddBurst(float[] x, int start, float amp, float length, float tone, Random rnd)
    {
        float lp = 0f, prev = 0f;
        int n = (int)(length * 5f * Rate);
        for (int i = 0; i < n && start + i < x.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Math.Min(1f, t / 0.0008f) * (float)Math.Exp(-t / length);
            float noise = (float)(rnd.NextDouble() * 2 - 1);
            lp += (noise - lp) * tone;               // low-pass: how "bright" the clap is
            float hp = lp - prev; prev = lp;          // remove rumble
            x[start + i] += (lp * 0.6f + hp * 0.8f) * env * amp;
        }
    }

    static float Burst(float t, float start, float length)
    {
        float u = (t - start) / length;
        if (u < 0f || u > 1f) return 0f;
        return (float)(Math.Sin(Math.PI * Math.Min(1f, u * 3f) / 2) * Math.Pow(1f - u, 1.5));
    }

    static float[] Normalize(float[] x, float peak)
    {
        float max = 1e-6f;
        foreach (float v in x) max = Math.Max(max, Math.Abs(v));
        float g = peak / max;
        for (int i = 0; i < x.Length; i++) x[i] *= g;
        return x;
    }

    // two-pole band-pass filter (a "resonance", like a vowel formant)
    class Resonator
    {
        float y1, y2;
        public float Process(float input, float freq, float q)
        {
            double w = 2 * Math.PI * freq / Rate;
            double r = Math.Exp(-w / (2 * q));
            float a1 = (float)(2 * r * Math.Cos(w)), a2 = (float)(-r * r);
            float y = (1f - (float)r) * input + a1 * y1 + a2 * y2;
            y2 = y1; y1 = y;
            return y;
        }
    }
}
