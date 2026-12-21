using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace CoachSharp.Avalonia.Controls;

/// <summary>
/// Zero-dependency procedural CS2-style gunshot synth (48 kHz 16-bit mono WAV in memory).
/// Uses winmm.dll PlaySoundW on Windows; safe no-op on headless Linux.
/// </summary>
public static class GunAudioSynth
{
    private const int SampleRate = 48000;
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;

    private sealed record Profile(float FStart, float FEnd, float PunchDur, float PunchGain, float NoiseDur, float NoiseGain, float CrackGain, float Drive, bool Suppressed);

    private static readonly Dictionary<string, Profile> Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ak47"] = new(180, 46, 0.115f, 0.42f, 0.195f, 0.48f, 0.28f, 2.8f, false),
        ["m4a4"] = new(220, 64, 0.095f, 0.30f, 0.170f, 0.44f, 0.28f, 2.4f, false),
        ["m4a1s"] = new(260, 98, 0.068f, 0.16f, 0.118f, 0.32f, 0.24f, 1.6f, true),
        ["galilar"] = new(200, 56, 0.100f, 0.34f, 0.175f, 0.42f, 0.25f, 2.5f, false),
        ["famas"] = new(240, 72, 0.088f, 0.25f, 0.155f, 0.38f, 0.24f, 2.2f, false),
        ["mp9"] = new(360, 135, 0.056f, 0.16f, 0.110f, 0.36f, 0.24f, 2.0f, false),
        ["awp"] = new(132, 32, 0.220f, 0.56f, 0.360f, 0.58f, 0.34f, 3.1f, false),
        ["deagle"] = new(165, 44, 0.135f, 0.44f, 0.240f, 0.50f, 0.32f, 2.9f, false),
    };

    private static readonly ConcurrentDictionary<string, byte[]> WavCache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("winmm.dll", SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(byte[] pszSound, IntPtr hmod, uint fdwSound);

    public static bool Enabled { get; set; } = true;

    public static void PlayShot(string weaponKey)
    {
        if (!Enabled || !OperatingSystem.IsWindows()) return;
        try
        {
            var wav = WavCache.GetOrAdd(weaponKey, BuildWav);
            _ = PlaySound(wav, IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT);
        }
        catch { }
    }

    public static byte[] BuildWav(string weaponKey)
    {
        var p = Profiles.TryGetValue(weaponKey, out var found) ? found : Profiles["ak47"];
        int samples = (int)(SampleRate * Math.Max(0.18f, p.NoiseDur + 0.04f));
        var pcm = new short[samples];
        var rng = new Random(weaponKey.GetHashCode() ^ 42);
        float phase = 0f;
        float lp = 0f;
        float prevNoise = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float tNorm = Math.Min(1f, t / p.PunchDur);
            float freq = p.FStart * MathF.Pow(p.FEnd / p.FStart, tNorm);
            phase += 2f * MathF.PI * freq / SampleRate;
            float osc = p.Suppressed ? MathF.Sin(phase) : (2f / MathF.PI) * MathF.Asin(MathF.Sin(phase));
            float envP = t <= p.PunchDur + 0.02f ? p.PunchGain * MathF.Exp(-t * 28f) : 0f;

            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            float alpha = p.Suppressed ? 0.25f : 0.42f;
            lp += alpha * (n - lp);
            float hp = n - prevNoise;
            prevNoise = n;
            float envN = t <= p.NoiseDur ? p.NoiseGain * MathF.Exp(-t / (p.NoiseDur * 0.34f)) : 0f;
            float envC = t <= 0.048f ? p.CrackGain * MathF.Exp(-t * 85f) : 0f;

            float raw = osc * envP + lp * envN + hp * envC;
            float shaped = MathF.Tanh(raw * p.Drive * 1.15f) * 0.55f;
            pcm[i] = (short)Math.Clamp((int)(shaped * 32767f), short.MinValue, short.MaxValue);
        }

        int dataBytes = pcm.Length * 2;
        var wav = new byte[44 + dataBytes];
        using var ms = new MemoryStream(wav);
        using var bw = new BinaryWriter(ms);
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVEfmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        Buffer.BlockCopy(pcm, 0, wav, 44, dataBytes);
        return wav;
    }
}
