using PixelBeat.Core;
using PixelBeat.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelBeat.EditorTools
{
    /// <summary>
    /// Main sahnesinde SongLoader objesine <see cref="MelodyPlayback"/> ekler ve referanslarını bağlar (idempotent).
    /// </summary>
    public static class MelodyPlaybackSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("PixelBeat/Melodi Çalmayı Sahneye Ekle")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var loader = Object.FindFirstObjectByType<SongLoader>();
            var conductor = Object.FindFirstObjectByType<Conductor>();
            var judgement = Object.FindFirstObjectByType<JudgementSystem>();
            if (loader == null || conductor == null || judgement == null)
            {
                Debug.LogError("[Melodi Çalma] SongLoader / Conductor / JudgementSystem sahnede bulunamadı.");
                return;
            }

            var playback = loader.GetComponent<MelodyPlayback>();
            if (playback == null) playback = loader.gameObject.AddComponent<MelodyPlayback>();

            var so = new SerializedObject(playback);
            so.FindProperty("conductor").objectReferenceValue = conductor;
            so.FindProperty("judgementSystem").objectReferenceValue = judgement;
            so.FindProperty("songLoader").objectReferenceValue = loader;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Melodi Çalma] MelodyPlayback sahneye eklendi ve bağlandı.");
        }
    }
}
