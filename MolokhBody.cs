using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Модель Молоха (перенос drawMolokh): сутулый стальной корпус ~4 м, левая боевая сторона тёмно-красная,
    // ствол в правом предплечье, ранец с пусковой установкой, утопленный шлем. Суставы анимируются процедурно.
    public class MolokhBody
    {
        public Transform Root, Torso, Chest, Head, Muzzle, Stump;
        readonly Transform[] hip = new Transform[2], knee = new Transform[2], foot = new Transform[2], sh = new Transform[2], el = new Transform[2];
        Material tubes;
        float salvoGlow;

        static Material M(int r, int g, int b, float sm = 0.55f, float mt = 0.85f) => Mats.Plain(new Color32((byte)r, (byte)g, (byte)b, 255), sm, mt);
        static Transform J(Transform p, float x, float y, float z) { var t = new GameObject("J").transform; t.SetParent(p, false); t.localPosition = new Vector3(x, y, z); return t; }
        static Transform B(Transform p, Material m, float x, float y, float z, float w, float h, float d, float ax = 0, float az = 0)
        {
            var t = Body.Part(p, m, new Vector3(x, y, z), new Vector3(w, h, d));
            if (ax != 0 || az != 0) t.localRotation = Quaternion.Euler(ax, 0, az);
            return t;
        }

        public static MolokhBody Build(Transform root)
        {
            var b = new MolokhBody();
            // тёмный металл; цвета из C++ осветлены, чтобы PBR-металл отражал город, а не был чёрной дырой
            Material arm = M(30, 32, 38), pl = M(52, 54, 62, 0.6f), rarm = M(92, 26, 22, 0.5f, 0.75f), rpl = M(130, 40, 32, 0.55f, 0.75f);
            Material edge = M(110, 114, 128, 0.7f, 0.95f), dk = M(12, 12, 15, 0.45f, 0.6f), hyd = M(90, 92, 104, 0.8f, 1f);
            Material slot = M(4, 4, 6, 0.2f, 0), scuff = M(140, 142, 156, 0.75f, 1f), cab = M(150, 30, 26, 0.5f, 0.2f);
            Material red = Mats.Neon(new Color32(255, 40, 30, 255), 26);
            b.tubes = new Material(Mats.Neon(new Color32(160, 26, 20, 255), 2));
            var body = J(root, 0, 0, 0); body.name = "Body"; b.Root = body;
            // ноги
            for (int i = 0; i < 2; i++)
            {
                int sgn = i == 0 ? -1 : 1;
                var h = J(body, sgn * 0.38f, 1.92f, 0); b.hip[i] = h;
                B(h, arm, 0, -0.45f, 0, 0.48f, 0.9f, 0.52f);
                B(h, pl, sgn * 0.02f, -0.42f, 0.28f, 0.4f, 0.7f, 0.07f, -4);
                B(h, slot, sgn * 0.02f, -0.3f, 0.325f, 0.22f, 0.05f, 0.012f); B(h, slot, sgn * 0.02f, -0.52f, 0.325f, 0.22f, 0.05f, 0.012f);
                B(h, scuff, sgn * 0.17f, -0.66f, 0.325f, 0.06f, 0.08f, 0.012f);
                B(h, hyd, sgn * 0.26f, -0.5f, 0, 0.06f, 0.6f, 0.36f);
                var k = J(h, 0, -0.92f, 0); b.knee[i] = k;
                B(k, pl, 0, 0, 0.08f, 0.46f, 0.32f, 0.52f);
                B(k, edge, 0, 0.02f, 0.35f, 0.3f, 0.2f, 0.04f);
                var s = J(k, 0, 0, 0);
                b.knee[i] = s; // сгиб колена
                B(s, arm, 0, -0.46f, 0, 0.42f, 0.92f, 0.46f);
                B(s, pl, 0, -0.42f, 0.25f, 0.36f, 0.72f, 0.06f, 4);
                B(s, scuff, -0.13f, -0.6f, 0.29f, 0.07f, 0.1f, 0.012f);
                B(s, red, 0, -0.5f, 0.285f, 0.08f, 0.08f, 0.02f);
                var f = J(s, 0, 0, 0); b.foot[i] = f;
                B(f, dk, 0, -0.98f, 0.14f, 0.54f, 0.2f, 0.82f);
                B(f, pl, 0, -0.86f, 0.38f, 0.48f, 0.08f, 0.3f);
            }
            // таз
            B(body, arm, 0, 1.98f, 0, 0.96f, 0.32f, 0.58f);
            B(body, pl, 0, 1.98f, 0.31f, 0.52f, 0.3f, 0.06f, 8);
            B(body, slot, 0, 2.0f, 0.35f, 0.3f, 0.04f, 0.012f);
            var torso = J(body, 0, 2.08f, 0); b.Torso = torso;
            B(torso, dk, 0, 0.28f, -0.04f, 0.6f, 0.5f, 0.42f);
            for (int k = -2; k <= 2; k++)
            {
                B(torso, cab, k * 0.1f, 0.28f, 0.19f, 0.05f, 0.5f, 0.05f);
                B(torso, red, k * 0.1f, 0.2f + (k & 1) * 0.12f, 0.215f, 0.06f, 0.04f, 0.04f);
            }
            var ch = J(torso, 0, 0.5f, 0); b.Chest = ch;
            B(ch, arm, 0, 0.45f, 0, 1.34f, 0.92f, 0.8f);
            B(ch, pl, 0, 0.46f, 0.43f, 1.0f, 0.84f, 0.1f, -6);
            B(ch, edge, 0, 0.87f, 0.47f, 0.92f, 0.05f, 0.02f);
            B(ch, slot, -0.26f, 0.62f, 0.49f, 0.24f, 0.07f, 0.012f); B(ch, slot, -0.26f, 0.5f, 0.49f, 0.16f, 0.05f, 0.012f);
            B(ch, slot, 0.24f, 0.3f, 0.49f, 0.18f, 0.22f, 0.012f); B(ch, slot, -0.02f, 0.14f, 0.49f, 0.4f, 0.04f, 0.012f);
            B(ch, scuff, -0.38f, 0.2f, 0.495f, 0.08f, 0.06f, 0.012f); B(ch, scuff, 0.34f, 0.7f, 0.495f, 0.1f, 0.05f, 0.012f);
            for (int k = 0; k < 4; k++) B(ch, scuff, -0.42f + (k & 1) * 0.84f, 0.12f + (k >> 1) * 0.66f, 0.495f, 0.035f, 0.035f, 0.012f);
            B(ch, red, 0.24f, 0.56f, 0.5f, 0.05f, 0.05f, 0.02f);
            B(ch, pl, -0.64f, 0.4f, 0.1f, 0.12f, 0.7f, 0.6f, 0, -6); B(ch, rpl, 0.66f, 0.4f, 0.1f, 0.14f, 0.74f, 0.64f, 0, 6);
            // ранец с пусковой
            B(ch, dk, 0, 0.55f, -0.56f, 1.02f, 0.95f, 0.42f);
            B(ch, arm, 0, 1.12f, -0.5f, 0.94f, 0.36f, 0.5f);
            for (int k = 0; k < 3; k++) B(ch, hyd, -0.44f + k * 0.44f, 0.6f, -0.78f, 0.04f, 0.6f, 0.04f);
            for (int a = 0; a < 3; a++) for (int c = 0; c < 2; c++) B(ch, b.tubes, -0.28f + a * 0.28f, 1.31f, -0.62f + c * 0.24f, 0.17f, 0.04f, 0.17f);
            // наплечники: левый (боевая сторона) крупнее и тёмно-красный
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                bool big = sgn > 0;
                float k = big ? 1.25f : 1.0f, x = sgn * (big ? 1.0f : 0.9f);
                Material A = big ? rarm : arm, Bm = big ? rpl : pl;
                B(ch, A, x, 0.9f, 0, 0.62f * k, 0.5f * k, 0.82f * k);
                B(ch, Bm, x + sgn * 0.08f, 0.9f + 0.28f * k, 0, 0.66f * k, 0.12f, 0.9f * k, 0, -sgn * 14f);
                B(ch, Bm, x + sgn * 0.3f * k, 0.92f, 0, 0.1f, 0.5f * k, 0.8f * k, 0, sgn * 10f);
                B(ch, slot, x, 0.92f, 0.415f * k, 0.3f * k, 0.06f, 0.012f);
                B(ch, scuff, x + sgn * 0.18f * k, 1.06f, 0.415f * k, 0.08f, 0.06f, 0.012f);
                B(ch, edge, x + sgn * 0.36f * k, 0.98f, 0.2f, 0.02f, 0.06f, 0.2f);
                B(ch, red, x, 0.76f, 0.42f * k, 0.08f, 0.08f, 0.02f);
            }
            // руки: правая со стволом (sgn −1), левая массивная красная
            for (int i = 0; i < 2; i++)
            {
                int sgn = i == 0 ? -1 : 1;
                bool gunArm = sgn < 0, big = sgn > 0;
                float k = big ? 1.18f : 1.0f, x = sgn * (big ? 1.16f : 1.04f);
                Material A = big ? rarm : arm, Bm = big ? rpl : pl;
                var s = J(ch, x, 0.66f, 0); b.sh[i] = s;
                B(s, A, 0, -0.4f, 0, 0.36f * k, 0.8f, 0.38f * k);
                B(s, hyd, sgn * 0.2f * k, -0.38f, -0.06f, 0.06f, 0.56f, 0.14f);
                B(s, dk, 0, -0.84f, 0, 0.42f * k, 0.18f, 0.44f * k);
                var e = J(s, 0, -0.88f, 0); b.el[i] = e;
                B(e, A, 0, -0.46f, 0.02f, 0.56f * k, 0.92f, 0.58f * k);
                B(e, Bm, sgn * 0.3f * k, -0.46f, 0.02f, 0.06f, 0.78f, 0.5f * k, 0, sgn * 3f);
                B(e, Bm, 0, -0.42f, 0.31f * k, 0.44f * k, 0.7f, 0.05f, 2);
                B(e, slot, 0, -0.24f, 0.345f * k, 0.26f, 0.05f, 0.012f); B(e, slot, -0.1f, -0.5f, 0.345f * k, 0.12f, 0.18f, 0.012f);
                B(e, scuff, 0.12f, -0.62f, 0.345f * k, 0.07f, 0.07f, 0.012f);
                B(e, edge, 0, -0.18f, 0.35f * k, 0.3f * k, 0.04f, 0.02f);
                if (gunArm)
                {
                    B(e, dk, 0, -0.64f, 0.36f, 0.16f, 0.52f, 0.16f);
                    B(e, red, 0, -0.92f, 0.36f, 0.08f, 0.06f, 0.08f);
                    b.Muzzle = J(e, 0, -0.98f, 0.36f);
                }
                B(e, dk, 0, -1.08f, 0.04f, 0.58f * k, 0.44f * k, 0.58f * k);
                for (int q = 0; q < 4; q++) B(e, Bm, (-0.2f + q * 0.135f) * k, -1.2f * k, 0.3f * k, 0.11f * k, 0.2f, 0.08f);
                B(e, scuff, 0.2f * k, -1.0f, 0.335f * k, 0.06f, 0.05f, 0.012f);
            }
            // шея и шлем (шлем — отдельный узел: при гибели отрывается)
            B(ch, dk, 0, 1.0f, 0.02f, 0.58f, 0.2f, 0.54f);
            b.Stump = B(ch, Mats.Neon(new Color32(255, 120, 40, 255), 30), 0, 1.12f, 0.06f, 0.22f, 0.06f, 0.22f);
            b.Stump.gameObject.SetActive(false);
            var hd = J(ch, 0, 0, 0); b.Head = hd;
            B(hd, pl, -0.31f, 1.08f, 0.1f, 0.12f, 0.36f, 0.5f, 0, 12); B(hd, rpl, 0.33f, 1.1f, 0.1f, 0.14f, 0.4f, 0.54f, 0, -12);
            B(hd, arm, 0, 1.2f, 0.16f, 0.4f, 0.42f, 0.44f);
            B(hd, pl, 0, 1.13f, 0.37f, 0.34f, 0.24f, 0.06f, 12);
            B(hd, slot, 0, 1.09f, 0.405f, 0.22f, 0.03f, 0.012f); B(hd, slot, 0, 1.15f, 0.405f, 0.22f, 0.03f, 0.012f);
            B(hd, red, 0, 1.28f, 0.385f, 0.3f, 0.05f, 0.02f);
            B(hd, edge, 0, 1.43f, 0.14f, 0.06f, 0.06f, 0.4f);
            B(hd, scuff, -0.14f, 1.36f, 0.385f, 0.05f, 0.04f, 0.012f);
            return b;
        }

        // Навести руку (0 — с пулемётом, 1 — большая) прямо на точку: рука висит вдоль −y плеча, локоть выпрямлен.
        public void AimArm(int i, Vector3 world)
        {
            var s = sh[i]; Vector3 d = (world - s.position).normalized;
            s.localRotation = Quaternion.FromToRotation(Vector3.down, s.parent.InverseTransformDirection(d));
            el[i].localRotation = Quaternion.identity;
        }
        public Vector3 Hand(int i) => el[i].TransformPoint(new Vector3(0, -1.15f, 0.2f)); // кулак: отсюда уходят ракеты большой руки
        // armGun/armBig < 900 — принудительный угол руки (катсцены).
        public void Pose(float t, bool walk, bool firing, bool charging, float salvoT, float armGun = 999, float armBig = 999)
        {
            float ph = walk ? t * 6.5f : 0, sw = Mathf.Sin(ph), cw = Mathf.Cos(ph);
            float lean = charging ? 26f : 13f + Mathf.Sin(t * 1.3f) * 1.5f;
            Root.localPosition = new Vector3(0, walk ? Mathf.Abs(cw) * 0.06f : 0, 0);
            for (int i = 0; i < 2; i++)
            {
                int sgn = i == 0 ? -1 : 1;
                float a = (sgn < 0 ? -sw : sw) * 26 - 8, bend = walk ? Mathf.Max(0, sgn < 0 ? -cw : cw) * 40 + 10 : 16;
                hip[i].localRotation = Quaternion.Euler(a, 0, 0);
                knee[i].localRotation = Quaternion.Euler(bend, 0, 0);
                foot[i].localRotation = Quaternion.Euler(-bend - a, 0, 0); // стопа ровно на земле
            }
            Torso.localRotation = Quaternion.Euler(lean, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                int sgn = i == 0 ? -1 : 1;
                bool gunArm = sgn < 0;
                float a = gunArm && firing ? -72f - lean : (walk ? (sgn < 0 ? sw : -sw) * 20 : 0) - lean * 0.6f;
                if (charging) a = -30 - lean;
                float forced = gunArm ? armGun : armBig;
                bool f = forced < 900;
                if (f) a = forced - lean;
                sh[i].localRotation = Quaternion.Euler(a, 0, sgn * -6f);
                el[i].localRotation = Quaternion.Euler((gunArm && firing) || f ? 0f : -10f, 0, 0);
            }
            // ранец светится сразу после залпа
            float rk = salvoT < 0.5f ? 1 - salvoT * 2 : 0;
            if (Mathf.Abs(rk - salvoGlow) > 0.01f)
            {
                salvoGlow = rk;
                tubes.SetVector("_EmissiveColor", (Vector4)(Color.Lerp(new Color(0.63f, 0.1f, 0.08f), new Color(1f, 0.78f, 0.47f), rk).linear * (2 + 40 * rk)));
            }
        }
    }
}
