using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PixelBeat.Core;
using PixelBeat.EditorTools.BeatmapGen.Melody;

namespace PixelBeat.Tests
{
    /// <summary>GDD §7.4: kayıt modu haritalarına MIDI'den perde atama. 120 BPM: 1 beat = 0.5 sn.</summary>
    public class PitchAttachTests
    {
        private static Beatmap Map(params (int lane, double time)[] notes)
        {
            var map = new Beatmap { bpm = 120f };
            foreach (var n in notes) map.notes.Add(new BeatmapNote { lane = n.lane, beat = (float)(n.time / 0.5), lengthBeats = 0 });
            return map;
        }

        private static List<MelodyNote> Line(params (double time, int pitch)[] notes) =>
            notes.Select(n => new MelodyNote { Time = n.time, Duration = 0.2, Pitch = n.pitch, Velocity = 90 }).ToList();

        [Test]
        public void EachNote_GetsNearestMelodyPitch()
        {
            var map = Map((0, 1.00), (1, 2.05), (2, 3.00));
            var rep = PitchAttacher.Attach(map, Line((0.98, 60), (2.00, 62), (3.02, 64)));
            Assert.AreEqual(new[] { 60, 62, 64 }, map.notes.Select(n => n.pitch).ToArray());
            Assert.AreEqual(3, rep.Matched);
            Assert.AreEqual(0, rep.Far);
            Assert.AreEqual(0, rep.Ghosts);
            Assert.AreEqual(90, map.notes[0].velocity);
        }

        [Test]
        public void Matching_IsOneToOne_ClosestPairsFirst()
        {
            // İki nota aynı melodi notasına en yakın; yakın olan alır, diğeri sıradaki (yine pencerede) notayı.
            var map = Map((0, 1.00), (1, 1.10));
            var rep = PitchAttacher.Attach(map, Line((1.09, 60), (1.25, 62)));
            Assert.AreEqual(62, map.notes[0].pitch);
            Assert.AreEqual(60, map.notes[1].pitch);
            Assert.AreEqual(2, rep.Matched);
        }

        [Test]
        public void Chord_HigherLaneGetsHigherPitch()
        {
            var map = Map((3, 1.0), (0, 1.0));
            PitchAttacher.Attach(map, Line((1.0, 72), (1.0, 64)));
            var byLane = map.notes.OrderBy(n => n.lane).ToList();
            Assert.AreEqual(64, byLane[0].pitch);
            Assert.AreEqual(72, byLane[1].pitch);
        }

        [Test]
        public void UnmatchedMelodyNotes_BecomeGhosts_SortedByBeat()
        {
            var map = Map((0, 1.0));
            var rep = PitchAttacher.Attach(map, Line((0.5, 55), (1.0, 60), (1.6, 62), (3.0, 64)));
            Assert.AreEqual(3, rep.Ghosts);
            Assert.AreEqual(new[] { 55, 62, 64 }, map.ghosts.Select(g => g.pitch).ToArray());
            for (int i = 1; i < map.ghosts.Count; i++) Assert.Greater(map.ghosts[i].beat, map.ghosts[i - 1].beat);
        }

        [Test]
        public void NoteFarFromAnyMelodyNote_UsesNearestAndIsReported()
        {
            var map = Map((0, 1.0), (1, 10.0));
            var rep = PitchAttacher.Attach(map, Line((1.0, 60), (3.0, 67)));
            Assert.AreEqual(67, map.notes[1].pitch);
            Assert.AreEqual(1, rep.Far);
            Assert.AreEqual(7.0, rep.MaxFarSec, 1e-6);
        }

        [Test]
        public void EmptyMelody_LeavesNotesSilent()
        {
            var map = Map((0, 1.0));
            var rep = PitchAttacher.Attach(map, new List<MelodyNote>());
            Assert.AreEqual(-1, map.notes[0].pitch);
            Assert.AreEqual(1, rep.Silent);
        }

        [Test]
        public void Offset_ShiftsMelody_LaneTimeAndLengthUntouched()
        {
            var map = Map((2, 1.5));
            map.notes[0].lengthBeats = 2f;
            PitchAttacher.Attach(map, Line((1.0, 60), (3.0, 70)), offsetSec: 0.5);
            Assert.AreEqual(60, map.notes[0].pitch);
            Assert.AreEqual(2, map.notes[0].lane);
            Assert.AreEqual(3f, map.notes[0].beat, 1e-4);
            Assert.AreEqual(2f, map.notes[0].lengthBeats, 1e-6);
        }
    }
}
