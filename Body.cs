using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Человеческая модель из деталей с суставами и процедурной анимацией:
    // ходьба, бег, прицеливание, отдача, вздрагивание от попадания, удар, обмякание после смерти.
    public class Body
    {
        public Transform Root, Pelvis, Torso, Head, ShL, ShR, ElL, ElR, HipL, HipR, KnL, KnR, Gun, Muzzle;
        float s;
        public float Crouch;   // 0..1 — присел за укрытием
        public Transform Jaw;
        public readonly Transform[] Iris = new Transform[2], White = new Transform[2];
        float blinkT = -1, nextBlink = 3;
        // Лицо: talk 0..1 — открыт рот; look — куда смотрят глаза; моргание раз в несколько секунд.
        public void Face(float talk, Vector3? look, float dt)
        {
            if (Jaw) Jaw.localRotation = Quaternion.Euler(talk * 16, 0, 0);
            if (Iris[0] == null) return;
            Vector2 off = Vector2.zero;
            if (look.HasValue) { Vector3 l = Head.InverseTransformPoint(look.Value).normalized; off = new Vector2(Mathf.Clamp(l.x * 0.012f, -0.006f, 0.006f), Mathf.Clamp(l.y * 0.01f, -0.004f, 0.004f)); }
            nextBlink -= dt; if (nextBlink <= 0) { nextBlink = Random.Range(2.5f, 5.5f); blinkT = 0.13f; }
            float sy = 1; if (blinkT > 0) { blinkT -= dt; sy = 0.12f; }
            for (int k = 0; k < 2; k++)
            {
                float x = (k == 0 ? -0.04f : 0.04f);
                Iris[k].localPosition = new Vector3(x + off.x, 0.124f + off.y, 0.108f); Iris[k].localScale = new Vector3(0.013f, 0.013f * sy, 0.006f);
                White[k].localScale = new Vector3(0.03f, 0.016f * sy, 0.012f);
            }
        }
        public bool Limping;   // ранен в ногу

        public static Transform Part(Transform p, Material m, Vector3 pos, Vector3 size, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.layer = p.gameObject.layer;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
        static Transform Joint(Transform p, string n, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.gameObject.layer = p.gameObject.layer;
            t.SetParent(p, false); t.localPosition = pos;
            return t;
        }
        // Сегмент конечности: капсула от сустава вниз на длину len.
        static void Limb(Transform j, Material m, float len, float w, float d)
        {
            Part(j, m, new Vector3(0, -len / 2, 0), new Vector3(w, len / 2 + w * 0.25f, d), PrimitiveType.Capsule);
        }

        static readonly Color32[] Skins = { new Color32(198, 150, 120, 255), new Color32(150, 105, 80, 255), new Color32(95, 65, 50, 255), new Color32(225, 190, 165, 255) };

        // Стили людей, кроме врагов: 10 — короткая стрижка, 11 — длинные волосы, 12 — капюшон, 13 — пальто и пучок (Марта), 14 — лысый здоровяк (Артур).
        public const int CivShort = 10, CivLong = 11, CivHood = 12, Coat = 13, Bald = 14;
        public static Body Build(Transform root, EType t, float s) => Make(root, (int)t, s, Enemy.ED[(int)t].accent, default, default, true);
        public static Body Make(Transform root, int t, float s, Color32 accentC, Color32 jacketC, Color32 pantsC, bool gun)
        {
            var b = new Body { Root = root, s = s };
            var skin = Mats.Human(Skins[Random.Range(0, Skins.Length)], Mats.SKIN);
            Material jacket, pants, boots = Mats.Plain(new Color32(22, 20, 20, 255), 0.5f, 0), accent = Mats.Neon(accentC, 18), metal = Mats.Metal, dark = Mats.DarkMetal;
            switch (t)
            {
                case (int)EType.Thug: jacket = Mats.Human(new Color32(92, 52, 30, 255), Mats.LEATHER); pants = Mats.Human(new Color32(32, 36, 48, 255), Mats.DENIM); break;
                case (int)EType.Gunner: jacket = Mats.Human(new Color32(62, 66, 44, 255), Mats.SYNTH); pants = Mats.Human(new Color32(40, 40, 34, 255), Mats.SYNTH); break;
                case (int)EType.Brute: jacket = Mats.Human(new Color32(70, 26, 26, 255), Mats.LEATHER); pants = Mats.Human(new Color32(28, 28, 30, 255), Mats.DENIM); break;
                default: jacket = Mats.Human(new Color32(34, 40, 58, 255), Mats.SYNTH); pants = Mats.Human(new Color32(26, 30, 42, 255), Mats.SYNTH); break;
            }
            // одежда горожан: худи — трикотаж, остальные — кожа или синтетика; брюки — джинса
            if (jacketC.a != 0) jacket = Mats.Human(jacketC, t == CivHood ? Mats.KNIT : t == Coat ? Mats.KNIT : t == Bald ? Mats.LEATHER : (jacketC.r + jacketC.g * 3 + jacketC.b * 7) % 2 == 0 ? Mats.LEATHER : Mats.SYNTH);
            if (pantsC.a != 0) pants = Mats.Human(pantsC, Mats.DENIM);
            boots = Mats.Human(new Color32(26, 22, 20, 255), Mats.LEATHER);
            var visual = Joint(root, "Visual", Vector3.zero);
            visual.localScale = Vector3.one * s * (t == (int)EType.Brute ? 1.08f : 1);
            float bulk = t == (int)EType.Brute ? 1.35f : 1;

            b.Pelvis = Joint(visual, "Pelvis", new Vector3(0, 0.95f, 0));
            Part(b.Pelvis, pants, new Vector3(0, -0.02f, 0), new Vector3(0.3f * bulk, 0.16f, 0.2f));
            Part(b.Pelvis, pants, new Vector3(0, -0.04f, -0.01f), new Vector3(0.37f * bulk, 0.22f, 0.25f * bulk), PrimitiveType.Sphere); // таз и ягодицы
            Part(b.Pelvis, boots, new Vector3(0, 0.07f, 0), new Vector3(0.36f * bulk, 0.05f, 0.24f)); // ремень
            Part(b.Pelvis, metal, new Vector3(0, 0.07f, 0.121f), new Vector3(0.06f, 0.04f, 0.01f));
            // ноги
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -0.1f : 0.1f) * bulk;
                var hip = Joint(b.Pelvis, i == 0 ? "HipL" : "HipR", new Vector3(x, -0.05f, 0));
                Limb(hip, pants, 0.44f, 0.15f * bulk, 0.16f * bulk);
                var kn = Joint(hip, "Knee", new Vector3(0, -0.44f, 0));
                Limb(kn, pants, 0.42f, 0.13f * bulk, 0.14f * bulk);
                // обувь: голенище, подъём, скруглённый носок, каблук и подошва
                Part(kn, boots, new Vector3(0, -0.38f, 0.0f), new Vector3(0.13f * bulk, 0.1f, 0.15f), PrimitiveType.Capsule);
                Part(kn, boots, new Vector3(0, -0.41f, 0.06f), new Vector3(0.12f * bulk, 0.08f, 0.2f));
                Part(kn, boots, new Vector3(0, -0.42f, 0.15f), new Vector3(0.12f * bulk, 0.08f, 0.1f), PrimitiveType.Sphere);
                Part(kn, Mats.Rubber, new Vector3(0, -0.46f, 0.05f), new Vector3(0.13f * bulk, 0.025f, 0.29f));
                Part(kn, Mats.Rubber, new Vector3(0, -0.445f, -0.06f), new Vector3(0.12f * bulk, 0.03f, 0.07f));
                Part(kn, pants, new Vector3(0, -0.33f, 0), new Vector3(0.15f * bulk, 0.05f, 0.16f), PrimitiveType.Cylinder); // штанина на ботинке
                if (t == (int)EType.Guard) Part(kn, dark, new Vector3(0, -0.06f, 0.08f), new Vector3(0.14f, 0.16f, 0.05f)); // наколенник
                if (i == 0) { b.HipL = hip; b.KnL = kn; } else { b.HipR = hip; b.KnR = kn; }
            }
            // корпус
            b.Torso = Joint(b.Pelvis, "Torso", new Vector3(0, 0.08f, 0));
            // скруглённый торс: талия, грудная клетка, трапеции и дельты вместо одной коробки
            Part(b.Torso, jacket, new Vector3(0, 0.22f, 0), new Vector3(0.31f * bulk, 0.44f, 0.19f * bulk));
            Part(b.Torso, jacket, new Vector3(0, 0.1f, 0), new Vector3(0.35f * bulk, 0.3f, 0.22f * bulk), PrimitiveType.Sphere); // живот
            Part(b.Torso, jacket, new Vector3(0, 0.35f, 0.005f), new Vector3(0.39f * bulk, 0.34f, 0.25f * bulk), PrimitiveType.Sphere); // грудь
            Part(b.Torso, jacket, new Vector3(0, 0.48f, -0.01f), new Vector3(0.3f * bulk, 0.11f, 0.18f * bulk), PrimitiveType.Sphere); // трапеции
            for (int i = -1; i <= 1; i += 2) Part(b.Torso, jacket, new Vector3(i * 0.178f * bulk, 0.45f, 0), new Vector3(0.125f * bulk, 0.13f, 0.14f * bulk), PrimitiveType.Sphere); // дельты
            if (t == (int)EType.Guard)
            {
                Part(b.Torso, dark, new Vector3(0, 0.28f, 0.13f), new Vector3(0.36f, 0.36f, 0.05f)); // бронеплита
                Part(b.Torso, dark, new Vector3(0, 0.28f, -0.13f), new Vector3(0.36f, 0.4f, 0.05f));
                Part(b.Torso, accent, new Vector3(0.12f, 0.38f, 0.157f), new Vector3(0.06f, 0.02f, 0.005f));
            }
            else if (t == (int)EType.Gunner)
            {
                Part(b.Torso, Mats.Plain(new Color32(40, 42, 30, 255), 0.3f, 0), new Vector3(0, 0.22f, 0.125f), new Vector3(0.38f, 0.3f, 0.04f)); // разгрузка
                for (int k = 0; k < 3; k++) Part(b.Torso, Mats.Plain(new Color32(48, 50, 36, 255), 0.3f, 0), new Vector3(-0.11f + k * 0.11f, 0.17f, 0.155f), new Vector3(0.08f, 0.12f, 0.04f));
            }
            else
            {
                Part(b.Torso, Mats.Plain(new Color32(30, 30, 34, 255), 0.4f, 0), new Vector3(0, 0.3f, 0.128f * bulk), new Vector3(0.11f * bulk, 0.38f, 0.01f)); // футболка под курткой
                for (int i = -1; i <= 1; i += 2)
                {
                    if (t == Coat) { var lap = Part(b.Torso, jacket, new Vector3(i * 0.06f, 0.4f, 0.128f), new Vector3(0.045f, 0.16f, 0.01f)); lap.localRotation = Quaternion.Euler(0, 0, i * 14); } // лацканы
                    Part(b.Torso, jacket, new Vector3(i * 0.11f * bulk, 0.06f, 0.115f * bulk), new Vector3(0.1f, 0.07f, 0.015f)); // карманы
                }
                Part(b.Torso, metal, new Vector3(0.06f * bulk, 0.18f, 0.122f * bulk), new Vector3(0.006f, 0.3f, 0.006f)); // молния
                Part(b.Torso, jacket, new Vector3(0, 0.53f, -0.05f), new Vector3(0.24f * bulk, 0.09f, 0.13f), PrimitiveType.Cylinder); // воротник-стойка
            }
            if (t < CivShort || t == Bald) Part(b.Torso, accent, new Vector3(-0.21f * bulk, 0.3f, 0), new Vector3(0.012f, 0.25f, 0.03f)); // светящийся шов импланта
            if (t == Bald) // Артур: неоновый кант по бортам куртки, золотая цепь с кулоном
            {
                var gold = Mats.Plain(new Color32(230, 180, 70, 255), 0.85f, 1);
                for (int i = -1; i <= 1; i += 2) Part(b.Torso, Mats.Neon(accentC, 10), new Vector3(i * 0.07f, 0.28f, 0.13f), new Vector3(0.006f, 0.42f, 0.006f));
                for (int k = 0; k <= 10; k++) { float u = k / 10f * 2 - 1; Part(b.Torso, gold, new Vector3(u * 0.065f, 0.385f + u * u * 0.09f, 0.132f + (1 - u * u) * 0.012f), new Vector3(0.014f, 0.014f, 0.014f), PrimitiveType.Sphere); }
                var pend = Part(b.Torso, Mats.Neon(accentC, 25), new Vector3(0, 0.36f, 0.148f), new Vector3(0.03f, 0.03f, 0.008f)); pend.localRotation = Quaternion.Euler(0, 0, 45);
            }
            if (t == Coat) { Part(b.Pelvis, jacket, new Vector3(0, -0.28f, 0), new Vector3(0.44f, 0.56f, 0.27f)); Part(b.Torso, accent, new Vector3(0.12f, 0.36f, 0.123f), new Vector3(0.05f, 0.05f, 0.005f)); } // халат и бейдж
            Part(b.Torso, skin, new Vector3(0, 0.57f, 0), new Vector3(0.11f, 0.1f, 0.11f), PrimitiveType.Cylinder); // шея
            // голова
            b.Head = Joint(b.Torso, "Head", new Vector3(0, 0.62f, 0));
            // голова: черепная коробка, скулы, челюсть с подбородком, нос, уши, глаза с белками, брови, губы
            Part(b.Head, skin, new Vector3(0, 0.13f, -0.005f), new Vector3(0.198f, 0.235f, 0.232f), PrimitiveType.Sphere);
            Part(b.Head, skin, new Vector3(0, 0.075f, 0.04f), new Vector3(0.165f, 0.15f, 0.16f), PrimitiveType.Sphere); // скулы и щёки
            // нижняя челюсть на суставе у ушей: открывается, когда персонаж говорит
            b.Jaw = Joint(b.Head, "Jaw", new Vector3(0, 0.06f, 0.02f));
            Part(b.Jaw, skin, new Vector3(0, -0.035f, 0.03f), new Vector3(0.12f, 0.08f, 0.12f), PrimitiveType.Sphere); // челюсть
            Part(b.Jaw, skin, new Vector3(0, -0.06f, 0.065f), new Vector3(0.055f, 0.045f, 0.05f), PrimitiveType.Sphere); // подбородок
            Part(b.Head, Mats.Plain(new Color32(40, 12, 14, 255), 0.3f, 0), new Vector3(0, 0.036f, 0.098f), new Vector3(0.04f, 0.022f, 0.012f)); // полость рта
            var nose = Part(b.Head, skin, new Vector3(0, 0.09f, 0.115f), new Vector3(0.026f, 0.05f, 0.035f));
            nose.localRotation = Quaternion.Euler(-18, 0, 0);
            Part(b.Head, skin, new Vector3(0, 0.068f, 0.122f), new Vector3(0.038f, 0.02f, 0.025f), PrimitiveType.Sphere); // крылья носа
            for (int i = -1; i <= 1; i += 2) Part(b.Head, skin, new Vector3(i * 0.094f, 0.1f, -0.005f), new Vector3(0.02f, 0.055f, 0.038f), PrimitiveType.Sphere); // уши
            var white = Mats.Plain(new Color32(205, 200, 195, 255), 0.7f, 0);
            var iris = Mats.Plain(new Color32(18, 14, 12, 255), 0.95f, 0);
            var brow = Mats.Plain(new Color32(30, 22, 18, 255), 0.2f, 0);
            for (int i = -1; i <= 1; i += 2)
            {
                b.White[(i + 1) / 2] = Part(b.Head, white, new Vector3(i * 0.04f, 0.124f, 0.102f), new Vector3(0.03f, 0.016f, 0.012f), PrimitiveType.Sphere);
                b.Iris[(i + 1) / 2] = Part(b.Head, iris, new Vector3(i * 0.04f, 0.124f, 0.108f), new Vector3(0.013f, 0.013f, 0.006f), PrimitiveType.Sphere);
                var br = Part(b.Head, brow, new Vector3(i * 0.042f, 0.147f, 0.106f), new Vector3(0.038f, 0.008f, 0.012f));
                br.localRotation = Quaternion.Euler(0, 0, -i * 7);
            }
            var lipM = Mats.Plain(new Color32(120, 62, 58, 255), 0.5f, 0);
            Part(b.Head, lipM, new Vector3(0, 0.045f, 0.108f), new Vector3(0.042f, 0.008f, 0.014f), PrimitiveType.Sphere); // верхняя губа
            Part(b.Jaw, lipM, new Vector3(0, -0.025f, 0.087f), new Vector3(0.04f, 0.009f, 0.014f), PrimitiveType.Sphere); // нижняя губа
            switch (t)
            {
                case (int)EType.Thug: // ирокез и светящийся имплант на скуле
                    Part(b.Head, Mats.Plain(new Color32(30, 22, 18, 255), 0.3f, 0), new Vector3(0, 0.22f, -0.01f), new Vector3(0.05f, 0.08f, 0.22f));
                    Part(b.Head, accent, new Vector3(0.09f, 0.1f, 0.07f), new Vector3(0.012f, 0.05f, 0.03f));
                    break;
                case (int)EType.Gunner: // кепка
                    Part(b.Head, Mats.Plain(new Color32(36, 38, 28, 255), 0.3f, 0), new Vector3(0, 0.2f, 0.0f), new Vector3(0.21f, 0.08f, 0.23f));
                    Part(b.Head, Mats.Plain(new Color32(36, 38, 28, 255), 0.3f, 0), new Vector3(0, 0.17f, 0.14f), new Vector3(0.19f, 0.015f, 0.1f));
                    break;
                case (int)EType.Brute: // лысый, кибер-глаз
                    Part(b.Head, Mats.Neon(accentC, 40), new Vector3(0.045f, 0.13f, 0.105f), new Vector3(0.035f, 0.025f, 0.01f));
                    Part(b.Head, metal, new Vector3(0.07f, 0.15f, 0.06f), new Vector3(0.06f, 0.07f, 0.08f));
                    break;
                case CivShort:
                    Part(b.Head, HairM(), new Vector3(0, 0.2f, -0.01f), new Vector3(0.2f, 0.07f, 0.23f));
                    break;
                case CivLong:
                case Coat:
                    { var hm = HairM(); Part(b.Head, hm, new Vector3(0, 0.2f, -0.02f), new Vector3(0.21f, 0.08f, 0.24f)); Part(b.Head, hm, new Vector3(0, 0.06f, -0.1f), new Vector3(0.21f, t == Coat ? 0.12f : 0.32f, 0.07f));
                      if (t == Coat) Part(b.Head, hm, new Vector3(0, 0.18f, -0.15f), new Vector3(0.1f, 0.1f, 0.1f), PrimitiveType.Sphere); }
                    break;
                case CivHood:
                    Part(b.Head, jacket, new Vector3(0, 0.14f, -0.025f), new Vector3(0.25f, 0.28f, 0.27f), PrimitiveType.Sphere);
                    break;
                case Bald:
                    Part(b.Head, Mats.Neon(accentC, 14), new Vector3(-0.08f, 0.17f, 0.05f), new Vector3(0.012f, 0.06f, 0.06f));
                    {   // Артур: схемы-татуировки на голове, борода с усами, тёмные очки с неоновой кромкой, имплант у уха
                        var ink = Mats.Neon(accentC, 16);
                        for (int k = 0; k < 3; k++) { var ln = Part(b.Head, ink, new Vector3(-0.055f + k * 0.03f, 0.233f - Mathf.Abs(k - 1) * 0.012f, -0.02f), new Vector3(0.008f, 0.005f, 0.12f - Mathf.Abs(k - 1) * 0.03f)); ln.localRotation = Quaternion.Euler(0, 0, (k - 1) * 18); }
                        Part(b.Head, ink, new Vector3(-0.07f, 0.2f, 0.055f), new Vector3(0.014f, 0.014f, 0.014f), PrimitiveType.Sphere);
                        Part(b.Head, ink, new Vector3(-0.01f, 0.24f, 0.04f), new Vector3(0.012f, 0.012f, 0.012f), PrimitiveType.Sphere);
                        var beard = Mats.Human(new Color32(48, 40, 36, 255), Mats.HAIR);
                        Part(b.Jaw, beard, new Vector3(0, -0.035f, 0.05f), new Vector3(0.125f, 0.07f, 0.105f), PrimitiveType.Sphere);
                        Part(b.Jaw, beard, new Vector3(0, -0.07f, 0.075f), new Vector3(0.05f, 0.035f, 0.04f), PrimitiveType.Sphere);
                        Part(b.Head, beard, new Vector3(0, 0.057f, 0.113f), new Vector3(0.078f, 0.017f, 0.022f), PrimitiveType.Sphere); // усы
                        var lens = Mats.Plain(new Color32(12, 10, 16, 255), 0.95f, 0.6f);
                        for (int i = -1; i <= 1; i += 2) { Part(b.Head, lens, new Vector3(i * 0.041f, 0.124f, 0.114f), new Vector3(0.052f, 0.028f, 0.008f)); Part(b.Head, metal, new Vector3(i * 0.075f, 0.128f, 0.06f), new Vector3(0.004f, 0.006f, 0.1f)); }
                        Part(b.Head, Mats.Neon(accentC, 22), new Vector3(0, 0.139f, 0.117f), new Vector3(0.13f, 0.004f, 0.006f)); // неоновая кромка очков
                        Part(b.Head, metal, new Vector3(0.098f, 0.1f, 0.0f), new Vector3(0.02f, 0.05f, 0.04f));
                        Part(b.Head, Mats.Neon(accentC, 30), new Vector3(0.109f, 0.11f, 0.0f), new Vector3(0.004f, 0.008f, 0.008f), PrimitiveType.Sphere);
                    }
                    break;
                default: // шлем с визором
                    Part(b.Head, dark, new Vector3(0, 0.15f, -0.005f), new Vector3(0.23f, 0.21f, 0.25f), PrimitiveType.Sphere);
                    Part(b.Head, Mats.Neon(accentC, 22), new Vector3(0, 0.13f, 0.11f), new Vector3(0.17f, 0.035f, 0.02f));
                    break;
            }
            // руки
            var armM = t == (int)EType.Brute ? metal : jacket;
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -0.205f : 0.205f) * bulk;
                var sh = Joint(b.Torso, i == 0 ? "ShL" : "ShR", new Vector3(x, 0.45f, 0));
                Limb(sh, armM, 0.3f, 0.12f * bulk, 0.12f * bulk);
                var el = Joint(sh, "Elbow", new Vector3(0, -0.3f, 0));
                Limb(el, t == (int)EType.Brute ? metal : (t == (int)EType.Guard || t >= CivShort ? jacket : skin), 0.27f, 0.1f * bulk, 0.1f * bulk);
                // кисть: ладонь, согнутые пальцы, большой палец; у курток — манжета
                var hm = t == (int)EType.Brute ? dark : skin;
                Part(el, hm, new Vector3(0, -0.3f, 0.005f), new Vector3(0.08f * bulk, 0.085f, 0.035f * bulk));
                var fing = Part(el, hm, new Vector3(0, -0.36f, 0.018f), new Vector3(0.075f * bulk, 0.05f, 0.03f * bulk));
                fing.localRotation = Quaternion.Euler(25, 0, 0);
                var th = Part(el, hm, new Vector3((i == 0 ? 0.035f : -0.035f) * bulk, -0.3f, 0.03f), new Vector3(0.022f, 0.06f, 0.022f), PrimitiveType.Capsule);
                th.localRotation = Quaternion.Euler(30, 0, i == 0 ? -25 : 25);
                if (t == (int)EType.Guard || t >= CivShort) Part(el, jacket, new Vector3(0, -0.25f, 0), new Vector3(0.11f * bulk, 0.025f, 0.11f * bulk), PrimitiveType.Cylinder);
                if (t == (int)EType.Brute) Part(el, Mats.Neon(accentC, 18), new Vector3(0, -0.14f, 0.055f), new Vector3(0.02f, 0.14f, 0.01f));
                if (t == Bald) Part(el, Mats.Plain(new Color32(230, 180, 70, 255), 0.85f, 1), new Vector3(0, -0.345f, 0.022f), new Vector3(0.082f * bulk, 0.014f, 0.04f)); // перстни
                if (i == 0) { b.ShL = sh; b.ElL = el; } else { b.ShR = sh; b.ElR = el; }
            }
            // оружие в правой руке
            if (gun && t != (int)EType.Brute)
            {
                b.Gun = Joint(b.ElR, "Gun", new Vector3(0, -0.3f, 0.02f));
                b.Gun.localRotation = Quaternion.Euler(90, 0, 0);
                float len = t == (int)EType.Thug ? 0.22f : t == (int)EType.Gunner ? 0.42f : 0.62f;
                Part(b.Gun, Mats.Rubber, new Vector3(0, -0.07f, -0.02f), new Vector3(0.035f, 0.11f, 0.05f)); // рукоять
                Part(b.Gun, dark, new Vector3(0, 0.0f, len * 0.35f), new Vector3(0.045f, 0.065f, len));
                Part(b.Gun, dark, new Vector3(0, 0.012f, len * 0.85f + 0.04f), new Vector3(0.022f, 0.022f, len * 0.3f));
                if (t != (int)EType.Thug) Part(b.Gun, Mats.Rubber, new Vector3(0, -0.08f, len * 0.4f), new Vector3(0.03f, 0.12f, 0.05f)); // магазин
                if (t == (int)EType.Guard) Part(b.Gun, dark, new Vector3(0, -0.01f, -0.18f), new Vector3(0.04f, 0.09f, 0.2f)); // приклад
                b.Muzzle = Joint(b.Gun, "Muzzle", new Vector3(0, 0.012f, len * 1.0f + 0.12f));
            }
            return b;
        }

        static readonly Color32[] Hairs = { new Color32(20, 16, 14, 255), new Color32(60, 40, 26, 255), new Color32(120, 90, 50, 255), new Color32(30, 30, 34, 255), new Color32(170, 60, 140, 255), new Color32(40, 160, 190, 255) };
        static Material HairM() => Mats.Human(Hairs[Random.Range(0, Hairs.Length)], Mats.HAIR);
        // Поза каждого кадра. move 0..1 (0.5 шаг, 1 бег), aim 0..1.
        public void Pose(float t, float move, float aim, float flinch, float recoil, float punch, float speed)
        {
            float ph = t * (3.2f + speed * 0.9f) * (move > 0.7f ? 1.3f : 1);
            float amp = move;
            float sw = Mathf.Sin(ph);
            HipL.localRotation = Quaternion.Euler(-sw * 30 * amp, 0, 0);
            HipR.localRotation = Quaternion.Euler(sw * 30 * amp, 0, 0);
            KnL.localRotation = Quaternion.Euler(Mathf.Max(0, Mathf.Sin(ph - 1.4f)) * 55 * amp + 4, 0, 0);
            KnR.localRotation = Quaternion.Euler(Mathf.Max(0, -Mathf.Sin(ph - 1.4f)) * 55 * amp + 4, 0, 0);
            float breathe = Mathf.Sin(t * 1.8f) * 0.008f;
            Pelvis.localPosition = new Vector3(0, 0.95f + Mathf.Abs(Mathf.Cos(ph)) * 0.035f * amp - amp * 0.03f + breathe, 0);
            Torso.localRotation = Quaternion.Euler(amp * 8 + aim * 4 - flinch * 14 - recoil * 2, Mathf.Sin(ph) * 6 * amp * (1 - aim), 0);
            Head.localRotation = Quaternion.Euler(-amp * 6 - aim * 3 + flinch * 10, 0, 0);
            if (Limping && amp > 0) { KnR.localRotation = Quaternion.Euler(4, 0, 0); HipR.localRotation = Quaternion.Euler(sw * 12 * amp, 0, 4); Pelvis.localRotation = Quaternion.Euler(0, 0, -6 + sw * 4); } // волочит правую ногу
            else Pelvis.localRotation = Quaternion.identity;
            if (Crouch > 0.01f)
            {
                float c = Crouch;
                Pelvis.localPosition += Vector3.down * 0.4f * c;
                HipL.localRotation = Quaternion.Euler(-80 * c, 0, -6 * c) * HipL.localRotation; HipR.localRotation = Quaternion.Euler(-60 * c, 0, 6 * c) * HipR.localRotation;
                KnL.localRotation = Quaternion.Euler(115 * c, 0, 0); KnR.localRotation = Quaternion.Euler(105 * c, 0, 0);
                Torso.localRotation = Quaternion.Euler(18 * c, 0, 0) * Torso.localRotation;
            }
            // руки: свободный мах при ходьбе или удержание оружия у плеча
            Quaternion freeL = Quaternion.Euler(sw * 25 * amp - 4, 0, 6), freeR = Quaternion.Euler(-sw * 25 * amp - 4, 0, -6);
            Quaternion aimR = Quaternion.Euler(-82 - recoil * 6, -8, 0), aimL = Quaternion.Euler(-70, 32, 0);
            ShR.localRotation = Quaternion.Slerp(freeR, aimR, aim);
            ShL.localRotation = Quaternion.Slerp(freeL, aimL, aim);
            ElR.localRotation = Quaternion.Euler(Mathf.Lerp(-12, -6, aim), 0, 0);
            ElL.localRotation = Quaternion.Euler(Mathf.Lerp(-12, -55, aim), 0, 0);
            if (Gun) Gun.localRotation = Quaternion.Euler(Mathf.Lerp(45, 90, aim), 0, 0);
            if (punch > 0) // громила: выпад правой
            {
                float k = Mathf.Sin(punch * Mathf.PI);
                ShR.localRotation = Quaternion.Euler(-90 * k - 10, 0, 0);
                ElR.localRotation = Quaternion.Euler(-60 * (1 - k), 0, 0);
                Torso.localRotation = Quaternion.Euler(10 * k, -20 * k, 0);
            }
        }
        // После смерти: конечности обмякают и раскидываются.
        public void Limp(float u)
        {
            ShL.localRotation = Quaternion.Euler(-150 * u, 0, 40 * u);
            ShR.localRotation = Quaternion.Euler(-140 * u, 0, -50 * u);
            ElL.localRotation = Quaternion.Euler(-20 * u, 0, 0);
            ElR.localRotation = Quaternion.Euler(-35 * u, 0, 0);
            HipL.localRotation = Quaternion.Euler(-8 * u, 0, 10 * u);
            HipR.localRotation = Quaternion.Euler(-22 * u, 0, -6 * u);
            KnL.localRotation = Quaternion.Euler(10 * u, 0, 0);
            KnR.localRotation = Quaternion.Euler(30 * u, 0, 0);
            Head.localRotation = Quaternion.Euler(-25 * u, 30 * u, 0);
            Torso.localRotation = Quaternion.identity;
        }
    }
}
