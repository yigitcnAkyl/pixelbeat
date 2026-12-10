using System;
using System.Collections.Generic;
using PixelBeat.Core;

namespace PixelBeat.EditorTools.BeatmapGen
{
    /// <summary>Haritada nota olmayan melodi notası (GDD §7.4).</summary>
    public sealed class GeneratedGhost
    {
        public double Time;
        public double Beat;
        public int Pitch;
        public int Velocity;
    }
}

namespace PixelBeat.EditorTools.BeatmapGen.Melody
{
    /// <summary>
    /// Haritaya girmeyen melodi notalarını hayalet nota olarak toplar: tam melodi hattı eksi haritadaki notalar.
    /// Eşleşme: aynı perde ve aynı an (±<see cref="MatchToleranceSec"/>). Unity'ye bağımlı değil.
    /// </summary>
    public static class GhostBuilder
    {
        public const double MatchToleranceSec = 0.001;

        public static List<GeneratedGhost> Build(IReadOnlyList<MelodyNote> fullLine, IReadOnlyList<GeneratedNote> chartNotes,
            TempoMap tempo, double offsetSec)
        {
            var result = new List<GeneratedGhost>();
            var consumed = new bool[chartNotes.Count];
            foreach (var m in fullLine)
            {
                double t = m.Time + offsetSec;
                if (t < 0) continue;
                if (TryConsume(chartNotes, consumed, t, m.Pitch)) continue;
                result.Add(new GeneratedGhost { Time = t, Beat = tempo.TimeToBeat(t), Pitch = m.Pitch, Velocity = m.Velocity });
            }
            result.Sort((a, b) => a.Time.CompareTo(b.Time));
            return result;
        }

        private static bool TryConsume(IReadOnlyList<GeneratedNote> notes, bool[] consumed, double time, int pitch)
        {
            for (int i = 0; i < notes.Count; i++)
            {
                if (consumed[i] || notes[i].Pitch != pitch || Math.Abs(notes[i].Time - time) > MatchToleranceSec) continue;
                consumed[i] = true;
                return true;
            }
            return false;
        }
    }
}
