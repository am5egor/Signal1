using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Материалы HDRP создаются копированием шаблонов из Resources/Templates,
    // чтобы в сборку попали нужные варианты шейдеров.
    public static class Mats
    {
        static Material tLit, tMapped, tEmis, tUnlitT, tUnlitAdd;
        public static Material Asphalt, Sidewalk, Roof, Paint, DarkMetal, Metal, Rubber, LampHead, Rain, Splash, Tracer, Spark, Flash, Blood, BloodPool, Pickup, Smoke, Steam, FirePuff;
        public static Material[] Facade = new Material[6];
        static readonly Dictionary<int, Material> plain = new Dictionary<int, Material>(), neon = new Dictionary<int, Material>();
        public static readonly Dictionary<Material, Vector2> Tile = new Dictionary<Material, Vector2>();

        // Яркость свечения в нитах (кд/м²) — под фиксированную экспозицию в Atmos.
        public const float NeonNits = 9, LampNits = 40, WindowNits = 0.9f;

        public static void Init()
        {
            tLit = Resources.Load<Material>("Templates/Lit");
            tMapped = Resources.Load<Material>("Templates/LitMapped");
            tEmis = Resources.Load<Material>("Templates/Emissive");
            tUnlitT = Resources.Load<Material>("Templates/UnlitTransparent");
            tUnlitAdd = Resources.Load<Material>("Templates/UnlitAdditive");

            Tex.Asphalt(out var aa, out var am, out var an);
            Asphalt = Mapped(aa, am, an, null, Color.white, new Vector2(8, 8), 0);
            Tex.Sidewalk(out var sa, out var sm, out var sn);
            Sidewalk = Mapped(sa, sm, sn, null, Color.white, new Vector2(2, 2), 0);
            for (int i = 0; i < Facade.Length; i++)
            {
                Tex.Facade(i % 3, 100 + i * 17, out var fa, out var fm, out var fn, out var fe);
                Facade[i] = Mapped(fa, fm, fn, fe, Color.white, new Vector2(32, 28), WindowNits);
            }
            Roof = new Material(Plain(new Color32(30, 31, 36, 255), 0.55f, 0)); Tile[Roof] = new Vector2(4, 4); // своя копия: блеск крыши меняется с погодой
            Paint = Plain(new Color32(190, 188, 175, 255), 0.5f, 0);
            DarkMetal = Plain(new Color32(36, 38, 44, 255), 0.55f, 0.85f);
            Metal = Plain(new Color32(90, 92, 98, 255), 0.7f, 1f);
            Rubber = Plain(new Color32(20, 20, 22, 255), 0.3f, 0);
            LampHead = Neon(new Color32(255, 226, 180, 255), LampNits);
            Rain = Unlit(tUnlitT, new Color(0.75f, 0.8f, 0.9f, 0.18f), 0.6f);
            Splash = Unlit(tUnlitT, new Color(0.8f, 0.85f, 0.95f, 0.35f), 0.5f);
            Tracer = Unlit(tUnlitAdd, new Color(1f, 0.75f, 0.35f, 1), 5);
            Spark = Unlit(tUnlitAdd, new Color(1f, 0.7f, 0.3f, 1), 8);
            Flash = Unlit(tUnlitAdd, new Color(1f, 0.8f, 0.5f, 1), 12);
            Blood = Unlit(tUnlitT, new Color(0.25f, 0.01f, 0.01f, 0.9f), 0);
            // Дым и пар — полупрозрачные клубы-шарики (см. Puffs), а не квадраты.
            Smoke = Unlit(tUnlitT, new Color(0.18f, 0.17f, 0.18f, 0.3f), 0);
            Steam = Unlit(tUnlitT, new Color(0.6f, 0.62f, 0.66f, 0.13f), 0);
            FirePuff = Unlit(tUnlitAdd, new Color32(255, 140, 50, 255), 2.5f);
            BloodPool = Plain(new Color32(40, 3, 4, 255), 0.9f, 0);
            Pickup = Neon(new Color32(80, 255, 150, 255), 12);
        }

        static void Vec(Material m, string n, Color c) { m.SetVector(n, new Vector4(c.r, c.g, c.b, c.a)); }

        // Мокрая земля: в дождь асфальт и тротуар темнеют и блестят (отражают неон), в сухую погоду — матовые.
        static float wetNow = -1;
        public static void Wet(float w)
        {
            if (Mathf.Abs(w - wetNow) < 0.01f) return;
            wetNow = w;
            foreach (var m in new[] { Asphalt, Sidewalk })
            {
                m.SetFloat("_SmoothnessRemapMin", Mathf.Lerp(0, 0.25f, w));
                m.SetFloat("_SmoothnessRemapMax", Mathf.Lerp(0.6f, 1, w));
                float g = Mathf.Lerp(1, 0.72f, w);
                m.SetColor("_BaseColor", new Color(g, g, g, 1));
            }
            Roof.SetFloat("_Smoothness", Mathf.Lerp(0.4f, 0.75f, w));
        }

        static Material Mapped(Texture2D a, Texture2D mk, Texture2D nm, Texture2D em, Color tint, Vector2 tile, float emisNits)
        {
            var m = new Material(tMapped);
            m.SetTexture("_BaseColorMap", a);
            m.SetTexture("_MaskMap", mk);
            m.SetTexture("_NormalMap", nm);
            m.SetTexture("_EmissiveColorMap", em != null ? em : Texture2D.blackTexture);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_NormalScale", 1);
            m.SetFloat("_SmoothnessRemapMin", 0); m.SetFloat("_SmoothnessRemapMax", 1);
            m.SetFloat("_MetallicRemapMin", 0); m.SetFloat("_MetallicRemapMax", 1);
            m.SetFloat("_AORemapMin", 0); m.SetFloat("_AORemapMax", 1);
            Vec(m, "_EmissiveColor", Color.white * emisNits);
            Tile[m] = tile;
            return m;
        }
        // Тот же фасад, но с другим оттенком стен.
        public static Material FacadeTinted(int variant, Color32 c)
        {
            int key = (variant << 24) ^ (c.r / 8 << 16) ^ (c.g / 8 << 8) ^ (c.b / 8);
            if (plain.TryGetValue(~key, out var mm)) return mm;
            var m = new Material(Facade[variant]);
            Color t = c; // в C++ цвета домов тёмные — осветляем, текстура уже даёт тон
            m.SetColor("_BaseColor", new Color(Mathf.Clamp01(t.r * 3.2f), Mathf.Clamp01(t.g * 3.2f), Mathf.Clamp01(t.b * 3.2f), 1));
            Tile[m] = Tile[Facade[variant]];
            plain[~key] = m;
            return m;
        }
        public static Material Plain(Color32 c, float smooth = 0.4f, float metal = 0)
        {
            int key = (c.r << 16) ^ (c.g << 8) ^ c.b ^ ((int)(smooth * 20) << 25) ^ ((int)(metal * 4) << 30);
            if (plain.TryGetValue(key, out var mm)) return mm;
            var m = new Material(tLit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            Tile[m] = new Vector2(4, 4);
            plain[key] = m;
            return m;
        }
        // Материал человека: кожа, джинса, трикотаж, кожа куртки, синтетика, волосы. Узор общий, оттенок свой.
        static readonly Texture2D[,] humanTex = new Texture2D[6, 3];
        static readonly Dictionary<int, Material> human = new Dictionary<int, Material>();
        public const int SKIN = 0, DENIM = 1, KNIT = 2, LEATHER = 3, SYNTH = 4, HAIR = 5;
        public static Material Human(Color32 c, int kind)
        {
            int key = (c.r << 16) ^ (c.g << 8) ^ c.b ^ (kind << 25);
            if (human.TryGetValue(key, out var mm)) return mm;
            if (humanTex[kind, 0] == null) { Tex.Human(kind, out var a, out var mk, out var nm); humanTex[kind, 0] = a; humanTex[kind, 1] = mk; humanTex[kind, 2] = nm; }
            Color tint = c; tint = new Color(Mathf.Clamp01(tint.r * 1.18f), Mathf.Clamp01(tint.g * 1.18f), Mathf.Clamp01(tint.b * 1.18f), 1);
            var m = Mapped(humanTex[kind, 0], humanTex[kind, 1], humanTex[kind, 2], null, tint, Vector2.one, 0);
            float tile = kind == SKIN ? 2 : kind == HAIR ? 2 : kind == DENIM ? 3 : 4;
            m.SetTextureScale("_BaseColorMap", new Vector2(tile, tile));
            m.SetFloat("_NormalScale", kind == SKIN ? 0.6f : 1f);
            human[key] = m;
            return m;
        }
        public static Material Neon(Color32 c, float nits)
        {
            int key = (c.r << 16) ^ (c.g << 8) ^ c.b ^ ((int)nits << 24);
            if (neon.TryGetValue(key, out var mm)) return mm;
            var m = new Material(tEmis);
            Color col = c;
            m.SetColor("_BaseColor", col * 0.25f);
            m.SetFloat("_Smoothness", 0.8f);
            Vec(m, "_EmissiveColor", col.linear * nits);
            Tile[m] = new Vector2(4, 4);
            neon[key] = m;
            return m;
        }
        static readonly Dictionary<int, Material> add = new Dictionary<int, Material>();
        // Светящийся аддитивный материал заданного цвета (трассеры врагов, вспышки).
        public static Material UnlitAdd(Color32 c, float nits)
        {
            int key = (c.r << 16) ^ (c.g << 8) ^ c.b ^ ((int)nits << 24);
            if (!add.TryGetValue(key, out var m)) { m = Unlit(tUnlitAdd, (Color)c, nits); add[key] = m; }
            return m;
        }
        static Material Unlit(Material t, Color c, float nits)
        {
            var m = new Material(t);
            m.SetColor("_UnlitColor", c);
            Vec(m, "_EmissiveColor", new Color(c.r, c.g, c.b, 1).linear * nits);
            return m;
        }
        // Клубы дыма/пара/огня — низкополигональные шарики вместо квадратных частиц.
        // (Сгенерированная альфа-текстура в HDRP Unlit на частицах давала полную прозрачность.)
        // Плавного растворения через вершинный цвет HDRP Unlit не умеет, поэтому клуб растёт, а к концу жизни сжимается.
        static Mesh puffMesh;
        static Mesh PuffMesh()
        {
            if (puffMesh != null) return puffMesh;
            const int LAT = 6, LON = 10;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= LAT; i++)
                for (int j = 0; j <= LON; j++)
                {
                    float th = Mathf.PI * i / LAT, ph = Mathf.PI * 2 * j / LON;
                    float bump = 1 + 0.12f * Mathf.Sin(ph * 3 + i) * Mathf.Sin(th * 2); // неровный край клуба
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 0.5f * bump);
                }
            for (int i = 0; i < LAT; i++)
                for (int j = 0; j < LON; j++)
                {
                    int a = i * (LON + 1) + j, b = a + LON + 1;
                    tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1); tri.Add(b);
                }
            puffMesh = new Mesh { name = "Puff" }; puffMesh.SetVertices(v); puffMesh.SetTriangles(tri, 0); puffMesh.RecalculateNormals(); puffMesh.RecalculateBounds();
            return puffMesh;
        }
        public static void Puffs(ParticleSystem ps, float grow)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = PuffMesh(); r.alignment = ParticleSystemRenderSpace.World;
            var main = ps.main; main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0, 6.28f); main.startRotationY = new ParticleSystem.MinMaxCurve(0, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.6f, grow), new Keyframe(1, 0.05f)));
        }
        public static Vector2 TileOf(Material m) { return Tile.TryGetValue(m, out var t) ? t : new Vector2(4, 4); }
    }
}
