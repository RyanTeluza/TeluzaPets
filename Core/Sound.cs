using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace TeluzaPets.Core
{
    public static class Sound
    {
        [DllImport("winmm.dll", EntryPoint = "PlaySound", CharSet = CharSet.Unicode)]
        private static extern bool PlaySoundNative(byte[] data, IntPtr module, uint flags);

        private const uint SndAsync = 0x0001;
        private const uint SndMemory = 0x0004;
        private const uint SndNoDefault = 0x0002;
        private const int SampleRate = 22050;

        private static readonly Dictionary<string, byte[]> Cache = new();

        private static readonly Dictionary<string, (double F, double Ms)[]> Notes = new()
        {
            ["click"] = new[] { (880.0, 35.0) },
            ["pet"] = new[] { (1046.0, 45.0), (1318.0, 55.0) },
            ["eat"] = new[] { (523.0, 55.0), (659.0, 55.0), (784.0, 80.0) },
            ["happy"] = new[] { (784.0, 65.0), (988.0, 65.0), (1175.0, 95.0) },
            ["coin"] = new[] { (1318.0, 40.0), (1760.0, 80.0) },
            ["error"] = new[] { (330.0, 90.0), (247.0, 130.0) },
            ["sleep"] = new[] { (523.0, 120.0), (392.0, 150.0), (330.0, 200.0) },
            ["wake"] = new[] { (392.0, 90.0), (523.0, 90.0), (659.0, 120.0) },
            ["evolve"] = new[] { (523.0, 90.0), (659.0, 90.0), (784.0, 90.0), (1046.0, 180.0) },
            ["achieve"] = new[] { (659.0, 80.0), (880.0, 80.0), (1046.0, 80.0), (1318.0, 160.0) },
            ["bubble"] = new[] { (1200.0, 30.0), (1500.0, 30.0), (1800.0, 45.0) },
            ["hatch"] = new[] { (784.0, 55.0), (1046.0, 55.0), (1318.0, 110.0) }
        };

        public static void Play(string id, bool enabled)
        {
            if (!enabled) return;
            try
            {
                if (!Cache.TryGetValue(id, out var wav))
                {
                    if (!Notes.TryGetValue(id, out var notes)) return;
                    wav = Build(notes);
                    Cache[id] = wav;
                }
                PlaySoundNative(wav, IntPtr.Zero, SndAsync | SndMemory | SndNoDefault);
            }
            catch { /* never let audio break the pet */ }
        }

        private static byte[] Build((double F, double Ms)[] notes)
        {
            var samples = new List<short>(SampleRate);
            foreach (var (freq, ms) in notes)
            {
                int count = (int)(SampleRate * ms / 1000.0);
                int attack = Math.Max(1, (int)(SampleRate * 0.006));
                int release = Math.Max(1, (int)(SampleRate * 0.035));
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)SampleRate;
                    double env = Math.Min(1.0, i / (double)attack) * Math.Min(1.0, (count - i) / (double)release);
                    double wave = Math.Sin(2 * Math.PI * freq * t) * 0.34
                                + Math.Sin(2 * Math.PI * freq * 2 * t) * 0.06;
                    samples.Add((short)(wave * env * 0.55 * short.MaxValue));
                }
                int gap = (int)(SampleRate * 0.012);
                for (int i = 0; i < gap; i++) samples.Add(0);
            }

            using var msOut = new MemoryStream();
            using var bw = new BinaryWriter(msOut);
            int dataBytes = samples.Count * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            foreach (var s in samples) bw.Write(s);
            return msOut.ToArray();
        }
    }
}