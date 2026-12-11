using System;
using System.Collections.Generic;

/// <summary>
/// Voice analysis on the raw microphone signal (runs on the headset, no internet).
/// MicInput feeds it the audio in small 10 ms pieces ("hops"). It measures:
///   - Pace: counts syllables as peaks of loudness (each syllable is a small "bump" of
///     energy), then estimates words per minute (about 1.5 syllables per English word).
///   - Pitch variety: finds the voice pitch with autocorrelation (how well the sound matches
///     a shifted copy of itself) and measures how much it moves, in semitones.
///     Below ~2 semitones the voice sounds flat (monotone).
///   - Volume: average loudness while speaking, compared with the speaking threshold.
/// Plain C# (no UnityEngine), so it can be tested outside Unity.
/// </summary>
public class VoiceAnalyzer
{
    public const float SyllablesPerWord = 1.5f;

    // tuning for syllable counting
    public float Smoothing = 0.3f;           // 0 = raw loudness, closer to 1 = smoother curve
    public float Prominence = 2.5f;          // a peak must be this many times louder than the dip before it
    public float MinSyllableGap = 0.1f;      // seconds

    readonly int rate;              // working rate (about 16 kHz)
    readonly int hop;               // samples per 10 ms at the working rate
    readonly int decimate;          // e.g. 3 when the mic records at 48 kHz
    readonly int inputHop;          // samples per 10 ms as recorded
    readonly float[] hopWork;
    readonly float[] window;        // last ~64 ms of audio, for pitch
    readonly int minLag, maxLag;    // pitch search range: 400 Hz .. 75 Hz
    int windowFill, hopCount;

    // syllable detection (loudness envelope peaks)
    float env, prevEnv, valley = float.MaxValue, peak;
    bool rising;
    float lastPeakTime = -1f;

    // statistics
    double pitchSum, pitchSqSum;    // in semitones
    int pitchCount;
    double levelSum;
    int speakingHops;

    public int Syllables { get; private set; }
    readonly Queue<float> recentSyllables = new Queue<float>();   // times of syllables, for the live pace
    float now;

    /// <summary>Live pace: estimated words per minute over the last few seconds (0 until there is enough audio).</summary>
    public float RecentWordsPerMinute(float window = 15f)
    {
        while (recentSyllables.Count > 0 && recentSyllables.Peek() < now - window) recentSyllables.Dequeue();
        float span = Math.Min(window, now);
        return span < 5f ? 0f : recentSyllables.Count / SyllablesPerWord / (span / 60f);
    }
    public float VoicedSeconds => speakingHops * hop / (float)rate;
    public int PitchSamples => pitchCount;

    /// <summary>Spread of the voice pitch in semitones (0 = robot, 2-5 = normal lively speech).</summary>
    public float PitchVariety
    {
        get
        {
            if (pitchCount < 10) return 0f;
            double mean = pitchSum / pitchCount;
            return (float)Math.Sqrt(Math.Max(0.0, pitchSqSum / pitchCount - mean * mean));
        }
    }

    /// <summary>Average pitch in Hz.</summary>
    public float MeanPitch => pitchCount == 0 ? 0f : (float)(100.0 * Math.Pow(2.0, pitchSum / pitchCount / 12.0));

    /// <summary>Average loudness (RMS) while speaking.</summary>
    public float SpeakingLevel => speakingHops == 0 ? 0f : (float)(levelSum / speakingHops);

    /// <summary>Estimated words per minute over the given talk length.</summary>
    public float WordsPerMinute(float talkSeconds) =>
        talkSeconds < 5f ? 0f : Syllables / SyllablesPerWord / (talkSeconds / 60f);

    public VoiceAnalyzer(int sampleRate)
    {
        // analyse at ~16 kHz: enough for voice, and much cheaper on the headset CPU
        decimate = Math.Max(1, sampleRate / 16000);
        inputHop = sampleRate / 100;
        rate = sampleRate / decimate;
        hop = inputHop / decimate;
        hopWork = new float[hop];
        window = new float[Pow2AtLeast(rate * 64 / 1000)];
        minLag = rate / 400;
        maxLag = Math.Min(rate / 75, window.Length / 2);
    }

    /// <summary>How many recorded samples to pass to ProcessHop each time (10 ms).</summary>
    public int HopSize => inputHop;

