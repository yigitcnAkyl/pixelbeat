using System.Collections.Generic;
using UnityEngine;

namespace PixelBeat.Audio
{
    /// <summary>
    /// Sentez piyano notalarını çalar (GDD §7.4): perde başına <see cref="PianoSynth"/> klibi (önbellekli) ve
    /// <see cref="VoiceCount"/> sesli bir AudioSource havuzu. Havuz dolunca en eski ses kesilir.
    /// Hold notada tutulan ses <see cref="Release"/> ile kısa sönümle biter.
    /// </summary>
    public class PianoPlayer : MonoBehaviour
    {
        public const int VoiceCount = 16;
        private const float ReleaseSec = 0.15f;
        private const int DefaultVelocity = 100;

        private AudioSource[] voices;
        private float[] voiceGain;      // çalındığı andaki ses düzeyi
        private float[] releaseLeft;    // > 0: sönüyor (kalan sn)
        private int[] generation;
        private double[] startedAt;
        private readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();

        /// <summary>Ana ses düzeyi 0–1 (oyunda müzik sesi ayarı).</summary>
        public float Volume { get; set; } = 1f;

        private void Awake() => EnsureVoices();

        private void EnsureVoices()
        {
            if (voices != null) return;
            voices = new AudioSource[VoiceCount];
            voiceGain = new float[VoiceCount];
            releaseLeft = new float[VoiceCount];
            generation = new int[VoiceCount];
            startedAt = new double[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                voices[i] = src;
            }
        }

        /// <summary>Verilen perdelerin klipleri hazır olur (yoksa üretilir). Şarkı başlamadan çağrılmalı.</summary>
        public void Prepare(IEnumerable<int> pitches)
        {
            foreach (int p in pitches)
                if (p >= 0) GetClip(PianoSynth.FoldPitch(p));
        }

        public bool IsReady(int pitch) => clips.ContainsKey(PianoSynth.FoldPitch(pitch));

        private AudioClip GetClip(int foldedPitch)
        {
            if (clips.TryGetValue(foldedPitch, out var clip)) return clip;
            var data = PianoSynth.Render(foldedPitch);
            clip = AudioClip.Create($"Piano_{foldedPitch}", data.Length, 1, PianoSynth.DefaultSampleRate, false);
            clip.SetData(data, 0);
            clips[foldedPitch] = clip;
            return clip;
        }

        /// <summary>Notayı çalar; <see cref="Release"/> için tutamak (ses) döndürür.</summary>
        public int Play(int pitch, int velocity = 0, float gain = 1f)
        {
            if (pitch < 0) return -1;
            EnsureVoices();
            int v = PickVoice();
            if (velocity <= 0) velocity = DefaultVelocity;
            float vol = Mathf.Clamp01((0.3f + 0.7f * Mathf.Clamp01(velocity / 127f)) * gain * Volume);
            var src = voices[v];
            src.Stop();
            src.clip = GetClip(PianoSynth.FoldPitch(pitch));
            src.volume = vol;
            src.Play();
            voiceGain[v] = vol;
            releaseLeft[v] = 0f;
            generation[v]++;
            startedAt[v] = Time.unscaledTimeAsDouble;
            return generation[v] * VoiceCount + v;
        }

        /// <summary>Tutamağın sesini kısa bir sönümle keser (hold bırakıldı / kırıldı). Eski tutamak yok sayılır.</summary>
        public void Release(int handle)
        {
            if (handle < 0 || voices == null) return;
            int v = handle % VoiceCount;
            if (generation[v] * VoiceCount + v != handle || !voices[v].isPlaying) return;
            releaseLeft[v] = ReleaseSec;
        }

        public void StopAll()
        {
            if (voices == null) return;
            for (int i = 0; i < VoiceCount; i++)
            {
                voices[i].Stop();
                releaseLeft[i] = 0f;
            }
        }

        private int PickVoice()
        {
            int oldest = 0;
            for (int i = 0; i < VoiceCount; i++)
            {
                if (!voices[i].isPlaying) return i;
                if (startedAt[i] < startedAt[oldest]) oldest = i;
            }
            return oldest;
        }

        private void Update()
        {
            if (voices == null) return;
            for (int i = 0; i < VoiceCount; i++)
            {
                if (releaseLeft[i] <= 0f) continue;
                releaseLeft[i] -= Time.unscaledDeltaTime;
                if (releaseLeft[i] <= 0f)
                {
                    voices[i].Stop();
                    continue;
                }
                voices[i].volume = voiceGain[i] * (releaseLeft[i] / ReleaseSec);
            }
        }
    }
}
