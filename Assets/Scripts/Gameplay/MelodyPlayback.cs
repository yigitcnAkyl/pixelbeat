using System.Collections.Generic;
using PixelBeat.Audio;
using PixelBeat.Core;
using UnityEngine;

namespace PixelBeat.Gameplay
{
    /// <summary>
    /// Piano Tiles tarzı çalma (GDD §7.4): doğru vuruşta notanın perdesi piyanoyla çalar, hold'da tutuldukça sürer.
    /// Haritadan elenen melodi notaları (hayalet) önceki nota doğru vurulduysa zamanında kendiliğinden çalar
    /// (<see cref="GhostPlanner"/>). Ses düzeyi: Conductor.Volume (müzik sesi ayarı).
    /// </summary>
    public class MelodyPlayback : MonoBehaviour
    {
        [SerializeField] private Conductor conductor;
        [SerializeField] private JudgementSystem judgementSystem;
        [SerializeField] private SongLoader songLoader;

        [Tooltip("Hayalet (otomatik) notaların ses düzeyi çarpanı.")]
        [SerializeField, Range(0f, 1f)] private float ghostGain = 0.7f;

        private PianoPlayer piano;
        private readonly GhostPlanner planner = new GhostPlanner();
        private readonly Dictionary<ChartNote, int> holds = new Dictionary<ChartNote, int>();
        private readonly List<ChartGhost> due = new List<ChartGhost>();

        public PianoPlayer Piano => piano;

        private void Awake()
        {
            piano = GetComponent<PianoPlayer>();
            if (piano == null) piano = gameObject.AddComponent<PianoPlayer>();
        }

        private void OnEnable()
        {
            songLoader.ChartLoading += OnChartLoading;
            songLoader.SongSuspended += OnSuspended;
            judgementSystem.NoteJudged += OnNoteJudged;
        }

        private void OnDisable()
        {
            songLoader.ChartLoading -= OnChartLoading;
            songLoader.SongSuspended -= OnSuspended;
            judgementSystem.NoteJudged -= OnNoteJudged;
        }

        private void OnChartLoading(NoteChart chart)
        {
            Clear();
            if (!chart.HasPitch) return;
            var pitches = new HashSet<int>();
            foreach (var n in chart.Notes) if (n.Pitch >= 0) pitches.Add(n.Pitch);
            foreach (var g in chart.Ghosts) pitches.Add(g.Pitch);
            piano.Prepare(pitches);
            planner.Load(chart);
        }

        private void OnSuspended()
        {
            Clear();
        }

        private void Clear()
        {
            piano.StopAll();
            holds.Clear();
            planner.Load(null);
        }

        private void Update()
        {
            piano.Volume = conductor.Volume;
            if (!conductor.IsPlaying) return;
            due.Clear();
            planner.Tick(conductor.SongPositionSec, due);
            foreach (var g in due) piano.Play(g.Pitch, g.Velocity, ghostGain);
        }

        private void OnNoteJudged(ChartNote note, JudgementKind kind, Judgement result, double diff)
        {
            if (note.Pitch < 0) return;
            if (kind == JudgementKind.Press)
            {
                if (result == Judgement.Miss) return;
                int handle = piano.Play(note.Pitch, note.Velocity);
                if (note.IsHold) holds[note] = handle;
            }
            else if (holds.TryGetValue(note, out int h))
            {
                holds.Remove(note);
                piano.Release(h);
            }
        }
    }
}
