using System;
using NUnit.Framework;
using PixelBeat.Audio;

namespace PixelBeat.Tests
{
    /// <summary>GDD §7.4 sentez piyano: doğru perde, sınırlı genlik, sönümlü, belirleyici.</summary>
    public class PianoSynthTests
    {
        private static double Goertzel(float[] x, int start, int len, double freq, int rate)
        {
            double w = 2 * Math.PI * freq / rate, c = 2 * Math.Cos(w), s1 = 0, s2 = 0;
            for (int i = start; i < start + len; i++)
            {
                double s = x[i] + c * s1 - s2;
                s2 = s1;
                s1 = s;
            }
            return (s1 * s1 + s2 * s2 - c * s1 * s2) / len;
        }

        [Test]
        public void FrequencyOfA4Is440()
        {
            Assert.AreEqual(440.0, PianoSynth.Frequency(69), 1e-9);
            Assert.AreEqual(261.6256, PianoSynth.Frequency(60), 1e-3);
        }

        [Test]
        public void Render_PeakIsBounded_NotSilent_AndEndsQuiet()
        {
            foreach (int pitch in new[] { 36, 48, 60, 72, 84, 96 })
            {
                var d = PianoSynth.Render(pitch);
                Assert.AreEqual((int)(PianoSynth.DurationSec(pitch) * PianoSynth.DefaultSampleRate), d.Length);
                float peak = 0;
                foreach (float v in d) peak = Math.Max(peak, Math.Abs(v));
                Assert.AreEqual(0.8f, peak, 1e-3f, $"pitch {pitch}");
                Assert.AreEqual(0f, d[d.Length - 1], 1e-3f);
            }
        }

        [Test]
        public void Render_HasEnergyAtFundamental_NotAtOffPitch()
        {
            int rate = PianoSynth.DefaultSampleRate;
            foreach (int pitch in new[] { 48, 60, 69, 84 })
            {
                var d = PianoSynth.Render(pitch);
                double f0 = PianoSynth.Frequency(pitch);
                int start = (int)(0.05 * rate), len = (int)(0.4 * rate);
                double on = Goertzel(d, start, len, f0, rate);
                double off = Goertzel(d, start, len, f0 * Math.Pow(2, 0.5 / 12 * 7.5), rate); // belirgin biçimde harmonik dışı
                Assert.Greater(on, off * 20, $"pitch {pitch}");
            }
        }

        [Test]
        public void Render_Decays()
        {
            var d = PianoSynth.Render(60);
            int rate = PianoSynth.DefaultSampleRate;
            double Rms(int from, int len)
            {
                double s = 0;
                for (int i = from; i < from + len; i++) s += d[i] * d[i];
                return Math.Sqrt(s / len);
            }
            Assert.Greater(Rms((int)(0.05 * rate), 2000), Rms((int)(1.5 * rate), 2000) * 2);
        }

        [Test]
        public void Render_IsDeterministic()
        {
            CollectionAssert.AreEqual(PianoSynth.Render(64), PianoSynth.Render(64));
        }

        [Test]
        public void FoldPitch_BringsOutOfRangePitchIntoRange()
        {
            Assert.AreEqual(PianoSynth.MaxPitch - 1, PianoSynth.FoldPitch(PianoSynth.MaxPitch + 11));
            Assert.AreEqual(PianoSynth.MinPitch + 4, PianoSynth.FoldPitch(PianoSynth.MinPitch - 8));
            Assert.AreEqual(60, PianoSynth.FoldPitch(60));
        }

        [Test]
        public void PianoPlayer_PreparesClipsAndPlaysWithoutErrors_AndReportsLoadTime()
        {
            var go = new UnityEngine.GameObject("piano_test");
            try
            {
                var piano = go.AddComponent<PianoPlayer>();
                var pitches = new System.Collections.Generic.List<int>();
                for (int p = 48; p <= 87; p++) pitches.Add(p); // ~40 perde (en kötü durum)
                var sw = System.Diagnostics.Stopwatch.StartNew();
                piano.Prepare(pitches);
                sw.Stop();
                UnityEngine.Debug.Log($"[PianoSynth] {pitches.Count} perde hazırlama süresi (PC, Editor): {sw.ElapsedMilliseconds} ms");
                foreach (int p in pitches) Assert.IsTrue(piano.IsReady(p));
                Assert.IsTrue(piano.IsReady(99), "aralık dışı perde (99 → 87) oktav katlanarak hazır");

                int h = piano.Play(60, 100);
                Assert.GreaterOrEqual(h, 0);
                piano.Release(h);
                piano.Release(h); // ikinci bırakış zararsız
                Assert.AreEqual(-1, piano.Play(-1));
                for (int i = 0; i < PianoPlayer.VoiceCount * 2; i++) piano.Play(60 + i % 10); // havuz taşması: en eski kesilir
                piano.StopAll();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
