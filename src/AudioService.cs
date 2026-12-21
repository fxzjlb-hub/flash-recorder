using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Text;

namespace FlashRecorder
{
    /// <summary>
    /// Cue tones are synthesised into PCM WAV in memory, so the single executable carries its own audio.
    /// Start rises (G5-C6-E6); stop resolves downward (E6-C6-G5). Loudness follows the user's volume setting.
    /// </summary>
    internal static class AudioService
    {
        private const int SampleRate = 44100;
        private const short Channels = 1;
        private const short BitsPerSample = 16;
        private static readonly object PlayGate = new object();
        private static SoundPlayer current;

        private static readonly double[][] StartNotes = new double[][]
        {
            new double[] { 783.99, 0.080 },
            new double[] { 1046.50, 0.085 },
            new double[] { 1318.51, 0.230 }
        };

        private static readonly double[][] StopNotes = new double[][]
        {
            new double[] { 1318.51, 0.075 },
            new double[] { 1046.50, 0.085 },
            new double[] { 783.99, 0.240 }
        };

        public static byte[] CreateCueWav(bool start, int volume)
        {
            if (volume < 0) volume = 0;
            if (volume > 100) volume = 100;
            double[][] notes = start ? StartNotes : StopNotes;
            List<short> samples = new List<short>();
            double gain = 0.36 * (volume / 100.0);
            for (int n = 0; n < notes.Length; n++)
            {
                double frequency = notes[n][0];
                double duration = notes[n][1];
                int count = (int)(SampleRate * duration);
                int attack = (int)(SampleRate * 0.005);
                int tail = (int)(SampleRate * 0.006);
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)SampleRate;
                    double envelope = Math.Exp(-3.6 * t / duration);
                    if (i < attack) envelope *= i / (double)attack;
                    if (i > count - 1 - tail) envelope *= (count - 1 - i) / (double)tail;
                    double phase = 2.0 * Math.PI * frequency * t;
                    double wave = Math.Sin(phase) + 0.20 * Math.Sin(2.0 * phase) + 0.06 * Math.Sin(3.0 * phase);
                    double value = wave * envelope * gain / 1.26;
                    if (value > 0.99) value = 0.99;
                    if (value < -0.99) value = -0.99;
                    samples.Add((short)Math.Round(value * 32767.0));
                }
                int gap = (int)(SampleRate * 0.010);
                for (int i = 0; i < gap; i++) samples.Add(0);
            }
            int dataBytes = samples.Count * 2;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, Encoding.ASCII, true))
                {
                    w.Write(Encoding.ASCII.GetBytes("RIFF"));
                    w.Write(36 + dataBytes);
                    w.Write(Encoding.ASCII.GetBytes("WAVE"));
                    w.Write(Encoding.ASCII.GetBytes("fmt "));
                    w.Write(16);
                    w.Write((short)1);
                    w.Write(Channels);
                    w.Write(SampleRate);
                    w.Write(SampleRate * Channels * BitsPerSample / 8);
                    w.Write((short)(Channels * BitsPerSample / 8));
                    w.Write(BitsPerSample);
                    w.Write(Encoding.ASCII.GetBytes("data"));
                    w.Write(dataBytes);
                    foreach (short sample in samples) w.Write(sample);
                }
                return ms.ToArray();
            }
        }

        public static void Play(bool start, int volume, bool enabled)
        {
            if (!enabled || volume <= 0) return;
            try
            {
                byte[] wav = CreateCueWav(start, volume);
                lock (PlayGate)
                {
                    if (current != null)
                    {
                        try { current.Stop(); current.Dispose(); } catch { }
                        current = null;
                    }
                    SoundPlayer player = new SoundPlayer(new MemoryStream(wav));
                    player.Play();
                    current = player;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("音效播放失败", ex);
            }
        }
    }
}
