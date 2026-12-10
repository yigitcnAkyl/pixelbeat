using System.Collections.Generic;
using PixelBeat.Core;
using UnityEngine;

namespace PixelBeat.Gameplay
{
    public enum NoteState
    {
        /// <summary>Henüz basılmadı.</summary>
        Pending,
        /// <summary>Hold: başı basıldı, tutuluyor.</summary>
        Holding,
        /// <summary>Tamamlandı (tap vuruldu / hold bırakışı değerlendirildi).</summary>
        Hit,
        /// <summary>Kaçırıldı ya da hold kırıldı. Gri olarak akmaya devam eder.</summary>
        Missed
    }

    /// <summary>Oyun sırasında bir notanın durumu.</summary>
    public class ChartNote
    {
        public int Lane { get; }
        public double Beat { get; }
        public double LengthBeats { get; }
        public double TimeSec { get; }
        /// <summary>Hold kuyruğunun sonu (sn). Tap için TimeSec.</summary>
        public double EndTimeSec { get; }
        public bool IsHold => LengthBeats > 0;

        public NoteState State { get; set; }
        /// <summary>Basış sonucu (tap'in tek sonucu).</summary>
        public Judgement Result { get; set; }
        /// <summary>Hold bırakış sonucu.</summary>
        public Judgement ReleaseResult { get; set; }

        /// <summary>
        /// Hold gövdesinin bu şarkı zamanına kadarki kısmı "yendi" (çizilmez). Basılmadıysa TimeSec;
        /// tutulurken şimdiki zaman; bırakıldı/kırıldıysa bırakış anı.
        /// </summary>
        public double HeldUntilSec { get; set; }

        /// <summary>Vurulunca çalan MIDI perdesi; -1 = sessiz.</summary>
        public int Pitch { get; }
        /// <summary>MIDI velocity (0 = varsayılan).</summary>
        public int Velocity { get; }

        public ChartNote(int lane, double beat, double lengthBeats, TempoMap tempo, int pitch = -1, int velocity = 0)
        {
            Pitch = pitch;
            Velocity = velocity;
            Lane = lane;
            Beat = beat;
            LengthBeats = lengthBeats > 0 ? lengthBeats : 0;
            TimeSec = tempo.BeatToTime(beat);
            EndTimeSec = tempo.BeatToTime(beat + LengthBeats);
            HeldUntilSec = TimeSec;
            State = NoteState.Pending;
        }
    }

    /// <summary>Haritada nota olmayan, oyuncunun akışı bozulmadıysa kendiliğinden çalan melodi notası (GDD §7.4).</summary>
    public class ChartGhost
    {
        public double TimeSec { get; }
        public int Pitch { get; }
        public int Velocity { get; }

        public ChartGhost(double timeSec, int pitch, int velocity)
        {
            TimeSec = timeSec;
            Pitch = pitch;
            Velocity = velocity;
        }
    }

    /// <summary>Beatmap'ten üretilen, zamana göre sıralı nota listesi.</summary>
    public class NoteChart
    {
        public const int LaneCount = 4;

        private readonly List<ChartNote> notes = new List<ChartNote>();
        private readonly List<ChartGhost> ghosts = new List<ChartGhost>();
        private readonly List<ChartNote>[] byLane = new List<ChartNote>[LaneCount];

        public IReadOnlyList<ChartNote> Notes => notes;
        /// <summary>Zamana göre sıralı hayalet melodi notaları.</summary>
        public IReadOnlyList<ChartGhost> Ghosts => ghosts;
        /// <summary>Haritada perdesi olan en az bir nota var (Piano Tiles tarzı çalma, GDD §7.4).</summary>
        public bool HasPitch { get; private set; }
        public double LastBeat { get; private set; }

        /// <summary>Haritanın beat ↔ zaman dönüşümü (sabit ya da değişken tempo).</summary>
        public TempoMap Tempo { get; private set; }

        public IReadOnlyList<ChartNote> LaneNotes(int lane) => byLane[lane];

        public static NoteChart FromBeatmap(Beatmap map, bool logWarnings = true)
        {
            var chart = new NoteChart();
            for (int i = 0; i < LaneCount; i++) chart.byLane[i] = new List<ChartNote>();

            var tempo = map.CreateTempoMap();
            chart.Tempo = tempo;
            foreach (var n in map.notes)
            {
                if (n.lane < 0 || n.lane >= LaneCount)
                {
                    if (logWarnings) Debug.LogWarning($"[NoteChart] Geçersiz şerit {n.lane} (beat {n.beat}), atlandı.");
                    continue;
                }

                var note = new ChartNote(n.lane, n.beat, n.lengthBeats, tempo, n.pitch, n.velocity);
                chart.notes.Add(note);
                if (note.Pitch >= 0) chart.HasPitch = true;
                chart.byLane[n.lane].Add(note);
                if (n.beat + note.LengthBeats > chart.LastBeat) chart.LastBeat = n.beat + note.LengthBeats;
            }

            if (map.ghosts != null)
                foreach (var g in map.ghosts)
                    if (g.pitch >= 0) chart.ghosts.Add(new ChartGhost(tempo.BeatToTime(g.beat), g.pitch, g.velocity));
            chart.ghosts.Sort((a, b) => a.TimeSec.CompareTo(b.TimeSec));

            chart.notes.Sort((a, b) => a.TimeSec.CompareTo(b.TimeSec));
            foreach (var list in chart.byLane) list.Sort((a, b) => a.TimeSec.CompareTo(b.TimeSec));

            if (logWarnings)
                foreach (var issue in chart.Validate())
                    Debug.LogWarning($"[NoteChart] {issue}");

            return chart;
        }

        /// <summary>
        /// Harita hatalarını döndürür (silmez). Şimdilik: aynı şeritte hold sürerken (bitişi dahil) başlayan nota.
        /// </summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            for (int lane = 0; lane < LaneCount; lane++)
            {
                ChartNote activeHold = null;
                foreach (var note in byLane[lane])
                {
                    if (activeHold != null && note.Beat <= activeHold.Beat + activeHold.LengthBeats)
                    {
                        issues.Add($"Şerit {lane}: beat {note.Beat} notası, beat {activeHold.Beat} hold'u " +
                                   $"(bitiş {activeHold.Beat + activeHold.LengthBeats}) sürerken başlıyor.");
                    }

                    if (note.IsHold && (activeHold == null || note.Beat + note.LengthBeats > activeHold.Beat + activeHold.LengthBeats))
                        activeHold = note;
                }
            }
            return issues;
        }
    }
}
