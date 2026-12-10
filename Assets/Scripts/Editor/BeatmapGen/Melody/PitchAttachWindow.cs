using System.IO;
using PixelBeat.Core;
using UnityEditor;
using UnityEngine;

namespace PixelBeat.EditorTools.BeatmapGen.Melody
{
    /// <summary>
    /// *PixelBeat > Haritaya Perde Ata*: Kayıt modu / elle yapılmış bir beatmap JSON'una MIDI'den perde ve hayalet notalar yazar
    /// (GDD §7.4). Aynı dosyanın üzerine yazar; şerit, zaman ve uzunluk değişmez.
    /// </summary>
    public class PitchAttachWindow : EditorWindow
    {
        [SerializeField] private TextAsset beatmap;
        [SerializeField] private Object midiAsset;
        [SerializeField] private int minPitch = 48;
        [SerializeField] private float offsetMs;
        [SerializeField] private float windowMs = (float)(PitchAttacher.DefaultWindowSec * 1000);
        private string report = "";

        [MenuItem("PixelBeat/Haritaya Perde Ata")]
        public static void Open() => GetWindow<PitchAttachWindow>("Perde Ata");

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Haritadaki her nota, MIDI melodisinde zamanca en yakın notanın perdesini alır. " +
                                    "Eşleşmeyen melodi notaları hayalet nota olur (önceki nota vurulduysa kendiliğinden çalar).", MessageType.Info);
            beatmap = (TextAsset)EditorGUILayout.ObjectField("Harita (JSON)", beatmap, typeof(TextAsset), false);
            midiAsset = EditorGUILayout.ObjectField("MIDI (.mid)", midiAsset, typeof(Object), false);
            minPitch = EditorGUILayout.IntField("Alt perde sınırı", minPitch);
            offsetMs = EditorGUILayout.FloatField("Offset (ms)", offsetMs);
            windowMs = EditorGUILayout.FloatField("Eşleşme penceresi (ms)", windowMs);

            using (new EditorGUI.DisabledScope(beatmap == null || midiAsset == null))
            {
                if (GUILayout.Button("Perdeleri ata")) Apply();
            }
            if (report.Length > 0) EditorGUILayout.HelpBox(report, MessageType.None);
        }

        private void Apply()
        {
            string mapPath = AssetDatabase.GetAssetPath(beatmap);
            string midiPath = AssetDatabase.GetAssetPath(midiAsset);
            report = AttachFile(mapPath, midiPath, minPitch, offsetMs / 1000.0, windowMs / 1000.0).ToString();
            Debug.Log($"[Perde Ata] {mapPath}: {report}");
        }

        /// <summary>Dosyadaki haritaya perde atar ve yerine yazar.</summary>
        public static PitchAttachReport AttachFile(string mapPath, string midiPath, int minPitch = 48, double offsetSec = 0,
            double windowSec = PitchAttacher.DefaultWindowSec)
        {
            var midi = MidiReader.Read(File.ReadAllBytes(midiPath));
            var line = MelodyExtractor.Extract(midi.Notes, new MelodyExtractSettings { MinPitch = minPitch });
            var map = Beatmap.FromJson(File.ReadAllText(mapPath));
            var rep = PitchAttacher.Attach(map, line, offsetSec, windowSec);
            File.WriteAllText(mapPath, JsonUtility.ToJson(map, true));
            AssetDatabase.ImportAsset(mapPath);
            return rep;
        }
    }
}
