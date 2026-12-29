using UnityEngine;

namespace Signal
{
    // Процедурные PBR-текстуры: цвет, маска (R металл, G AO, B деталь, A гладкость), нормали, свечение.
    public static class Tex
    {
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
        // Периодический value-noise: бесшовно повторяется с периодом p клеток.
        public static float Noise(float x, float y, int p, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int ax = ((x0 % p) + p) % p, ay = ((y0 % p) + p) % p, bx = (ax + 1) % p, by = (ay + 1) % p;
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        // u, v в [0,1): фрактальный шум с базовым периодом p.
        public static float Fbm(float u, float v, int p, int oct, int seed)
        {
            float s = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < oct; i++)
            {
                s += Noise(u * p, v * p, p, seed + i * 31) * amp;
                norm += amp; amp *= 0.5f; p *= 2;
            }
            return s / norm;
        }

        static Texture2D Make(int n, bool linear)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, linear);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return t;
        }
        static Texture2D NormalFrom(float[] h, int n, float strength)
        {
            var t = Make(n, true);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float l = h[y * n + (x + n - 1) % n], r = h[y * n + (x + 1) % n];
                    float d = h[((y + n - 1) % n) * n + x], u = h[((y + 1) % n) * n + x];
                    Vector3 nn = new Vector3((l - r) * strength, (d - u) * strength, 1).normalized;
                    px[y * n + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1);
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }
        static Texture2D From(Color[] px, int n, bool linear)
        {
            var t = Make(n, linear);
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        // Материалы людей. Цвет — светлый узор (0.7–1), оттенок задаёт материал; маска с гладкостью; нормали — фактура.
        // kind: 0 кожа (поры, пятнистость, блеск по зонам), 1 джинса (диагональный рубчик), 2 трикотаж/хлопок (петли),
        // 3 кожа куртки (морщины и складки, блеск), 4 синтетика (рипстоп-клетка), 5 волосы (пряди).
        public static void Human(int kind, out Texture2D albedo, out Texture2D mask, out Texture2D normal)
        {
            const int n = 256;
            var a = new Color[n * n]; var m = new Color[n * n]; var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    float hgt = 0, col = 1, sm = 0.4f;
                    switch (kind)
                    {
                        case 0: // кожа
                            {
                                float mot = Fbm(u, v, 4, 4, 301), pore = Noise(u * 96, v * 96, 96, 303), fine = Fbm(u, v, 32, 2, 305);
                                hgt = -Mathf.Max(0, 0.35f - pore) * 2.2f + fine * 0.25f;
                                col = 0.86f + mot * 0.2f - Mathf.Max(0, 0.3f - pore) * 0.25f;
                                sm = 0.32f + mot * 0.16f - Mathf.Max(0, 0.35f - pore) * 0.3f;
                            }
                            break;
                        case 1: // джинса: саржа 2/1 по диагонали, неровная окраска нитей
                            {
                                float d = (u * 48 + v * 48) % 1f, th = Mathf.Sin(d * Mathf.PI * 2);
                                float slub = Noise(u * 6, v * 64, 64, 311);
                                hgt = th * 0.5f + slub * 0.2f;
                                col = 0.72f + th * 0.08f + slub * 0.2f + Fbm(u, v, 4, 3, 313) * 0.1f;
                                sm = 0.18f;
                            }
                            break;
                        case 2: // трикотаж: столбики петель
                            {
                                float cu = (u * 40) % 1f, cv = (v * 56 + (Mathf.Floor(u * 40) % 2) * 0.5f) % 1f;
                                float loop = Mathf.Sin(cu * Mathf.PI) * Mathf.Sin(cv * Mathf.PI);
                                hgt = loop; col = 0.78f + loop * 0.18f + Noise(u * 8, v * 8, 8, 321) * 0.06f; sm = 0.12f;
                            }
                            break;
                        case 3: // кожа куртки: крупные морщины, мелкое зерно
                            {
                                float wr = Mathf.Abs(Fbm(u, v, 6, 4, 331) - 0.5f), grain = Noise(u * 80, v * 80, 80, 333);
                                hgt = -Mathf.Max(0, 0.05f - wr) * 12 + grain * 0.3f;
                                col = 0.82f + grain * 0.08f + Fbm(u, v, 3, 3, 335) * 0.12f - Mathf.Max(0, 0.05f - wr) * 2;
                                sm = 0.58f + grain * 0.12f - Mathf.Max(0, 0.05f - wr) * 4;
                            }
                            break;
                        case 4: // синтетика: рипстоп-клетка и стёганые швы
                            {
                                float gx = (u * 24) % 1f, gy = (v * 24) % 1f;
                                bool rib = gx < 0.08f || gy < 0.08f;
                                float quilt = Mathf.Abs(((v * 6) % 1f) - 0.5f) * 2;
                                hgt = (rib ? 0.4f : 0) + quilt * 1.2f;
                                col = 0.8f + (rib ? 0.06f : 0) + quilt * 0.12f;
                                sm = 0.45f + quilt * 0.1f;
                            }
                            break;
                        default: // волосы: пряди вдоль V
                            {
                                float s1 = Noise(u * 64, v * 3, 64, 341), s2 = Noise(u * 160, v * 5, 160, 343);
                                hgt = s1 * 0.6f + s2 * 0.4f;
                                col = 0.6f + s1 * 0.3f + s2 * 0.25f;
                                sm = 0.35f + s2 * 0.3f;
                            }
                            break;
                    }
                    a[y * n + x] = new Color(col, col, col, 1);
                    m[y * n + x] = new Color(0, 0.85f + Mathf.Clamp01(hgt) * 0.15f, 0, Mathf.Clamp01(sm));
                    h[y * n + x] = hgt;
                }
            albedo = From(a, n, false); mask = From(m, n, true);
            normal = NormalFrom(h, n, kind == 0 ? 1.5f : kind == 3 ? 3f : 2.2f);
        }

        // Мокрый асфальт: зерно, трещины, лужи (лужи почти зеркальные и плоские). Плитка 8 м.
        public static void Asphalt(out Texture2D albedo, out Texture2D mask, out Texture2D normal)
        {
            const int n = 512;
            var a = new Color[n * n]; var m = new Color[n * n]; var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    float grain = Fbm(u, v, 64, 3, 11);
                    float big = Fbm(u, v, 4, 3, 5);
                    float crack = Mathf.Abs(Fbm(u, v, 8, 4, 77) - 0.5f);
                    bool isCrack = crack < 0.012f;
                    float puddle = Mathf.SmoothStep(0, 1, (big - 0.56f) / 0.06f);
                    float g = 0.075f + grain * 0.05f + (big - 0.5f) * 0.04f;
                    if (isCrack) g *= 0.45f;
                    g *= 1 - puddle * 0.35f;
                    a[y * n + x] = new Color(g, g, g * 1.04f, 1);
                    float sm = Mathf.Lerp(0.55f + grain * 0.15f, 0.97f, puddle);
                    if (isCrack) sm = 0.3f;
                    m[y * n + x] = new Color(0, isCrack ? 0.5f : 1, 0, sm);
                    h[y * n + x] = (grain * 0.6f + (isCrack ? -0.6f : 0)) * (1 - puddle);
                }
            albedo = From(a, n, false); mask = From(m, n, true); normal = NormalFrom(h, n, 3f);
        }

        // Тротуарная плитка 0.5 м со швами. Плитка текстуры 2 м.
        public static void Sidewalk(out Texture2D albedo, out Texture2D mask, out Texture2D normal)
        {
            const int n = 256;
            var a = new Color[n * n]; var m = new Color[n * n]; var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    int cx = x / 64, cy = y / 64;
                    bool seam = x % 64 < 2 || y % 64 < 2;
                    float tone = Hash(cx, cy, 3) * 0.05f;
                    float grain = Fbm(u, v, 32, 3, 9);
                    float wet = Fbm(u, v, 2, 2, 41);
                    float g = 0.2f + tone + grain * 0.06f;
                    if (seam) g = 0.08f;
                    a[y * n + x] = new Color(g, g * 0.98f, g * 0.96f, 1);
                    m[y * n + x] = new Color(0, seam ? 0.6f : 1, 0, seam ? 0.75f : 0.45f + wet * 0.35f);
                    h[y * n + x] = seam ? 0 : 0.8f + grain * 0.2f;
                }
            albedo = From(a, n, false); mask = From(m, n, true); normal = NormalFrom(h, n, 4f);
        }

        // Фасад: 8 колонок окон × 8 этажей (4 м × 3.5 м на окно, плитка 32 × 28 м).
        // style 0 — панельный дом, 1 — стеклянный офис, 2 — старый кирпичный.
        public static void Facade(int style, int seed, out Texture2D albedo, out Texture2D mask, out Texture2D normal, out Texture2D emissive)
        {
            const int n = 512, cw = 64, ch = 64;
            var a = new Color[n * n]; var m = new Color[n * n]; var e = new Color[n * n]; var h = new float[n * n];
            Color[] warm = { new Color(1f, 0.72f, 0.42f), new Color(1f, 0.8f, 0.55f), new Color(1f, 0.66f, 0.38f), new Color(1f, 0.85f, 0.62f),
                             new Color(0.75f, 0.85f, 1f), new Color(0.6f, 0.75f, 1f), new Color(1f, 0.5f, 0.8f), new Color(0.95f, 0.92f, 0.85f) };
            float litChance = style == 1 ? 0.32f : 0.24f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    int cx = x / cw, cy = y / ch, lx = x % cw, ly = y % ch;
                    // проём окна внутри ячейки
                    int wx0, wx1, wy0, wy1;
                    if (style == 0) { wx0 = 8; wx1 = 56; wy0 = 14; wy1 = 52; }
                    else if (style == 1) { wx0 = 2; wx1 = 62; wy0 = 4; wy1 = 60; }
                    else { wx0 = 16; wx1 = 48; wy0 = 12; wy1 = 50; }
                    bool win = lx >= wx0 && lx < wx1 && ly >= wy0 && ly < wy1;
                    bool frame = !win && lx >= wx0 - 2 && lx < wx1 + 2 && ly >= wy0 - 2 && ly < wy1 + 2;
                    bool mull = win && (style == 1 ? (lx == 32 || ly == 32) : lx == (wx0 + wx1) / 2);
                    float grain = Fbm(u, v, 32, 3, seed);
                    float streak = Fbm(u * 0.25f, v * 4f, 8, 2, seed + 5); // потёки от дождя
                    Color wall;
                    if (style == 2)
                    {
                        bool mortar = (y % 8 == 0) || ((x + ((y / 8) % 2) * 8) % 16 == 0);
                        float br = 0.32f + Hash(x / 16, y / 8, seed) * 0.08f;
                        wall = mortar ? new Color(0.28f, 0.27f, 0.26f) : new Color(br * 1.15f, br * 0.72f, br * 0.6f);
                    }
                    else
                    {
                        float g = 0.42f + grain * 0.12f - streak * 0.1f;
                        bool panel = style == 0 && (ly == 0 || lx == 0);
                        wall = panel ? new Color(0.2f, 0.2f, 0.21f) : new Color(g, g, g * 1.02f);
                    }
                    int idx = y * n + x;
                    float hh = Hash(cx, cy, seed + 101);
                    bool lit = hh < litChance;
                    if (win)
                    {
                        // стекло: тёмное, гладкое; за освещёнными окнами — цвет комнаты и жалюзи
                        a[idx] = new Color(0.03f, 0.035f, 0.045f);
                        m[idx] = new Color(style == 1 ? 0.6f : 0.2f, 1, 0, 0.96f);
                        h[idx] = 0.2f;
                        if (lit && !mull)
                        {
                            Color c = warm[(int)(Hash(cx, cy, seed + 7) * warm.Length) % warm.Length];
                            float k = 0.45f + Hash(cx, cy, seed + 9) * 0.55f;
                            float blinds = Hash(cx, cy, seed + 13) < 0.4f && (ly % 4 < 1) ? 0.35f : 1f;
                            float fall = 1 - Mathf.Clamp01((ly - wy0) / (float)(wy1 - wy0)) * 0.35f; // свет из-под потолка
                            e[idx] = c * (k * blinds * fall);
                        }
                        else e[idx] = Color.black;
                        if (mull) { a[idx] = new Color(0.08f, 0.08f, 0.09f); m[idx] = new Color(0.8f, 1, 0, 0.6f); e[idx] = Color.black; h[idx] = 0.6f; }
                    }
                    else
                    {
                        a[idx] = frame ? new Color(0.1f, 0.1f, 0.11f) : wall;
                        m[idx] = frame ? new Color(0.85f, 1, 0, 0.65f) : new Color(0, 1, 0, 0.3f + streak * 0.35f);
                        e[idx] = Color.black;
                        h[idx] = frame ? 0.7f : 1f + grain * 0.15f;
                    }
                }
            albedo = From(a, n, false); mask = From(m, n, true); normal = NormalFrom(h, n, 6f); emissive = From(e, n, false);
        }
    }
}
