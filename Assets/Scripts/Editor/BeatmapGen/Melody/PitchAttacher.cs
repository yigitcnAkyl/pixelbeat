using System;
using System.Collections.Generic;
using PixelBeat.Core;

namespace PixelBeat.EditorTools.BeatmapGen.Melody
{
    /// <summary>Perde atama raporu.</summary>
    public sealed class PitchAttachReport
    {
        public int Notes;
        /// <summary>Pencere içinde bire bir eşleşen nota sayısı.</summary>
        public int Matched;
        /// <summary>Pencerede melodi notası bulunamadı, en yakın (uzak) nota kullanıldı.</summary>
        public int Far;
        /// <summary>Melodi hattı boş olduğu için perdesiz kalan nota.</summary>
        public int Silent;
        /// <summary>Eşleşmeyen melodi notalarından üretilen hayalet sayısı.</summary>
        public int Ghosts;
        public double MaxFarSec;

        public override string ToString() =>
            $"{Notes} nota: {Matched} eşleşti, {Far} uzak eşleşme (en fazla {MaxFarSec * 1000:0} ms), {Silent} perdesiz; {Ghosts} hayalet";
    }

    /// <summary>
    /// Elle çıkarılmış / Kayıt modu haritalarına (GDD §7.3) melodi perdesi atar (GDD §7.4):
    /// her harita notasına zamanca en yakın melodi (MIDI) notasının perdesi verilir; eşleşme bire birdir
    /// (en yakın çiftler önce). Aynı anda iki nota (akor) varsa yüksek şerit yüksek perdeyi alır.
    /// Eşleşmeyen melodi notaları hayalet nota olur. Notaların şeridi, zamanı ve uzunluğu değişmez.
    /// Unity'ye bağımlı değil (Beatmap hariç), belirleyici.
    /// </summary>
    public static class PitchAttacher
    {
        public const double DefaultWindowSec = 0.30;
        private const double ChordSec = 0.04;

        public static PitchAttachReport Attach(Beatmap map, IReadOnlyList<MelodyNote> line, double offsetSec = 0,
            double windowSec = DefaultWindowSec)
        {
            var report = new PitchAttachReport { Notes = map.notes.Count };
            var tempo = map.CreateTempoMap();
            var chartTimes = new double[map.notes.Count];
            for (int i = 0; i < chartTimes.Length; i++) chartTimes[i] = tempo.BeatToTime(map.notes[i].beat);

            var melodyTimes = new double[line.Count];
            for (int j = 0; j < melodyTimes.Length; j++) melodyTimes[j] = line[j].Time + offsetSec;

            // Pencere içindeki tüm çiftler, en yakından başlayarak bire bir.
            var pairs = new List<(double dist, int note, int mel)>();
            int lo = 0;
            var order = new List<int>();
            for (int i = 0; i < chartTimes.Length; i++) order.Add(i);
            order.Sort((a, b) => chartTimes[a].CompareTo(chartTimes[b]));
            var melOrder = new List<int>();
            for (int j = 0; j < melodyTimes.Length; j++) melOrder.Add(j);
            melOrder.Sort((a, b) => melodyTimes[a].CompareTo(melodyTimes[b]));
            foreach (int i in order)
            {
                while (lo < melOrder.Count && melodyTimes[melOrder[lo]] < chartTimes[i] - windowSec) lo++;
                for (int k = lo; k < melOrder.Count && melodyTimes[melOrder[k]] <= chartTimes[i] + windowSec; k++)
                    pairs.Add((Math.Abs(melodyTimes[melOrder[k]] - chartTimes[i]), i, melOrder[k]));
            }
            pairs.Sort((a, b) =>
            {
                int c = a.dist.CompareTo(b.dist);
                if (c != 0) return c;
                c = a.note.CompareTo(b.note);
                return c != 0 ? c : a.mel.CompareTo(b.mel);
            });

            var noteMel = new int[chartTimes.Length];
            for (int i = 0; i < noteMel.Length; i++) noteMel[i] = -1;
            var melUsed = new bool[line.Count];
            foreach (var p in pairs)
            {
                if (noteMel[p.note] >= 0 || melUsed[p.mel]) continue;
                noteMel[p.note] = p.mel;
                melUsed[p.mel] = true;
            }

            // Akor: aynı anda başlayan iki nota → yüksek şerit yüksek perde.
            SwapChordPitches(map, chartTimes, order, noteMel, line);

            for (int i = 0; i < chartTimes.Length; i++)
            {
                var n = map.notes[i];
                int m = noteMel[i];
                if (m >= 0)
                {
                    report.Matched++;
                }
                else if (line.Count > 0)
                {
                    m = NearestAny(melodyTimes, melOrder, chartTimes[i]);
                    report.Far++;
                    report.MaxFarSec = Math.Max(report.MaxFarSec, Math.Abs(melodyTimes[m] - chartTimes[i]));
                }
                else
                {
                    n.pitch = -1;
                    n.velocity = 0;
                    report.Silent++;
                    continue;
                }
                n.pitch = line[m].Pitch;
                n.velocity = line[m].Velocity;
            }

            map.ghosts.Clear();
            var ghosts = new List<GhostNote>();
            for (int j = 0; j < line.Count; j++)
            {
                if (melUsed[j] || melodyTimes[j] < 0) continue;
                ghosts.Add(new GhostNote { beat = (float)tempo.TimeToBeat(melodyTimes[j]), pitch = line[j].Pitch, velocity = line[j].Velocity });
            }
            ghosts.Sort((a, b) => a.beat.CompareTo(b.beat));
            map.ghosts.AddRange(ghosts);
            report.Ghosts = ghosts.Count;
            return report;
        }

        private static void SwapChordPitches(Beatmap map, double[] times, List<int> order, int[] noteMel, IReadOnlyList<MelodyNote> line)
        {
            for (int a = 0; a + 1 < order.Count; a++)
            {
                int i = order[a], k = order[a + 1];
                if (Math.Abs(times[i] - times[k]) > ChordSec || noteMel[i] < 0 || noteMel[k] < 0) continue;
                bool iHigherLane = map.notes[i].lane > map.notes[k].lane;
                bool iHigherPitch = line[noteMel[i]].Pitch > line[noteMel[k]].Pitch;
                if (iHigherLane != iHigherPitch && map.notes[i].lane != map.notes[k].lane && line[noteMel[i]].Pitch != line[noteMel[k]].Pitch)
                {
                    int t = noteMel[i];
                    noteMel[i] = noteMel[k];
                    noteMel[k] = t;
                }
                a++; // çift tüketildi
            }
        }

        private static int NearestAny(double[] times, List<int> sortedIdx, double t)
        {
            int best = sortedIdx[0];
            double bestD = double.MaxValue;
            foreach (int j in sortedIdx)
            {
                double d = Math.Abs(times[j] - t);
                if (d < bestD) { bestD = d; best = j; }
                else if (times[j] > t) break;
            }
            return best;
        }
    }
}
