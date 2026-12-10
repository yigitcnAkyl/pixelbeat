using System.IO;
using PixelBeat.Core;
using PixelBeat.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PixelBeat.EditorTools.BeatmapGen.Melody
{
    /// <summary>
    /// Mevcut melodi haritalarını (<c>&lt;ad&gt;_easy|normal|hard.json</c>) ses analizi yapmadan yeniden üretir:
    /// beat zamanları var olan haritadan alınır, notalar MIDI'den yeniden çıkarılır (perde + hayalet notalar dahil).
    /// </summary>
    public static class MelodyRegenerator
    {
        private const string Folder = "Assets/Data/Beatmaps";

        [MenuItem("PixelBeat/Melodi Haritalarını Yenile (Lumière)")]
        public static void RegenerateLumiere() => Regenerate("lumiere", "Assets/Audio/Midi/lumiere_basicpitch.mid");

        public static void Regenerate(string name, string midiPath, int minPitch = 48, double offsetSec = 0)
        {
            var midi = MidiReader.Read(File.ReadAllBytes(midiPath));
            var melody = MelodyExtractor.Extract(midi.Notes, new MelodyExtractSettings { MinPitch = minPitch });
            Debug.Log($"[Melodi Yenile] MIDI {midi.Notes.Count} nota → melodi hattı {melody.Count}");

            foreach (var d in new[] { MelodyDifficulty.Easy, MelodyDifficulty.Normal, MelodyDifficulty.Hard })
            {
                var preset = MelodyPreset.For(d);
                string path = $"{Folder}/{name}_{preset.Suffix}.json";
                if (!File.Exists(path)) { Debug.LogWarning($"[Melodi Yenile] {path} yok, atlandı."); continue; }

                var map = Beatmap.FromJson(File.ReadAllText(path));
                var result = MelodyGenerator.Generate(melody, map.beatTimes, preset, offsetSec);
                BeatmapConvert.ApplyNotes(map, result);
                File.WriteAllText(path, JsonUtility.ToJson(map, true));
                AssetDatabase.ImportAsset(path);

                var issues = NoteChart.FromBeatmap(Beatmap.FromJson(File.ReadAllText(path)), logWarnings: false).Validate();
                Debug.Log($"[Melodi Yenile] {path}: {result.Notes.Count} nota + {result.Ghosts.Count} hayalet, " +
                          $"denetim {result.Warnings.Count + issues.Count} sorun");
            }
        }
    }
}