    public void Reset()
    {
        env = prevEnv = peak = 0f;
        valley = float.MaxValue;
        rising = false;
        lastPeakTime = -1f;
        pitchSum = pitchSqSum = levelSum = 0.0;
        pitchCount = speakingHops = Syllables = 0;
        hopCount = 0;
        recentSyllables.Clear();
        now = 0f;
    }

    /// <summary>
    /// Feed one hop (HopSize samples). speaking = MicInput's speaking/silence decision,
    /// threshold = MicInput's speaking loudness threshold.
    /// </summary>
    public void ProcessHop(float[] input, bool speaking, float threshold)
    {
        // downsample by averaging groups of samples (also removes some high noise)
        float[] samples = hopWork;
        for (int i = 0; i < hop; i++)
        {
            float sum = 0f;
            for (int k = 0; k < decimate; k++) sum += input[i * decimate + k];
            samples[i] = sum / decimate;
        }

        // keep the last window of audio (shift left, append)
        int n = samples.Length;
        Array.Copy(window, n, window, 0, window.Length - n);
        Array.Copy(samples, 0, window, window.Length - n, n);
        windowFill = Math.Min(window.Length, windowFill + n);
        hopCount++;
        float time = hopCount * n / (float)rate;
        now = time;

        double sq = 0;
        for (int i = 0; i < n; i++) sq += samples[i] * samples[i];
        float rms = (float)Math.Sqrt(sq / n);

        if (speaking) { speakingHops++; levelSum += rms; }

        // --- syllables: peaks of a smoothed loudness curve ---
        env = env * Smoothing + rms * (1f - Smoothing);
        if (env > prevEnv)
        {
            if (!rising) valley = Math.Min(valley, prevEnv);
            rising = true;
            peak = env;
        }
        else if (rising)                 // the curve just turned down: prevEnv was a peak
        {
            rising = false;
            bool loudEnough = peak > threshold;
            bool prominent = peak > Math.Max(valley, 1e-5f) * Prominence;
            bool notTooSoon = time - lastPeakTime > MinSyllableGap;
            if (speaking && loudEnough && prominent && notTooSoon)
            {
                Syllables++;
                lastPeakTime = time;
                recentSyllables.Enqueue(time);
            }
            valley = float.MaxValue;
        }
        if (!rising) valley = Math.Min(valley, env);
        prevEnv = env;

        // --- pitch every 30 ms while speaking ---
        if (speaking && rms > threshold && windowFill == window.Length && hopCount % 3 == 0)
        {
            float f = DetectPitch();
            if (f > 0f)
            {
                double semi = 12.0 * Math.Log(f / 100.0, 2.0);
                pitchSum += semi;
                pitchSqSum += semi * semi;
                pitchCount++;
            }
        }
    }

    /// <summary>Normalised autocorrelation pitch detector. Returns Hz, or 0 if no clear pitch.</summary>
    public float DetectPitch()
    {
        int len = window.Length;
        float best = 0f;
        int bestLag = -1;
        var r = new float[maxLag + 2];
        for (int lag = minLag; lag <= maxLag + 1; lag++)
        {
            double xy = 0, xx = 0, yy = 0;
            for (int i = 0; i + lag < len; i++)
            {
                float a = window[i], b = window[i + lag];
                xy += a * b; xx += a * a; yy += b * b;
            }
            r[lag] = (float)(xy / Math.Sqrt(xx * yy + 1e-12));
        }
        for (int lag = minLag + 1; lag <= maxLag; lag++)
            if (r[lag] > best && r[lag] >= r[lag - 1] && r[lag] >= r[lag + 1]) { best = r[lag]; bestLag = lag; }
        if (bestLag < 0 || best < 0.6f) return 0f;

        // prefer the shortest lag that is almost as good (avoids "one octave too low" mistakes)
        for (int lag = minLag + 1; lag < bestLag; lag++)
            if (r[lag] > 0.9f * best && r[lag] >= r[lag - 1] && r[lag] >= r[lag + 1]) { bestLag = lag; break; }

        // parabolic interpolation for a smoother value
        float y0 = r[bestLag - 1], y1 = r[bestLag], y2 = r[bestLag + 1];
        float denom = y0 - 2f * y1 + y2;
        float shift = Math.Abs(denom) > 1e-6f ? 0.5f * (y0 - y2) / denom : 0f;
        return rate / (bestLag + shift);
    }

    static int Pow2AtLeast(int v) { int p = 1; while (p < v) p <<= 1; return p; }
}
