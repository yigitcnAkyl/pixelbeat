using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PixelBeat.Core;
using PixelBeat.EditorTools.BeatmapGen;
using PixelBeat.EditorTools.BeatmapGen.Melody;

namespace PixelBeat.Tests
{
    /// <summary>GDD §7.4: melodi üreticisi her nota için perde yazar, elenen melodi notaları hayalet olur.</summary>
    public class MelodyPitchGenTests
    {
        private static List<double> Beats(int count)
        {
            var b = new List<double>();
            for (int i = 0; i < count; i++) b.Add(i * 0.5);
            return b;
        }

        private static List<MelodyNote> DenseLine(int count, double step)
        {
            var line = new List<MelodyNote>();
            for (int i = 0; i < count; i++)
                line.Add(new MelodyNote { Time = 1.0 + i * step, Duration = 0.1, Pitch = 60 + (i * 5) % 17, Velocity = 60 + (i * 7) % 60, PhraseStart = i == 0 });
            return line;
        }

        [Test]
        public void EveryChartNote_HasItsMelodyPitch()
        {
            var line = DenseLine(60, 0.2);
            var r = MelodyGenerator.Generate(line, Beats(400), MelodyPreset.For(MelodyDifficulty.Easy));
            Assert.Greater(r.Notes.Count, 0);
            foreach (var n in r.Notes)
            {
                var src = line.FirstOrDefault(m => System.Math.Abs(m.Time - n.Time) < 1e-6);
                Assert.IsNotNull(src, $"t={n.Time}");
                Assert.AreEqual(src.Pitch, n.Pitch);
                Assert.AreEqual(src.Velocity, n.Velocity);
            }
        }

        [Test]
        public void ChartNotesPlusGhosts_CoverTheWholeMelodyLine()
        {
            var line = DenseLine(60, 0.2);
            var r = MelodyGenerator.Generate(line, Beats(400), MelodyPreset.For(MelodyDifficulty.Easy));
            Assert.Greater(r.Ghosts.Count, 0, "Kolay'da seyreltme olur");
            Assert.AreEqual(line.Count, r.Notes.Count + r.Ghosts.Count);
            var all = r.Notes.Select(n => (n.Time, n.Pitch)).Concat(r.Ghosts.Select(g => (g.Time, g.Pitch))).OrderBy(x => x.Time).ToList();
            for (int i = 0; i < line.Count; i++)
            {
                Assert.AreEqual(line[i].Time, all[i].Time, 1e-6);
                Assert.AreEqual(line[i].Pitch, all[i].Pitch);
            }
        }

        [Test]
        public void Ghosts_AreSortedAndShiftedByOffset()
        {
            var line = DenseLine(40, 0.2);
            var r = MelodyGenerator.Generate(line, Beats(400), MelodyPreset.For(MelodyDifficulty.Easy), offsetSec: 0.5);
            for (int i = 1; i < r.Ghosts.Count; i++) Assert.GreaterOrEqual(r.Ghosts[i].Time, r.Ghosts[i - 1].Time);
            Assert.AreEqual(line.Count, r.Notes.Count + r.Ghosts.Count);
            Assert.GreaterOrEqual(r.Ghosts.Min(g => g.Time), 1.5 - 1e-6);
        }

        [Test]
        public void Chord_BothPitchesPlayed_HigherOnRightLane()
        {
            var line = new List<MelodyNote>();
            for (int i = 0; i < 12; i++)
                line.Add(new MelodyNote { Time = 1.0 + i * 0.6, Duration = 0.1, Pitch = 72, Velocity = 120, ChordPitch = 62, ChordVelocity = 120, PhraseStart = i == 0 });
            var r = MelodyGenerator.Generate(line, Beats(400), MelodyPreset.For(MelodyDifficulty.Hard));
            var groups = r.Notes.GroupBy(n => n.Time).Where(g => g.Count() == 2).ToList();
            Assert.Greater(groups.Count, 0, "akor üretilmeli");
            foreach (var g in groups)
            {
                var ordered = g.OrderBy(n => n.Lane).ToList();
                Assert.AreEqual(62, ordered[0].Pitch);
                Assert.AreEqual(72, ordered[1].Pitch);
            }
        }
    }
}
