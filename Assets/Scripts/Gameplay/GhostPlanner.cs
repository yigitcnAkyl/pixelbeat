using System.Collections.Generic;

namespace PixelBeat.Gameplay
{
    /// <summary>
    /// Hayalet melodi notalarının (GDD §7.4) ne zaman çalacağına karar verir. Piano Tiles'taki gibi melodi oyuncuya bağlıdır:
    /// hayalet notadan hemen önceki nota(lar) doğru vurulduysa (Hit / Holding) hayalet zamanında çalar,
    /// kaçırıldıysa (Missed) ya da öncesinde hiç nota yoksa sessiz kalır.
    /// Önceki nota henüz değerlendirilmediyse (vuruş penceresi açık) bekler; <see cref="MaxLateSec"/> aşılırsa atar.
    /// Unity'ye bağımlı değil (test edilebilir).
    /// </summary>
    public class GhostPlanner
    {
        /// <summary>Beklemeden dolayı en fazla bu kadar geç çalınır.</summary>
        public const double MaxLateSec = 0.3;
        private const double Eps = 1e-6;

        private NoteChart chart;
        private int[] anchorFirst;   // hayalet başına: önceki nota grubunun ilk indeksi (-1 = yok)
        private int[] anchorCount;
        private int next;
        private readonly List<int> pending = new List<int>();

        public void Load(NoteChart newChart)
        {
            chart = newChart;
            next = 0;
            pending.Clear();
            if (chart == null)
            {
                anchorFirst = anchorCount = null;
                return;
            }

            var ghosts = chart.Ghosts;
            var notes = chart.Notes;
            anchorFirst = new int[ghosts.Count];
            anchorCount = new int[ghosts.Count];
            int n = 0; // notes[0..n) zamanı ghost'tan önce
            for (int g = 0; g < ghosts.Count; g++)
            {
                while (n < notes.Count && notes[n].TimeSec < ghosts[g].TimeSec - Eps) n++;
                if (n == 0)
                {
                    anchorFirst[g] = -1;
                    anchorCount[g] = 0;
                    continue;
                }

                // Aynı anda başlayan nota grubu (akor) hep birlikte anchor.
                int first = n - 1;
                while (first > 0 && notes[first - 1].TimeSec >= notes[n - 1].TimeSec - Eps) first--;
                anchorFirst[g] = first;
                anchorCount[g] = n - first;
            }
        }

        /// <summary>Şarkı zamanına kadar zamanı gelen hayaletlerden çalınacak olanları <paramref name="toPlay"/>'e ekler.</summary>
        public void Tick(double songTime, List<ChartGhost> toPlay)
        {
            if (chart == null) return;
            var ghosts = chart.Ghosts;
            while (next < ghosts.Count && ghosts[next].TimeSec <= songTime) pending.Add(next++);

            for (int i = 0; i < pending.Count;)
            {
                int g = pending[i];
                var verdict = Evaluate(g);
                bool tooLate = songTime - ghosts[g].TimeSec > MaxLateSec;
                if (verdict == Verdict.Play) toPlay.Add(ghosts[g]);
                if (verdict == Verdict.Wait && !tooLate) { i++; continue; }
                pending.RemoveAt(i);
            }
        }

        private enum Verdict { Play, Wait, Skip }

        private Verdict Evaluate(int g)
        {
            if (anchorFirst[g] < 0) return Verdict.Skip;
            bool waiting = false;
            for (int k = 0; k < anchorCount[g]; k++)
            {
                switch (chart.Notes[anchorFirst[g] + k].State)
                {
                    case NoteState.Missed: return Verdict.Skip;
                    case NoteState.Pending: waiting = true; break;
                }
            }
            return waiting ? Verdict.Wait : Verdict.Play;
        }
    }
}
