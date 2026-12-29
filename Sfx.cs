using System;
using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Звук синтезируется на лету, как в C++ версии (base.h: Sfx), плюс 3D-источники, реверберация улиц,
    // дождь, гул города, гром и музыкальная петля.
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        public AudioClip rain, cityHum, thunder, hit, reload, hack, step, stepHeavy, pickup, hurt, ui, boom, alarm, kill, deny, music, dash, engine, hover, whistle, punch;
        public readonly AudioClip[] shot = new AudioClip[6];
        // Оружие по классам: у каждого 3 варианта (очередь не звучит как одна копия) и версия «издалека».
        public enum G { Pistol, Smg, Shotgun, Rifle, Handgun, Carbine, Drone, Hmg, Cannon, Suppressed }
        AudioClip[][] gunNear; AudioClip[] gunFar; readonly int[] gunRR = new int[10];
        static Gun GunDef(G k)
        {
            switch (k)
            {
                case G.Pistol: return new Gun { dur = 1.0f, f0 = 190, f1 = 62, thumpK = 30, thumpG = 0.9f, noiseK = 42, cut0 = 9000, cut1 = 900, mechT = 0.028f, mechF = 3100, tailLen = 0.8f, tailG = 0.32f, gain = 1.0f, ring = 0.12f, ringF = 2300, casing = 0.05f };
                case G.Smg: return new Gun { dur = 0.6f, f0 = 210, f1 = 75, thumpK = 42, thumpG = 0.75f, noiseK = 58, cut0 = 8000, cut1 = 1100, mechT = 0.022f, mechF = 3600, tailLen = 0.45f, tailG = 0.22f, gain = 0.9f, ring = 0.08f, ringF = 2700, casing = 0.03f };
                case G.Shotgun: return new Gun { dur = 1.5f, f0 = 130, f1 = 42, thumpK = 13, thumpG = 1.2f, noiseK = 19, cut0 = 7000, cut1 = 500, tailLen = 1.3f, tailG = 0.48f, gain = 1.15f, ring = 0.06f, ringF = 1500, pumpT = 0.42f };
                case G.Rifle: return new Gun { dur = 1.6f, f0 = 160, f1 = 46, thumpK = 17, thumpG = 1.05f, noiseK = 26, cut0 = 11000, cut1 = 750, crack = 0.9f, mechT = 0.06f, mechF = 2400, tailLen = 1.5f, tailG = 0.5f, gain = 1.1f, ring = 0.1f, ringF = 1900, casing = 0.05f };
                case G.Handgun: return new Gun { dur = 0.8f, f0 = 200, f1 = 70, thumpK = 34, thumpG = 0.75f, noiseK = 46, cut0 = 7500, cut1 = 900, mechT = 0.03f, mechF = 2900, tailLen = 0.7f, tailG = 0.28f, gain = 0.95f, ring = 0.1f, ringF = 2500 };
                case G.Carbine: return new Gun { dur = 0.9f, f0 = 175, f1 = 55, thumpK = 26, thumpG = 0.9f, noiseK = 34, cut0 = 10000, cut1 = 850, crack = 0.6f, mechT = 0.035f, mechF = 2800, tailLen = 0.85f, tailG = 0.36f, gain = 1.0f, ring = 0.08f, ringF = 2100 };
                case G.Drone: return new Gun { dur = 0.5f, f0 = 260, f1 = 110, thumpK = 50, thumpG = 0.45f, noiseK = 70, cut0 = 9000, cut1 = 1600, mechT = 0.012f, mechF = 4200, tailLen = 0.4f, tailG = 0.18f, gain = 0.85f, ring = 0.15f, ringF = 3300, zip = 0.12f };
                case G.Hmg: return new Gun { dur = 1.2f, f0 = 140, f1 = 44, thumpK = 20, thumpG = 1.15f, noiseK = 28, cut0 = 9500, cut1 = 650, crack = 1.0f, mechT = 0.04f, mechF = 1900, tailLen = 1.1f, tailG = 0.44f, gain = 1.15f, ring = 0.12f, ringF = 1400 };
                case G.Cannon: return new Gun { dur = 1.8f, f0 = 105, f1 = 32, thumpK = 11, thumpG = 1.5f, noiseK = 16, cut0 = 7000, cut1 = 420, crack = 1.0f, mechT = 0.07f, mechF = 1300, tailLen = 1.7f, tailG = 0.58f, gain = 1.25f, ring = 0.14f, ringF = 900 };
                default: // глушитель: газы гасятся, слышны хлопок, затвор и гильза
                    return new Gun { dur = 0.6f, f0 = 150, f1 = 70, thumpK = 45, thumpG = 0.5f, noiseK = 75, cut0 = 2600, cut1 = 600, mechT = 0.018f, mechF = 3000, tailLen = 0.25f, tailG = 0.08f, gain = 0.85f, ring = 0.2f, ringF = 2600, casing = 0.05f };
            }
        }
        void BuildGuns()
        {
            int nk = Enum.GetValues(typeof(G)).Length;
            gunNear = new AudioClip[nk][]; gunFar = new AudioClip[nk];
            for (int k = 0; k < nk; k++)
            {
                var d = GunDef((G)k);
                gunNear[k] = new AudioClip[3];
                for (int v = 0; v < 3; v++)
                {
                    var g = d; float j = 1 + (v - 1) * 0.04f; // варианты: чуть другой тон, хлёсткость и момент затвора
                    g.f0 *= j; g.f1 *= j; g.noiseK *= 2 - j; g.mechT *= 1 + (v - 1) * 0.08f;
                    gunNear[k][v] = MakeGun(((G)k) + "_" + v, g, 31 + k * 7 + v);
                }
                var f = d; f.far = true; f.casing = 0; f.pumpT = 0; f.dur = Mathf.Max(1.2f, d.dur * 1.4f); f.tailLen *= 1.6f; f.thumpG *= 0.5f;
                gunFar[k] = MakeGun(((G)k) + "_far", f, 97 + k);
            }
        }
        public float GunBuildMs;
        // Для теста: каждый выстрел в WAV и сводка в лог — длина, пик, громкость, «яркость» (доля переходов через ноль).
        public void DumpGuns(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            var all = new List<AudioClip>(); foreach (var a in gunNear) all.AddRange(a); all.AddRange(gunFar); all.Add(shot[5]);
            foreach (var c in all)
            {
                var d = new float[c.samples]; c.GetData(d, 0);
                float pk = 0, s2 = 0; int zc = 0, n50 = Mathf.Min(d.Length, c.frequency / 20);
                for (int i = 0; i < d.Length; i++) { pk = Mathf.Max(pk, Mathf.Abs(d[i])); s2 += d[i] * d[i]; }
                for (int i = 1; i < n50; i++) if ((d[i] >= 0) != (d[i - 1] >= 0)) zc++;
                Debug.Log("SIGNAL GUN " + c.name + " len=" + c.length.ToString("0.00") + " peak=" + pk.ToString("0.00") + " rms=" + Mathf.Sqrt(s2 / d.Length).ToString("0.000") + " zc50ms=" + zc);
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, c.name + ".wav"))))
                {
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(c.frequency); w.Write(c.frequency * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2);
                    foreach (var v in d) w.Write((short)(Mathf.Clamp(v, -1, 1) * 32767));
                }
            }
            Debug.Log("SIGNAL GUN build ms=" + GunBuildMs.ToString("0"));
        }
        AudioClip NextGun(G k) { int i = (int)k; gunRR[i] = (gunRR[i] + 1) % 3; return gunNear[i][gunRR[i]]; }
        // Выстрел у камеры (оружие игрока).
        public void Gun2D(G k, float vol, float pitch) => Play(NextGun(k), vol, pitch);
        // Выстрел в мире: вблизи — полный звук, после ~25 м к нему подмешивается, а дальше 60 м остаётся глухой дальний вариант.
        public void GunAt(G k, Vector3 p, float vol, float pitch, float minDist = 6)
        {
            float far = Mathf.SmoothStep(0, 1, (Vector3.Distance(p, Atmos.View) - 25) / 35f);
            if (far < 0.95f) At(NextGun(k), p, vol * (1 - far), pitch, minDist);
            if (far > 0.05f) At(gunFar[(int)k], p, vol * far * 1.3f, pitch, minDist * 1.5f);
        }
        readonly List<AudioSource> p2 = new List<AudioSource>(), p3 = new List<AudioSource>();
        int i2, i3;
        public AudioSource rainSrc, humSrc, musicSrc;
        public float Volume = 1;

        static readonly System.Random R = new System.Random(2077);
        static float N() => (float)R.NextDouble() * 2 - 1;
        static float Saw(float ph) => 2 * (ph - Mathf.Floor(ph)) - 1;
        static float Sq(float ph) => ph - Mathf.Floor(ph) < 0.5f ? 1 : -1;
        const float PI = Mathf.PI;

        // Короткий звук: мягкий фильтр (lpHz > 0 срезает резкие верха), плавное начало 3 мс и затухание до 20 мс —
        // без щелчков на краях клипа.
        static AudioClip Make(string name, float dur, Func<float, float, float> f, int sr = 44100, float lpHz = 0)
        {
            int n = (int)(dur * sr);
            var d = new float[n];
            float a = lpHz > 0 ? 1 - Mathf.Exp(-2 * PI * lpHz / sr) : 1, lp = 0;
            int fi = Mathf.Max(1, (int)(0.003f * sr)), fo = Mathf.Max(1, Mathf.Min(n / 5, (int)(0.02f * sr)));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                lp += (f(t, t / dur) - lp) * a;
                float e = Mathf.Min(1, Mathf.Min((i + 1) / (float)fi, (n - i) / (float)fo));
                d[i] = Mathf.Clamp(lp * e, -1, 1) * 0.92f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
        // Петля без шва: считаем на xf секунд дольше и вливаем хвост в начало (равномощный кроссфейд),
        // поэтому на стыке нет ни щелчка, ни провала громкости.
        static AudioClip MakeLoop(string name, float dur, Func<float, float> f, int sr = 22050, float lpHz = 0, float xf = 0.6f, bool tonal = false)
        {
            int n = (int)(dur * sr), x = (int)(xf * sr);
            var b = new float[n + x];
            float a = lpHz > 0 ? 1 - Mathf.Exp(-2 * PI * lpHz / sr) : 1, lp = 0;
            for (int i = 0; i < b.Length; i++) { lp += (f(i / (float)sr) - lp) * a; b[i] = lp; }
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = b[i];
                if (i < x) { float w = i / (float)x; v = tonal ? b[i] * w + b[n + i] * (1 - w) : b[i] * Mathf.Sin(w * PI / 2) + b[n + i] * Mathf.Cos(w * PI / 2); } // тон — линейно, шум — равномощно
                d[i] = Mathf.Clamp(v, -1, 1) * 0.92f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        // Выстрел по физике: дульная волна (резкий фронт, шум с быстро закрывающимся фильтром),
        // низкий «удар» давления с падающим тоном, сверхзвуковой щелчок пули, механика затвора,
        // ранние отражения от стен улицы и длинное приглушённое эхо города; мягкое ограничение.
        // ring — звон ствольной коробки; casing — гильза звякает об асфальт; pumpT — передёргивание цевья;
        // zip — электропривод (дроны, турели); far — выстрел издалека: воздух съедает верха и удар, остаются щелчок пули и эхо.
        struct Gun { public float dur, f0, f1, thumpK, thumpG, noiseK, cut0, cut1, crack, mechT, mechF, tailLen, tailG, gain, ring, ringF, casing, pumpT, zip; public bool far; }
        static AudioClip MakeGun(string name, Gun g, int seed)
        {
            const int sr = 44100;
            var rnd = new System.Random(seed);
            Func<float> n = () => (float)rnd.NextDouble() * 2 - 1;
            int len = (int)(g.dur * sr);
            var dry = new float[len];
            float lp = 0, lp2 = 0, ph = 0, hp = 0, fl = 0, fl2 = 0, seedOff = (float)rnd.NextDouble() * 0.12f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // дульная волна: шум через фильтр, частота среза быстро падает
                float fc = g.cut1 + (g.cut0 - g.cut1) * Mathf.Exp(-t * 60);
                float a = 1 - Mathf.Exp(-2 * PI * fc / sr);
                lp += (n() - lp) * a; lp2 += (lp - lp2) * a;
                float blast = lp2 * Mathf.Exp(-t * g.noiseK) * 2.2f;
                // первая миллисекунда — почти чистый импульс
                float attack = t < 0.0012f ? n() * (1 - t / 0.0012f) * 1.3f : 0;
                // удар давления: синус с падающим тоном
                float f = g.f1 + (g.f0 - g.f1) * Mathf.Exp(-t * 35);
                ph += f / sr;
                float thump = Mathf.Sin(2 * PI * ph) * Mathf.Exp(-t * g.thumpK) * g.thumpG * Mathf.Min(1, t / 0.0008f);
                // сверхзвуковая пуля: N-волна в самом начале
                float crack = g.crack > 0 && t < 0.0016f ? (t < 0.0008f ? 1 : -1) * g.crack : 0;
                // затвор/слайд: короткий металлический звон
                float mech = 0;
                if (g.mechT > 0 && t > g.mechT && t < g.mechT + 0.03f) { float m = t - g.mechT; mech = (Mathf.Sin(2 * PI * g.mechF * m) * 0.6f + n() * 0.4f) * Mathf.Exp(-m * 160) * 0.35f; }
                // звон металла: два затухающих тона корпуса оружия
                float ring = g.ring > 0 ? (Mathf.Sin(2 * PI * g.ringF * t) + 0.6f * Mathf.Sin(2 * PI * g.ringF * 2.37f * t)) * Mathf.Exp(-t * 55) * g.ring * Mathf.Min(1, t / 0.002f) : 0;
                // гильза: два-три отскока высокого звона через 0,3–0,6 с
                float cas = 0;
                if (g.casing > 0) for (int b = 0; b < 3; b++) { float tb = 0.32f + b * (0.09f - b * 0.02f) + seedOff, m = t - tb; if (m > 0 && m < 0.08f) cas += (Mathf.Sin(2 * PI * (5200 + b * 700) * m) + 0.5f * Mathf.Sin(2 * PI * 7900 * m)) * Mathf.Exp(-m * 70) * g.casing * (1 - b * 0.3f); }
                // цевьё дробовика: «щёлк-щёлк» назад и вперёд
                float pump = 0;
                if (g.pumpT > 0) for (int b = 0; b < 2; b++) { float m = t - g.pumpT - b * 0.16f; if (m > 0 && m < 0.05f) pump += (n() * 0.7f + Mathf.Sin(2 * PI * (1700 - b * 400) * m) * 0.5f) * Mathf.Exp(-m * 120) * 0.45f; }
                // привод: короткий нисходящий свист мотора подачи
                float zip = g.zip > 0 && t < 0.03f ? Mathf.Sin(2 * PI * (3200 * t - 40000 * t * t)) * (1 - t / 0.03f) * g.zip : 0;
                float x = blast + attack + thump + crack + mech + ring + zip;
                if (g.far)
                {
                    // издалека: сначала щелчок пули, затем глухой хлопок — высокие частоты гаснут в воздухе
                    fl += (x - fl) * 0.11f; fl2 += (fl - fl2) * 0.11f;
                    x = fl2 * 1.6f + crack * 0.5f;
                }
                x += cas + pump;
                hp += (x - hp) * 0.004f; // убрать постоянную составляющую
                dry[i] = x - hp;
            }
            var o = new float[len];
            // ранние отражения: стены домов в 4–20 м, каждое глуше предыдущего
            float[] dl = { 0.019f, 0.031f, 0.047f, 0.071f, 0.096f, 0.138f }, dg = { 0.42f, 0.33f, 0.26f, 0.2f, 0.15f, 0.1f };
            if (g.far) { dl = new[] { 0.06f, 0.11f, 0.19f, 0.27f, 0.38f, 0.52f }; dg = new[] { 0.6f, 0.5f, 0.42f, 0.33f, 0.25f, 0.18f }; } // эхо от далёких фасадов
            for (int i = 0; i < len; i++) o[i] = dry[i];
            for (int k = 0; k < dl.Length; k++)
            {
                int d = (int)(dl[k] * sr); float rl = 0, c = 0.35f - k * 0.04f;
                for (int i = d; i < len; i++) { rl += (dry[i - d] - rl) * c; o[i] += rl * dg[k]; }
            }
            // хвост: диффузное эхо улицы — шум, окрашенный огибающей, с затуханием и медленными всплесками
            float tl = 0, tl2 = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                if (t < 0.03f) continue;
                tl += (n() - tl) * 0.06f; tl2 += (tl - tl2) * 0.06f;
                float env = Mathf.Exp(-(t - 0.03f) * 4.2f / g.tailLen) * Mathf.Min(1, (t - 0.03f) / 0.04f);
                float flutter = 0.75f + 0.25f * Mathf.Sin(t * 23 + Mathf.Sin(t * 7) * 3);
                o[i] += tl2 * env * flutter * g.tailG * (g.far ? 5 : 3);
            }
            // мягкое ограничение и плавный конец
            var outD = new float[len];
            float k0 = (float)Math.Tanh(1.6);
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                outD[i] = (float)Math.Tanh(o[i] * g.gain * 1.6f) / k0 * 0.92f * (u > 0.9f ? (1 - u) / 0.1f : 1);
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(outD, 0);
            return clip;
        }

        // Щипковая струна (Карплус — Стронг): шумовой импульс в линии задержки, усреднение — затухание.
        static void Pluck(float[] buf, int sr, float t0, float f, float vol, float decay, System.Random rnd)
        {
            int n = Mathf.Max(2, (int)(sr / f)), start = (int)(t0 * sr);
            var line = new float[n];
            for (int i = 0; i < n; i++) line[i] = (float)rnd.NextDouble() * 2 - 1;
            int len = Mathf.Min(buf.Length - start, (int)(sr * 2.5f));
            for (int i = 0, k = 0; i < len; i++, k = (k + 1) % n)
            {
                float v = line[k];
                line[k] = (v + line[(k + 1) % n]) * 0.5f * decay;
                buf[start + i] += v * vol;
            }
        }
        static AudioClip FromBuf(string name, float[] b, int sr)
        {
            float mx = 0.001f; foreach (var v in b) mx = Mathf.Max(mx, Mathf.Abs(v));
            for (int i = 0; i < b.Length; i++) b[i] = b[i] / mx * 0.8f;
            var c = AudioClip.Create(name, b.Length, 1, sr, false); c.SetData(b, 0); return c;
        }
        public AudioClip busker, jukebox, roofRain;
        AudioLowPassFilter rainLp, humLp; AudioSource roofSrc;
        // В машине и под крышей улица звучит глухо; в машине по крыше барабанят капли.
        public void Muffle(float cutoff, float roof)
        {
            if (rainLp == null) return;
            float dt = Rt.Dt;
            rainLp.cutoffFrequency = Mathf.Lerp(rainLp.cutoffFrequency, cutoff, dt * 4); humLp.cutoffFrequency = rainLp.cutoffFrequency;
            roofSrc.volume = Mathf.MoveTowards(roofSrc.volume, 0.55f * roof * Volume, dt);
            if (roofSrc.volume > 0.001f && !roofSrc.isPlaying) roofSrc.Play(); else if (roofSrc.volume <= 0.001f && roofSrc.isPlaying) roofSrc.Stop();
        }
        static AudioClip MakeRoof()
        {
            const int sr = 22050; var b = new float[sr * 3]; var rnd = new System.Random(3);
            for (int k = 0; k < 900; k++)
            {
                int s = rnd.Next(b.Length - 400); float a = 0.3f + (float)rnd.NextDouble() * 0.7f, f = 900 + (float)rnd.NextDouble() * 1800;
                for (int i = 0; i < 400; i++) { float t = i / (float)sr; b[s + i] += Mathf.Sin(2 * PI * f * t) * Mathf.Exp(-t * 180) * a; }
            }
            float lp = 0; for (int i = 0; i < b.Length; i++) { lp += (((float)rnd.NextDouble() * 2 - 1) - lp) * 0.08f; b[i] += lp * 0.4f; }
            return FromBuf("roof", b, sr);
        }
        // «Голос» персонажей: слоги из гласных с формантами и короткого согласного шума — бормотание с интонацией.
        public readonly AudioClip[] syllable = new AudioClip[10];
        static AudioClip MakeSyllable(int k)
        {
            const int sr = 22050; float dur = 0.16f; int n = (int)(dur * sr);
            var rnd = new System.Random(100 + k);
            float[][] V = { new[] { 800f, 1200f }, new[] { 500f, 1800f }, new[] { 320f, 2300f }, new[] { 520f, 900f }, new[] { 340f, 820f } }; // а э и о у
            var v = V[k % 5];
            float f0 = 125 * (1 + 0.08f * ((k * 7) % 5 - 2) / 2f), cons = k < 5 ? 0.025f : 0.012f;
            var b = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr, u = t / dur;
                float f = f0 * (1 + 0.06f * Mathf.Sin(u * 3.1f)); // интонация
                float s = 0;
                for (int h = 1; h < 40; h++)
                {
                    float hf = h * f; if (hf > 4000) break;
                    float a = Mathf.Exp(-Mathf.Pow((hf - v[0]) / 110f, 2)) + 0.55f * Mathf.Exp(-Mathf.Pow((hf - v[1]) / 180f, 2)) + 0.04f / h;
                    s += Mathf.Sin(2 * PI * hf * t) * a;
                }
                float env = Mathf.Clamp01((t - cons) / 0.02f) * Mathf.Clamp01((dur - t) / 0.05f);
                lp += ((float)rnd.NextDouble() * 2 - 1 - lp) * 0.5f;
                float noise = t < cons ? lp * (1 - t / cons) * 0.6f : 0; // согласный в начале слога
                b[i] = s * env * 0.25f + noise;
            }
            return FromBuf("syl" + k, b, sr);
        }
        // Высота голоса по имени: у каждого свой тембр; машины (АРХИВ, МАЯК, ДЕКА) — низко и ровно.
        public static float VoicePitch(string who)
        {
            if (string.IsNullOrEmpty(who) || who == who.ToUpperInvariant()) return 0.62f;
            int h = 0; foreach (char c in who) h = h * 31 + c;
            float p = 0.82f + (Mathf.Abs(h) % 40) / 100f;
            string[] fem = { "Марта", "Шёпот", "Вега", "Доктор Вейс" };
            foreach (var f in fem) if (who.StartsWith(f)) p += 0.38f;
            return p;
        }
        public void Speak(string who) { Play(syllable[UnityEngine.Random.Range(0, syllable.Length)], 0.32f, VoicePitch(who) * UnityEngine.Random.Range(0.94f, 1.06f)); }
        // Уличный гитарист: перебор по четырём аккордам, 9,6 с по кругу.
        static AudioClip MakeBusker()
        {
            const int sr = 22050; var b = new float[(int)(9.6f * sr)]; var rnd = new System.Random(5);
            float[][] ch = { new[] { 110f, 164.8f, 220f, 261.6f }, new[] { 98f, 146.8f, 196f, 246.9f }, new[] { 87.3f, 130.8f, 174.6f, 220f }, new[] { 82.4f, 123.5f, 164.8f, 207.7f } };
            int[] pat = { 0, 2, 1, 3, 2, 1, 3, 2 };
            for (int bar = 0; bar < 4; bar++)
                for (int s = 0; s < 8; s++)
                {
                    float t = bar * 2.4f + s * 0.3f;
                    Pluck(b, sr, t, ch[bar][pat[s]] * (s == 0 ? 1 : 2), s == 0 ? 0.9f : 0.5f, 0.997f, rnd);
                }
            return FromBuf("busker", b, sr);
        }
        // Музыкальный автомат в баре: басовая линия на струне, мягкие аккорды, хай-хэт.
        static AudioClip MakeJukebox()
        {
            const int sr = 22050; float dur = 9.6f; var b = new float[(int)(dur * sr)]; var rnd = new System.Random(9);
            float[] bass = { 55, 55, 65.4f, 49, 43.65f, 43.65f, 49, 55 };
            for (int i = 0; i < 16; i++) Pluck(b, sr, i * 0.6f, bass[i % 8], 1.0f, 0.993f, rnd);
            float[][] ch = { new[] { 220f, 261.6f, 329.6f }, new[] { 174.6f, 220f, 261.6f }, new[] { 196f, 246.9f, 293.7f }, new[] { 164.8f, 207.7f, 246.9f } };
            for (int i = 0; i < 8; i++) foreach (var f in ch[(i / 2) % 4]) Pluck(b, sr, i * 1.2f + 0.3f, f, 0.25f, 0.9985f, rnd);
            for (int i = 0; i < b.Length; i++) { float t = i / (float)sr, lt = t % 0.3f; b[i] += ((float)rnd.NextDouble() * 2 - 1) * Mathf.Exp(-lt * 70) * 0.18f; }
            return FromBuf("jukebox", b, sr);
        }

        public void Setup()
        {
            I = this;
            busker = MakeBusker(); jukebox = MakeJukebox(); roofRain = MakeRoof();
            for (int k = 0; k < syllable.Length; k++) syllable[k] = MakeSyllable(k);
            var sw = System.Diagnostics.Stopwatch.StartNew(); BuildGuns(); GunBuildMs = (float)sw.Elapsed.TotalMilliseconds;
            shot[0] = gunNear[(int)G.Pistol][0]; shot[1] = gunNear[(int)G.Smg][0]; shot[2] = gunNear[(int)G.Shotgun][0]; shot[3] = gunNear[(int)G.Rifle][0]; shot[4] = gunNear[(int)G.Carbine][0];
            float lp = 0;
            Func<float, float> tail = t => { lp += (N() - lp) * 0.08f; return lp * Mathf.Exp(-t * 5) * 0.6f; };
            // ракета: хлопок вышибного заряда, затем рёв двигателя — шум с рокотом, уходящий вдаль (верха гаснут)
            float rl = 0, rl2 = 0;
            shot[5] = Make("rocket", 1.4f, (t, u) =>
            {
                float pop = N() * Mathf.Exp(-t * 60) * 0.9f + Mathf.Sin(2 * PI * 70 * t) * Mathf.Exp(-t * 30) * 0.7f;
                float a = 0.05f + 0.4f * Mathf.Exp(-t * 2.5f); rl += (N() - rl) * a; rl2 += (rl - rl2) * 0.3f;
                float roar = (rl * 0.6f + rl2) * Mathf.Clamp01((t - 0.03f) / 0.05f) * Mathf.Exp(-t * 1.6f) * (0.8f + 0.2f * Mathf.Sin(t * 180 + Mathf.Sin(t * 37) * 2)) * 0.9f;
                return pop + roar;
            }, 44100, 7000);
            // Сигналы интерфейса и попаданий — синусы с плавной огибающей и скольжением тона вместо меандра:
            // слышны так же чётко, но не режут ухо.
            float ph = 0;
            hit = Make("hit", 0.09f, (t, u) => { ph += 1500 * (1 - 0.25f * u) / 44100f; return (Mathf.Sin(2 * PI * ph) + 0.25f * Mathf.Sin(4 * PI * ph)) * Mathf.Exp(-t * 55) * 0.42f; });
            float kph = 0;
            kill = Make("kill", 0.3f, (t, u) => { float f = Mathf.Lerp(880, 1320, Mathf.SmoothStep(0, 1, (t - 0.06f) / 0.05f)); kph += f / 44100f; return (Mathf.Sin(2 * PI * kph) + 0.2f * Mathf.Sin(6 * PI * kph)) * Mathf.Exp(-t * 9) * 0.34f; });
            float rlp = 0;
            // перезарядка: три мягких механических щелчка (выброс магазина, вставка, затвор) с затуханием, а не обрезанный шум
            reload = Make("reload", 0.5f, (t, u) =>
            {
                rlp += (N() - rlp) * 0.45f;
                float c = 0;
                foreach (var (t0, g, f) in new[] { (0.0f, 0.55f, 1900f), (0.28f, 0.7f, 2600f), (0.42f, 0.5f, 1500f) })
                    if (t >= t0) { float d = t - t0; c += (rlp * 0.8f + Mathf.Sin(2 * PI * f * d) * 0.35f) * Mathf.Exp(-d * 70) * g * Mathf.Min(1, d / 0.0015f); }
                return c;
            }, 44100, 7000);
            float hph = 0;
            hack = Make("hack", 0.45f, (t, u) => { int k = (int)(t * 16); float lt = t * 16 - k; hph += (520 + 240 * (k % 4)) / 44100f; return Mathf.Sin(2 * PI * hph) * 0.26f * Mathf.Sin(Mathf.Min(1, lt * 1.2f) * PI) * (1 - u * 0.6f); });
            float slp = 0;
            step = Make("step", 0.12f, (t, u) => { slp += (N() - slp) * 0.3f; return slp * Mathf.Exp(-t * 40) * 0.6f + Mathf.Sin(t * 2 * PI * 90) * Mathf.Exp(-t * 50) * 0.3f; });
            stepHeavy = Make("stepHeavy", 0.6f, (t, u) => { slp += (N() - slp) * 0.05f; return slp * Mathf.Exp(-t * 9) * 1.4f + Mathf.Sin(t * 2 * PI * 42) * Mathf.Exp(-t * 7) * 0.9f + Sq(t * 1900) * Mathf.Exp(-t * 80) * 0.1f; });
            float pph = 0;
            pickup = Make("pickup", 0.26f, (t, u) => { float f = Mathf.Lerp(880, 1320, Mathf.SmoothStep(0, 1, (t - 0.07f) / 0.06f)); pph += f / 44100f; return (Mathf.Sin(2 * PI * pph) + 0.15f * Mathf.Sin(4 * PI * pph)) * 0.3f * Mathf.Exp(-t * 7); });
            hurt = Make("hurt", 0.25f, (t, u) => Mathf.Sin(t * 2 * PI * 80) * Mathf.Exp(-t * 14) * 0.9f + N() * Mathf.Exp(-t * 40) * 0.3f);
            ui = Make("ui", 0.07f, (t, u) => (Mathf.Sin(2 * PI * 1150 * t) + 0.2f * Mathf.Sin(2 * PI * 2300 * t)) * 0.24f * Mathf.Exp(-t * 45));
            deny = Make("deny", 0.24f, (t, u) => (Mathf.Sin(2 * PI * 170 * t) + 0.35f * Mathf.Sin(2 * PI * 340 * t) + 0.12f * Mathf.Sin(2 * PI * 510 * t)) * 0.32f * Mathf.Sin(Mathf.Min(1, (t % 0.12f) / 0.1f) * PI), 44100, 2500);
            float blp = 0, blp2 = 0;
            boom = Make("boom", 2.2f, (t, u) => { blp += (N() - blp) * 0.12f; blp2 += (N() - blp2) * 0.015f; return N() * Mathf.Exp(-t * 18) * 0.6f + blp * Mathf.Exp(-t * 3) * 0.9f + blp2 * Mathf.Exp(-t * 1.4f) * 2.2f + Mathf.Sin(t * 2 * PI * 42) * Mathf.Exp(-t * 3.5f) * 0.9f; });
            float aph = 0;
            // сирена: тон плавно ходит между 520 и 700 Гц, тембр — синус с парой гармоник
            alarm = Make("alarm", 0.8f, (t, u) => { float f = 610 + 90 * Mathf.Sin(2 * PI * t / 0.4f); aph += f / 44100f; return (Mathf.Sin(2 * PI * aph) + 0.3f * Mathf.Sin(4 * PI * aph) + 0.12f * Mathf.Sin(6 * PI * aph)) * 0.22f; }, 44100, 3000);
            dash = Make("dash", 0.3f, (t, u) => N() * Mathf.Sin(u * PI) * 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 300)), 44100, 4000);
            punch = Make("punch", 0.5f, (t, u) => { blp += (N() - blp) * 0.2f; return blp * Mathf.Exp(-t * 14) * 1.2f + Mathf.Sin(t * 2 * PI * 55) * Mathf.Exp(-t * 10) + Sq(t * 3100) * Mathf.Exp(-t * 90) * 0.2f; });
            whistle = Make("whistle", 1.2f, (t, u) => Mathf.Sin(2 * PI * (900 * t - 260 * t * t)) * 0.18f * Mathf.Sin(u * PI));
            // двигатели: машина на колёсах и антигравитационный гул (петли)
            // петли без шва (MakeLoop): двигатель — пила через фильтр, гул — без щелчка на стыке
            engine = MakeLoop("engine", 1.0f, t => Saw(t * 60) * 0.3f + Saw(t * 91) * 0.18f + Saw(t * 30) * 0.15f, 44100, 900, 0.25f, true);
            float hlp = 0;
            hover = MakeLoop("hover", 2.0f, t => { hlp += (N() - hlp) * 0.05f; return Mathf.Sin(2 * PI * 110 * t) * 0.18f + Mathf.Sin(2 * PI * 221 * t) * 0.08f + hlp * 0.5f; }, 22050, 0, 0.5f);
            // дождь: две полосы шума и редкие мягкие капли; громкость ровная, без «качания» на стыке петли
            float r1 = 0, r2 = 0, drop = 0, dropF = 0, dropT = 9;
            rain = MakeLoop("rain", 6.0f, t =>
            {
                r1 += (N() - r1) * 0.35f; r2 += (N() - r2) * 0.04f;
                if (R.NextDouble() < 0.0005) { dropT = 0; dropF = 1800 + (float)R.NextDouble() * 2200; drop = 0.08f + (float)R.NextDouble() * 0.1f; }
                dropT += 1 / 22050f;
                float d = dropT < 0.03f ? Mathf.Sin(2 * PI * dropF * dropT) * Mathf.Exp(-dropT * 160) * drop : 0;
                return r1 * 0.28f + r2 * 0.55f + d;
            }, 22050, 7000, 1.0f);
            float c1 = 0;
            // гул города: низкий шум, медленно «дышит» по кругу за длину петли (3 и 2 волны на 8 с — стык совпадает)
            cityHum = MakeLoop("city", 8.0f, t => { c1 += (N() - c1) * 0.01f; return c1 * 2.2f * (0.82f + 0.1f * Mathf.Sin(2 * PI * t * 3 / 8f) + 0.08f * Mathf.Sin(2 * PI * t * 2 / 8f)) + Mathf.Sin(2 * PI * 50 * t) * 0.015f; }, 22050, 0, 1.5f);
            float th = 0;
            thunder = Make("thunder", 4.5f, (t, u) => { th += (N() - th) * 0.02f; return th * 3.2f * Mathf.Exp(-t * 0.9f) * (0.6f + 0.4f * Mathf.Sin(t * 9 + Mathf.Sin(t * 3) * 4)) + (t < 0.15f ? N() * (0.15f - t) * 4 : 0); }, 22050);
            // музыкальная петля: тёмный синт, 32 восьмых по 0.3 с (как в C++)
            float[] bass = { 55, 55, 55, 65.4f, 55, 55, 49, 49, 43.65f, 43.65f, 43.65f, 55, 43.65f, 43.65f, 41.2f, 41.2f };
            float[] ar = { 2, 2.4f, 3, 4 };
            float hl = 0;
            music = MakeLoop("music", 9.6f, t =>
            {
                int st = (int)(t / 0.3f) % 32;
                float lt = t % 0.3f, fq = bass[(st / 2) % 16];
                float att = Mathf.Min(1, lt / 0.008f); // мягкая атака каждой ноты — без щелчка на смене шага
                float b = (Saw(t * fq) + Saw(t * fq * 1.007f)) * 0.22f * Mathf.Exp(-lt * 3.5f) * att;
                float kick = st % 4 == 0 ? Mathf.Sin(2 * PI * (50 * lt + 60 * (1 - Mathf.Exp(-lt * 30)) / 30)) * Mathf.Exp(-lt * 12) * 0.55f * Mathf.Min(1, lt / 0.002f) : 0;
                hl += (N() - hl) * 0.6f;
                float hat = st % 2 == 1 ? hl * Mathf.Exp(-lt * 60) * 0.1f * Mathf.Min(1, lt / 0.001f) : 0;
                float pf = st < 16 ? 220 : 174.6f;
                float pad = (Mathf.Sin(2 * PI * pf * t) + Mathf.Sin(2 * PI * pf * 1.5f * t) + Mathf.Sin(2 * PI * pf * 1.2f * t)) * 0.035f * (0.6f + 0.4f * Mathf.Sin(t * 0.65f));
                float af = t * pf * ar[st % 4];
                float arp = (Mathf.Sin(2 * PI * af) + 0.3f * Mathf.Sin(6 * PI * af)) * 0.04f * Mathf.Exp(-lt * 9) * att; // вместо меандра — мягкий тон
                return b + kick + hat + pad + arp;
            }, 22050);

            for (int i = 0; i < 10; i++) p2.Add(Src(false));
            for (int i = 0; i < 28; i++) p3.Add(Src(true));
            rainSrc = Src(false); rainSrc.clip = rain; rainSrc.loop = true; rainSrc.volume = 0.45f; rainSrc.Play();
            humSrc = Src(false); humSrc.clip = cityHum; humSrc.loop = true; humSrc.volume = 0.35f; humSrc.Play();
            rainLp = rainSrc.gameObject.AddComponent<AudioLowPassFilter>(); rainLp.cutoffFrequency = 22000;
            humLp = humSrc.gameObject.AddComponent<AudioLowPassFilter>(); humLp.cutoffFrequency = 22000;
            roofSrc = Src(false); roofSrc.clip = roofRain; roofSrc.loop = true; roofSrc.volume = 0;
            musicSrc = Src(false); musicSrc.clip = music; musicSrc.loop = true; musicSrc.volume = 0.16f; musicSrc.ignoreListenerPause = true; musicSrc.Play();
        }
        AudioSource Src(bool spatial)
        {
            var go = new GameObject(spatial ? "Snd3D" : "Snd2D");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial ? 1 : 0;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = 4; s.maxDistance = 160;
            s.dopplerLevel = 0;
            return s;
        }
        // Звук без положения (оружие игрока, интерфейс).
        public void Play(AudioClip c, float vol = 1, float pitch = 1)
        {
            if (c == null) return;
            var s = p2[i2]; i2 = (i2 + 1) % p2.Count;
            s.pitch = pitch * Time.timeScale.Remap(); s.PlayOneShot(c, vol * Volume);
        }
        // Звук в точке мира (выстрелы врагов, взрывы, шаги Молоха).
        public void At(AudioClip c, Vector3 p, float vol = 1, float pitch = 1, float minDist = 4)
        {
            if (c == null) return;
            var s = p3[i3]; i3 = (i3 + 1) % p3.Count;
            s.transform.position = p; s.minDistance = minDist;
            s.pitch = pitch * Time.timeScale.Remap(); s.PlayOneShot(c, vol * Volume);
        }
        // Постоянный источник на объекте (двигатель машины, транспорт).
        public AudioSource Loop(AudioClip c, Transform parent, float vol, float minDist = 5)
        {
            var go = new GameObject("Loop"); go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.volume = vol * Volume; s.spatialBlend = 1; s.minDistance = minDist; s.maxDistance = 200;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0.3f;
            s.time = UnityEngine.Random.Range(0, c.length * 0.9f);
            s.Play();
            return s;
        }
        public void SetMusic(float v) { if (musicSrc) musicSrc.volume = 0.16f * v; }
        void Update()
        {
            // «Хронос» — всё звучит ниже и глуше
            float k = Time.timeScale.Remap();
            // тон съезжает плавно за ~0,4 с, а не скачком
            float sp = Rt.Dt * 1.2f;
            rainSrc.pitch = Mathf.MoveTowards(rainSrc.pitch, k, sp); humSrc.pitch = Mathf.MoveTowards(humSrc.pitch, k, sp); musicSrc.pitch = Mathf.MoveTowards(musicSrc.pitch, 0.5f + 0.5f * k, sp);
        }
    }
    static class TimeExt { public static float Remap(this float ts) => ts < 0.99f ? 0.55f : 1f; }
}
