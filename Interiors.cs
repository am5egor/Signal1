using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Обстановка помещений: клиника Марты, бар «Последний такт», рынок. Мебель — детали, крупная — с коллайдерами.
    // Посетители бара сидят, бармен протирает стаканы, продавцы на рынке зазывают покупателей.
    public static class Interiors
    {
        static Transform root;
        static Transform Grp(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(root, false); t.position = p; return t; }
        static Transform B(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz, PrimitiveType pt = PrimitiveType.Cube)
            => Body.Part(p, m, new Vector3(x, y, z), new Vector3(sx, sy, sz), pt);
        static void Col(Transform p, float x, float y, float z, float sx, float sy, float sz)
        {
            var go = new GameObject("Col"); go.transform.SetParent(p, false); go.transform.localPosition = new Vector3(x, y, z);
            var c = go.AddComponent<BoxCollider>(); c.size = new Vector3(sx, sy, sz);
        }
        static Material P(byte r, byte g, byte b, float sm = 0.5f, float mt = 0) => Mats.Plain(new Color32(r, g, b, 255), sm, mt);
        static Material N(byte r, byte g, byte b, float nits) => Mats.Neon(new Color32(r, g, b, 255), nits);

        public static void Build(Transform parent)
        {
            root = new GameObject("Interiors").transform; root.SetParent(parent, false);
            Clinic(); Bar(); Market();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) if (r.bounds.size.magnitude < 0.3f) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var l in root.GetComponentsInChildren<Light>()) l.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>().volumetricDimmer = 0; // свет в помещениях не заливает туман
        }

        // ---------- Клиника Марты ----------
        static void Clinic()
        {
            var steel = P(170, 176, 184, 0.85f, 1); var white = P(220, 224, 226, 0.6f); var dk = Mats.DarkMetal; var grn = N(70, 255, 140, 10); var cyan = N(40, 230, 255, 8);
            // хирургическое кресло
            var ch = Grp("SurgeryChair", new Vector3(271.5f, 0, 266.5f));
            B(ch, dk, 0, 0.25f, 0, 0.5f, 0.5f, 0.5f, PrimitiveType.Cylinder);
            B(ch, white, 0, 0.62f, 0, 0.62f, 0.12f, 1.0f);
            B(ch, white, 0, 1.02f, -0.62f, 0.6f, 0.75f, 0.12f).localRotation = Quaternion.Euler(-22, 0, 0);
            B(ch, white, 0, 1.45f, -0.8f, 0.3f, 0.18f, 0.12f).localRotation = Quaternion.Euler(-22, 0, 0);
            B(ch, white, 0, 0.5f, 0.68f, 0.5f, 0.1f, 0.5f).localRotation = Quaternion.Euler(30, 0, 0);
            for (int s = -1; s <= 1; s += 2) { B(ch, steel, s * 0.38f, 0.78f, 0, 0.08f, 0.06f, 0.6f); B(ch, cyan, s * 0.31f, 0.68f, 0, 0.01f, 0.02f, 0.9f); }
            // манипулятор над креслом
            B(ch, steel, 0.9f, 1.6f, -0.3f, 0.1f, 3.2f, 0.1f);
            var arm = B(ch, steel, 0.5f, 2.6f, -0.1f, 0.9f, 0.08f, 0.08f); arm.localRotation = Quaternion.Euler(0, 0, -12);
            B(ch, dk, 0.05f, 2.45f, -0.1f, 0.12f, 0.25f, 0.12f); B(ch, N(255, 60, 60, 20), 0.05f, 2.32f, -0.1f, 0.03f, 0.03f, 0.03f, PrimitiveType.Sphere);
            Col(ch, 0, 0.6f, 0, 0.7f, 1.2f, 1.4f);
            // операционная лампа над кушеткой
            var lamp = Grp("SurgeryLamp", new Vector3(264, 4.0f, 263.5f));
            B(lamp, steel, 0, 0.25f, 0, 0.04f, 0.5f, 0.04f);
            B(lamp, white, 0, 0, 0, 0.9f, 0.08f, 0.9f, PrimitiveType.Cylinder);
            for (int k = 0; k < 5; k++) { float a = k * 72 * Mathf.Deg2Rad; B(lamp, N(255, 250, 235, 40), Mathf.Cos(a) * 0.25f, -0.05f, Mathf.Sin(a) * 0.25f, 0.16f, 0.02f, 0.16f, PrimitiveType.Cylinder); }
            var sl = Atmos.MakeLight(lamp, LightType.Spot, new Color(1f, 0.98f, 0.94f), 1800, 6); sl.spotAngle = 70; sl.transform.localRotation = Quaternion.Euler(90, 0, 0);
            // монитор с кардиограммой и капельница
            var mon = Grp("Monitor", new Vector3(266.6f, 0, 264.4f));
            B(mon, steel, 0, 0.7f, 0, 0.05f, 1.4f, 0.05f); B(mon, dk, 0, 1.55f, 0, 0.5f, 0.36f, 0.06f);
            B(mon, P(5, 12, 8, 0.9f), 0, 1.55f, -0.035f, 0.44f, 0.3f, 0.01f);
            for (int k = 0; k < 10; k++) { float y = k == 4 ? 0.1f : k == 5 ? -0.08f : 0; B(mon, grn, -0.18f + k * 0.04f, 1.55f + y * 0.5f, -0.042f, 0.035f, 0.006f + Mathf.Abs(y) * 0.4f, 0.004f); }
            var iv = Grp("IV", new Vector3(261.3f, 0, 264.8f));
            B(iv, steel, 0, 0.95f, 0, 0.03f, 1.9f, 0.03f); B(iv, steel, 0, 1.85f, 0, 0.4f, 0.02f, 0.02f);
            B(iv, P(180, 220, 200, 0.95f), 0.15f, 1.68f, 0, 0.12f, 0.22f, 0.05f); B(iv, P(150, 150, 160, 0.9f), 0.15f, 1.2f, 0.02f, 0.008f, 0.75f, 0.008f);
            // шкафы с ампулами вдоль западной стены
            var cab = Grp("Cabinets", new Vector3(258.6f, 0, 269.5f));
            for (int c = 0; c < 3; c++)
            {
                float z = -2.4f + c * 2.4f;
                B(cab, white, 0, 1.0f, z, 0.5f, 2.0f, 2.2f);
                B(cab, P(140, 180, 190, 0.95f, 0.2f), 0.26f, 1.2f, z, 0.01f, 1.5f, 2.0f);
                for (int sh = 0; sh < 3; sh++)
                    for (int v = 0; v < 8; v++)
                        B(cab, (v + sh + c) % 3 == 0 ? grn : (v % 2 == 0 ? cyan : N(255, 150, 60, 6)), 0.12f, 0.62f + sh * 0.48f, z - 0.85f + v * 0.24f, 0.05f, 0.14f, 0.05f, PrimitiveType.Cylinder);
            }
            Col(cab, 0, 1, 0, 0.5f, 2, 7);
            // столик с имплантами
            var tb = Grp("ImplantTable", new Vector3(277.5f, 0, 268.5f));
            B(tb, steel, 0, 0.88f, 0, 1.4f, 0.04f, 0.7f); for (int s = 0; s < 4; s++) B(tb, steel, (s % 2 == 0 ? -0.65f : 0.65f), 0.44f, (s < 2 ? -0.3f : 0.3f), 0.04f, 0.88f, 0.04f);
            for (int k = 0; k < 5; k++) { B(tb, dk, -0.5f + k * 0.25f, 0.93f, 0, 0.18f, 0.05f, 0.3f); B(tb, k % 2 == 0 ? cyan : N(255, 45, 150, 10), -0.5f + k * 0.25f, 0.965f, 0, 0.1f, 0.02f, 0.06f); }
            Col(tb, 0, 0.45f, 0, 1.4f, 0.9f, 0.7f);
        }

        // ---------- Бар «Последний такт» ----------
        static void Bar()
        {
            var wood = P(54, 36, 30, 0.55f); var dk = Mats.DarkMetal; var steel = Mats.Metal;
            var bar = Grp("Bar", Vector3.zero);
            // полки с бутылками за стойкой и подсветка
            for (int sh = 0; sh < 3; sh++)
            {
                float y = 1.4f + sh * 0.55f;
                B(bar, wood, 327, y, 258.45f, 14, 0.05f, 0.5f);
                B(bar, N(255, 45, 150, 12), 327, y - 0.04f, 258.68f, 14, 0.015f, 0.02f);
                for (int k = 0; k < 34; k++)
                {
                    var c = new Color32((byte)Random.Range(30, 200), (byte)Random.Range(60, 180), (byte)Random.Range(20, 120), 255);
                    float x = 320.4f + k * 0.4f + Random.Range(-0.08f, 0.08f), hgt = Random.Range(0.24f, 0.36f);
                    B(bar, Mats.Plain(c, 0.95f, 0.1f), x, y + 0.025f + hgt / 2, 258.45f, 0.08f, hgt / 2, 0.08f, PrimitiveType.Cylinder);
                    B(bar, Mats.Plain(c, 0.95f, 0.1f), x, y + 0.025f + hgt + 0.05f, 258.45f, 0.03f, 0.05f, 0.03f, PrimitiveType.Cylinder);
                }
            }
            B(bar, wood, 327, 1.12f, 262.1f, 14.2f, 0.06f, 1.4f); // столешница
            B(bar, steel, 327, 0.15f, 262.95f, 14, 0.04f, 0.04f); // подножка
            // табуреты у стойки
            for (int k = 0; k < 6; k++)
            {
                float x = 321.2f + k * 2.3f;
                B(bar, steel, x, 0.37f, 263.6f, 0.06f, 0.37f, 0.06f, PrimitiveType.Cylinder);
                B(bar, P(120, 30, 40, 0.6f), x, 0.77f, 263.6f, 0.42f, 0.05f, 0.42f, PrimitiveType.Cylinder);
                B(bar, steel, x, 0.02f, 263.6f, 0.4f, 0.02f, 0.4f, PrimitiveType.Cylinder);
            }
            // стулья у столиков и стаканы
            for (int k = 0; k < 3; k++)
            {
                float x = 321.8f + k * 5;
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = 269.8f + s * 1.35f;
                    B(bar, wood, x, 0.45f, z, 0.45f, 0.05f, 0.45f); B(bar, wood, x, 0.85f, z + s * 0.2f, 0.45f, 0.75f, 0.05f);
                    for (int l = 0; l < 4; l++) B(bar, dk, x + (l % 2 == 0 ? -0.18f : 0.18f), 0.22f, z + (l < 2 ? -0.18f : 0.18f), 0.04f, 0.44f, 0.04f);
                }
                B(bar, N(255, 170, 60, 6), x - 0.2f, 0.88f, 269.6f, 0.07f, 0.08f, 0.07f, PrimitiveType.Cylinder);
                B(bar, N(120, 220, 255, 6), x + 0.25f, 0.88f, 270.1f, 0.07f, 0.08f, 0.07f, PrimitiveType.Cylinder);
                var pl = Atmos.MakeLight(bar, LightType.Point, new Color(1f, 0.7f, 0.45f), 160, 6); pl.transform.position = new Vector3(x, 3.1f, 269.8f);
                B(bar, dk, x, 4.1f, 269.8f, 0.01f, 1.6f, 0.01f); B(bar, N(255, 190, 120, 3), x, 3.25f, 269.8f, 0.3f, 0.12f, 0.3f, PrimitiveType.Sphere);
            }
            // музыкальный автомат
            var jb = Grp("Jukebox", new Vector3(342.6f, 0, 271.5f));
            jb.rotation = Quaternion.Euler(0, -90, 0);
            B(jb, P(40, 20, 50, 0.7f), 0, 0.8f, 0, 1.0f, 1.6f, 0.6f);
            B(jb, P(40, 20, 50, 0.7f), 0, 1.6f, 0, 1.0f, 0.3f, 0.6f, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
            B(jb, N(255, 45, 150, 25), 0, 0.9f, 0.31f, 0.8f, 0.04f, 0.02f); B(jb, N(40, 230, 255, 25), 0, 1.15f, 0.31f, 0.8f, 0.04f, 0.02f);
            B(jb, N(255, 200, 80, 15), 0, 1.45f, 0.31f, 0.5f, 0.25f, 0.02f);
            Col(jb, 0, 0.9f, 0, 1, 1.8f, 0.6f);
            var jl = Atmos.MakeLight(jb, LightType.Point, new Color(1f, 0.4f, 0.8f), 260, 5); jl.transform.localPosition = new Vector3(0, 1.2f, 0.8f);
            var snd = Sfx.I.Loop(Sfx.I.jukebox, jb, 0.55f, 3); snd.maxDistance = 30;
            // бармен и посетители
            var pp = People.I;
            var bt = pp.Make("Бармен", Body.CivShort, new Color32(255, 45, 150, 255), new Color32(30, 30, 34, 255), new Color32(24, 24, 28, 255), new Vector3(326.5f, 0, 260.4f), 0, false);
            bt.PoseHook = (b, t) => { b.ShR.localRotation = Quaternion.Euler(-55, 0, -20 + Mathf.Sin(t * 5) * 18); b.ElR.localRotation = Quaternion.Euler(-70, 0, 0); b.ShL.localRotation = Quaternion.Euler(-50, 15, 0); b.ElL.localRotation = Quaternion.Euler(-60, 0, 0); };
            Seat(pp.Make("Посетитель", Body.CivHood, new Color32(40, 230, 255, 255), People.Jacket(), People.Pants(), new Vector3(323.5f, 0, 263.6f), 180, false), 0.8f, true);
            Seat(pp.Make("Посетительница", Body.CivLong, new Color32(255, 220, 60, 255), People.Jacket(), People.Pants(), new Vector3(330.4f, 0, 263.6f), 180, false), 0.8f, true);
            Seat(pp.Make("Посетитель", Body.CivShort, new Color32(70, 255, 140, 255), People.Jacket(), People.Pants(), new Vector3(326.8f, 0, 268.45f), 0, false), 0.5f, false);
            Seat(pp.Make("Посетитель", Body.CivShort, new Color32(255, 45, 150, 255), People.Jacket(), People.Pants(), new Vector3(331.8f, 0, 271.15f), 180, false), 0.5f, false);
        }
        // Сидит на табурете (high — у стойки, локти на столешнице) или на стуле.
        static void Seat(Person p, float seatY, bool high)
        {
            p.FixedYaw = true;
            float ph = Random.Range(0, 6f);
            p.PoseHook = (b, t) =>
            {
                b.Pelvis.localPosition = new Vector3(0, seatY + 0.07f, 0);
                b.HipL.localRotation = Quaternion.Euler(-88, 0, -4); b.HipR.localRotation = Quaternion.Euler(-85, 0, 4);
                b.KnL.localRotation = Quaternion.Euler(high ? 70 : 88, 0, 0); b.KnR.localRotation = Quaternion.Euler(high ? 60 : 88, 0, 0);
                b.Torso.localRotation = Quaternion.Euler(high ? 12 : 4, 0, 0);
                float sip = Mathf.Max(0, Mathf.Sin(t * 0.7f + ph) - 0.7f) * 3; // иногда подносит стакан ко рту
                b.ShR.localRotation = Quaternion.Euler(-50 - sip * 45, -10, 0); b.ElR.localRotation = Quaternion.Euler(-60 - sip * 50, 0, 0);
                b.ShL.localRotation = Quaternion.Euler(-45, 12, 0); b.ElL.localRotation = Quaternion.Euler(-55, 0, 0);
                b.Head.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f + ph) * 6, Mathf.Sin(t * 0.3f + ph) * 25, 0);
            };
        }

        // ---------- Рынок ----------
        static void Market()
        {
            var cloths = new[] { new Color32(150, 30, 40, 255), new Color32(30, 90, 120, 255), new Color32(170, 130, 40, 255), new Color32(60, 110, 60, 255), new Color32(110, 50, 120, 255), new Color32(170, 80, 40, 255) };
            var pp = People.I;
            for (int k = 0; k < 6; k++)
            {
                float x = 256 + (k % 3) * 14, z = k < 3 ? 316 : 331;
                var st = Grp("Stall", new Vector3(x, 0, z));
                // полосатый тент
                for (int s = 0; s < 6; s++)
                {
                    var c = s % 2 == 0 ? cloths[k] : new Color32(200, 196, 186, 255);
                    var a = B(st, Mats.Plain(c, 0.4f, 0), -1.84f + s * 0.736f, 2.95f, 0, 0.736f, 0.03f, 3.3f); a.localRotation = Quaternion.Euler(8, 0, 0);
                }
                // товар на прилавке
                int kind = k % 3;
                for (int g = 0; g < 6; g++)
                {
                    float gx = -1.25f + g * 0.5f;
                    if (kind == 0) // фрукты в ящиках
                    {
                        B(st, P(80, 60, 40, 0.3f), gx, 1.17f, 0, 0.42f, 0.12f, 0.6f);
                        var fc = new Color32((byte)Random.Range(150, 255), (byte)Random.Range(40, 200), (byte)Random.Range(20, 60), 255);
                        for (int f = 0; f < 6; f++) B(st, Mats.Plain(fc, 0.6f, 0), gx - 0.12f + (f % 3) * 0.12f, 1.27f, -0.15f + (f / 3) * 0.3f, 0.11f, 0.11f, 0.11f, PrimitiveType.Sphere);
                    }
                    else if (kind == 1) // электроника с экранами
                    {
                        B(st, Mats.DarkMetal, gx, 1.22f, 0, 0.36f, 0.22f, 0.3f);
                        B(st, Mats.Neon(Random.value < 0.5f ? new Color32(40, 230, 255, 255) : new Color32(255, 45, 150, 255), 6), gx, 1.24f, -0.152f, 0.28f, 0.14f, 0.005f);
                    }
                    else // лапша: миски и пар
                    {
                        B(st, P(200, 196, 186, 0.7f), gx, 1.15f, 0, 0.3f, 0.08f, 0.3f, PrimitiveType.Cylinder);
                        B(st, P(220, 180, 90, 0.4f), gx, 1.19f, 0, 0.24f, 0.01f, 0.24f, PrimitiveType.Cylinder);
                    }
                }
                // фонарики под тентом
                for (int s = -1; s <= 1; s += 2) { B(st, Mats.DarkMetal, s * 1.4f, 2.55f, 0, 0.01f, 0.3f, 0.01f); B(st, Mats.Neon(cloths[k], 30), s * 1.4f, 2.35f, 0, 0.18f, 0.24f, 0.18f, PrimitiveType.Sphere); }
                var l = Atmos.MakeLight(st, LightType.Point, (Color)(Color32)cloths[k] * 1.4f + new Color(0.3f, 0.3f, 0.3f), 320, 7); l.transform.localPosition = new Vector3(0, 2.3f, 0);
                // продавец (у Калибра место занято им самим)
                if (!(x == 270 && z == 316))
                {
                    float ph = Random.Range(0, 6f);
                    var v = pp.Make("Торговец", Random.Range(Body.CivShort, Body.CivHood + 1), cloths[k], People.Jacket(), People.Pants(), new Vector3(x + Random.Range(-0.8f, 0.8f), 0, z + 1.35f), 180, false);
                    v.PoseHook = (b, t) =>
                    {
                        float call = Mathf.Max(0, Mathf.Sin(t * 0.8f + ph)); // зазывает, взмахивая рукой
                        b.ShR.localRotation = Quaternion.Euler(-40 - call * 70, 0, -10 - call * 20); b.ElR.localRotation = Quaternion.Euler(-40 - call * 30 * Mathf.Sin(t * 8), 0, 0);
                        b.ShL.localRotation = Quaternion.Euler(-35, 10, 0); b.ElL.localRotation = Quaternion.Euler(-50, 0, 0);
                    };
                }
            }
        }
    }
}
