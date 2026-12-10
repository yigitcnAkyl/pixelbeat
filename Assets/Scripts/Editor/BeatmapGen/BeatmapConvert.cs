using PixelBeat.Core;

namespace PixelBeat.EditorTools.BeatmapGen
{
    /// <summary>Üretici sonucu → <see cref="Beatmap"/> nota listeleri (perde, velocity ve hayalet notalar dahil).</summary>
    public static class BeatmapConvert
    {
        /// <summary>Haritanın notalarını ve hayaletlerini sonuçla değiştirir; başlık, tempo vb. korunur.</summary>
        public static void ApplyNotes(Beatmap map, GeneratorResult r)
        {
            map.notes.Clear();
            map.ghosts.Clear();
            foreach (var n in r.Notes)
                map.notes.Add(new BeatmapNote
                {
                    lane = n.Lane, beat = (float)n.Beat, lengthBeats = (float)n.LengthBeats, pitch = n.Pitch, velocity = n.Velocity,
                });
            foreach (var g in r.Ghosts)
                map.ghosts.Add(new GhostNote { beat = (float)g.Beat, pitch = g.Pitch, velocity = g.Velocity });
        }
    }
}
