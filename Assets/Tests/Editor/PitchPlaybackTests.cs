using System.Collections.Generic;
using NUnit.Framework;
using PixelBeat.Core;
using PixelBeat.Gameplay;
using UnityEngine;

namespace PixelBeat.Tests
{
    /// <summary>GDD §7.4: nota perdesi, hayalet notalar ve hayalet çalma kararı. 120 BPM: 1 beat = 0.5 sn.</summary>
    public class PitchPlaybackTests
    {
        private static Beatmap Map(params (float beat, int pitch)[] notes)
        {
            var map = new Beatmap { bpm = 120f };
            foreach (var n in notes) map.notes.Add(new BeatmapNote { lane = 0, beat = n.beat, pitch = n.pitch, velocity = 90 });
            return map;
        }

        private static List<ChartGhost> Tick(GhostPlanner planner, double t)
        {
            var list = new List<ChartGhost>();
            planner.Tick(t, list);
            return list;
        }

        [Test]
        public void JsonRoundTrip_KeepsPitchVelocityAndGhosts()
        {
            var map = Map((1f, 60), (2f, 64));
            map.ghosts.Add(new GhostNote { beat = 1.5f, pitch = 62, velocity = 70 });
            var back = Beatmap.FromJson(JsonUtility.ToJson(map));
            Assert.AreEqual(60, back.notes[0].pitch);
            Assert.AreEqual(90, back.notes[0].velocity);
            Assert.AreEqual(1, back.ghosts.Count);
            Assert.AreEqual(62, back.ghosts[0].pitch);
            Assert.AreEqual(1.5f, back.ghosts[0].beat, 1e-4);
        }

        [Test]
        public void OldJson_WithoutPitch_DefaultsToSilent()
        {
            var back = Beatmap.FromJson("{\"bpm\":120,\"notes\":[{\"lane\":1,\"beat\":2,\"lengthBeats\":0}]}");
            Assert.AreEqual(-1, back.notes[0].pitch);
            Assert.IsNotNull(back.ghosts);
            Assert.AreEqual(0, back.ghosts.Count);
        }

        [Test]
        public void Chart_CarriesPitchAndGhostTimes()
        {
            var map = Map((2f, 67));
            map.ghosts.Add(new GhostNote { beat = 3f, pitch = 69, velocity = 50 });
            map.ghosts.Add(new GhostNote { beat = 4f, pitch = -1 }); // perdesiz: yok sayılır
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            Assert.AreEqual(67, chart.Notes[0].Pitch);
            Assert.AreEqual(90, chart.Notes[0].Velocity);
            Assert.AreEqual(1, chart.Ghosts.Count);
            Assert.AreEqual(1.5, chart.Ghosts[0].TimeSec, 1e-6);
        }

        [Test]
        public void Ghost_PlaysWhenPreviousNoteHit()
        {
            var map = Map((1f, 60), (4f, 64));
            map.ghosts.Add(new GhostNote { beat = 2f, pitch = 62 });
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            chart.Notes[0].State = NoteState.Hit;
            Assert.AreEqual(0, Tick(planner, 0.9).Count);
            var played = Tick(planner, 1.0);
            Assert.AreEqual(1, played.Count);
            Assert.AreEqual(62, played[0].Pitch);
            Assert.AreEqual(0, Tick(planner, 1.1).Count, "aynı hayalet iki kez çalmaz");
        }

        [Test]
        public void Ghost_SilentWhenPreviousNoteMissed()
        {
            var map = Map((1f, 60));
            map.ghosts.Add(new GhostNote { beat = 2f, pitch = 62 });
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            chart.Notes[0].State = NoteState.Missed;
            Assert.AreEqual(0, Tick(planner, 1.2).Count);
        }

        [Test]
        public void Ghost_SilentBeforeFirstNote()
        {
            var map = Map((4f, 60));
            map.ghosts.Add(new GhostNote { beat = 1f, pitch = 62 });
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            Assert.AreEqual(0, Tick(planner, 1.0).Count);
        }

        [Test]
        public void Ghost_WaitsForPendingNote_ThenPlaysOrDrops()
        {
            var map = Map((1f, 60));
            map.ghosts.Add(new GhostNote { beat = 1.1f, pitch = 62 }); // 0.55 sn; nota 0.5 sn
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            Assert.AreEqual(0, Tick(planner, 0.6).Count, "nota henüz değerlendirilmedi");
            chart.Notes[0].State = NoteState.Hit;
            Assert.AreEqual(1, Tick(planner, 0.62).Count, "vurulunca çalar");

            planner.Load(chart);
            chart.Notes[0].State = NoteState.Pending;
            Tick(planner, 0.6);
            Assert.AreEqual(0, Tick(planner, 0.55 + GhostPlanner.MaxLateSec + 0.05).Count, "çok geç: atılır");
            chart.Notes[0].State = NoteState.Hit;
            Assert.AreEqual(0, Tick(planner, 5).Count);
        }

        [Test]
        public void Ghost_ChordAnchor_AnyMissedSilences()
        {
            var map = new Beatmap { bpm = 120f };
            map.notes.Add(new BeatmapNote { lane = 0, beat = 1f, pitch = 60 });
            map.notes.Add(new BeatmapNote { lane = 3, beat = 1f, pitch = 67 });
            map.ghosts.Add(new GhostNote { beat = 2f, pitch = 62 });
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            chart.Notes[0].State = NoteState.Hit;
            chart.Notes[1].State = NoteState.Missed;
            Assert.AreEqual(0, Tick(planner, 1.1).Count);
        }

        [Test]
        public void Ghost_PlaysWhileHoldIsBeingHeld()
        {
            var map = Map((1f, 60));
            map.notes[0].lengthBeats = 4f; // 0.5–2.5 sn
            map.ghosts.Add(new GhostNote { beat = 3f, pitch = 62 }); // 1.5 sn
            var chart = NoteChart.FromBeatmap(map, logWarnings: false);
            var planner = new GhostPlanner();
            planner.Load(chart);
            chart.Notes[0].State = NoteState.Holding;
            Assert.AreEqual(1, Tick(planner, 1.5).Count);
        }

        [Test]
        public void Chart_HasPitch_OnlyWhenSomeNoteHasPitch()
        {
            Assert.IsTrue(NoteChart.FromBeatmap(Map((1f, 60)), logWarnings: false).HasPitch);
            var silent = new Beatmap { bpm = 120f };
            silent.notes.Add(new BeatmapNote { lane = 0, beat = 1f });
            Assert.IsFalse(NoteChart.FromBeatmap(silent, logWarnings: false).HasPitch);
        }
    }
}
