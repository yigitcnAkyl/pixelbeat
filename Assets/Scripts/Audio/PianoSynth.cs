using System;

namespace PixelBeat.Audio
{
    /// <summary>
    /// Kodla sentezlenmiş piyano benzeri nota (GDD §7.4): hafif tel uyumsuzluğu (inharmonicity) olan harmonikler,
    /// üst harmoniklerin daha hızlı sönmesi, iki hafif akortsuz tel (koro) ve kısa çekiç gürültüsü.
    /// Unity'ye bağımlı değil, belirleyici (aynı perde → aynı örnekler); testlenebilir.
    /// </summary>
    public static class PianoSynth
    {
        public const int MinPitch = 36;
        public const int MaxPitch = 96;
        public const int DefaultSampleRate = 22050;

        /// <summary>Aralık dışı perdeyi oktav kaydırarak [MinPitch, MaxPitch] içine alır.</summary>
        public static int FoldPitch(int pitch)
        {
            while (pitch < MinPitch) pitch += 12;
            while (pitch > MaxPitch) pitch -= 12;
            return pitch;
        }

        public static double Frequency(int pitch) => 440.0 * Math.Pow(2.0, (pitch - 69) / 12.0);

        /// <summary>Notanın doğal uzunluğu (sn): bas uzun, tiz kısa.</summary>
        public static double DurationSec(int pitch)
        {
            double t = (FoldPitch(pitch) - MinPitch) / (double)(MaxPitch - MinPitch);
            return 3.0 - 1.6 * t;
        }

        /// <summary>Tek kanallı örnekler, tepe ≈ 0.8.</summary>
        public static float[] Render(int pitch, int sampleRate = DefaultSampleRate)
        {
            pitch = FoldPitch(pitch);
            double f0 = Frequency(pitch);
            double dur = DurationSec(pitch);
            int count = (int)(dur * sampleRate);
            var data = new double[count];

            double pos = (pitch - MinPitch) / (double)(MaxPitch - MinPitch); // 0 bas … 1 tiz
            double inharm = 0.00008 * Math.Pow(2.0, 2.5 * pos);              // tizde daha uyumsuz
            double baseDecay = 2.2 - 1.2 * pos;                              // temel harmoniğin zaman sabiti (sn)
            double nyquist = sampleRate * 0.45;

            // İki tel: biri hafif akortsuz (koro). Her harmonik sönümlü bir fazör (karmaşık sayı) olarak ilerletilir:
            // örnek başına bir karmaşık çarpma (sin/exp çağrısı yok → telefonda hızlı yüklenir).
            double[] detune = { 1.0, 1.0 + 0.0012 };
            for (int k = 1; k <= 12; k++)
            {
                double fk = k * f0 * Math.Sqrt(1.0 + inharm * k * k);
                if (fk > nyquist || fk > 9000) break;
                double amp = Math.Pow(k, -1.15) * (k == 2 ? 1.15 : 1.0);
                double decay = baseDecay / (1.0 + 0.55 * (k - 1));
                double r = Math.Exp(-1.0 / (decay * sampleRate));
                int strings = k <= 6 ? detune.Length : 1;
                for (int s = 0; s < strings; s++)
                {
                    double w = 2.0 * Math.PI * fk * detune[s] / sampleRate;
                    double phase = 0.7 * k + s * 1.3; // sabit faz: belirleyici
                    double a = amp * (s == 0 ? 0.6 : 0.4);
                    double zr = a * Math.Cos(phase), zi = a * Math.Sin(phase);
                    double mr = r * Math.Cos(w), mi = r * Math.Sin(w);
                    for (int i = 0; i < count; i++)
                    {
                        data[i] += zi; // Im kısmı = a·r^i·sin(w·i + faz)
                        double nr = zr * mr - zi * mi;
                        zi = zr * mi + zi * mr;
                        zr = nr;
                    }
                }
            }

            // Çekiç: ilk ~12 ms'de belirleyici gürültü (basit LCG).
            uint seed = 12345u + (uint)pitch * 7919u;
            int hammer = Math.Min(count, (int)(0.012 * sampleRate));
            double lp = 0;
            for (int i = 0; i < hammer; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                double noise = (seed >> 8) / (double)(1 << 24) * 2.0 - 1.0;
                lp += 0.35 * (noise - lp);
                data[i] += 0.5 * lp * (1.0 - i / (double)hammer) * (0.4 + 0.6 * pos);
            }

            // Atak (2 ms) ve son 40 ms sönüm: tık sesi olmasın.
            int attack = Math.Max(1, (int)(0.002 * sampleRate));
            int tail = Math.Min(count, (int)(0.04 * sampleRate));
            double peak = 0;
            for (int i = 0; i < count; i++)
            {
                if (i < attack) data[i] *= i / (double)attack;
                if (i >= count - tail) data[i] *= (count - 1 - i) / (double)tail;
                peak = Math.Max(peak, Math.Abs(data[i]));
            }

            var result = new float[count];
            double gain = peak > 0 ? 0.8 / peak : 0;
            for (int i = 0; i < count; i++) result[i] = (float)(data[i] * gain);
            return result;
        }
    }
}
