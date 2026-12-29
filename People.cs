using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Человек на улице: прохожий (ходит по тротуарам вокруг кварталов, при стрельбе убегает)
    // или персонаж сюжета (стоит на месте, поворачивается к игроку).
    public class Person : MonoBehaviour
    {
        public string Name; public Color32 Accent; public bool Civ, Dead;
        public Body Body;
        public float Yaw;
        public int I, J, C;              // квартал и угол, к которому идёт прохожий
        float anim, flee, deadT, speed;
        Vector3 fallDir, deadPos, homeYawV;
        public float HomeYaw;
        public bool Talking;
        public Transform Umbrella; // зонт в правой руке
        public System.Action<Body, float> PoseHook; // своя поза: сидит, играет, торгует
        public bool FixedYaw; // не поворачивается к игроку

        public Vector3 Target => new Vector3((C == 0 || C == 3) ? I * City.PITCH + 9.5f : I * City.PITCH + 50.5f, 0, C < 2 ? J * City.PITCH + 9.5f : J * City.PITCH + 50.5f);
        public Vector3 Head => transform.position + Vector3.up * 1.7f;

        // Зонт выпадает из руки и ложится на асфальт.
        void DropUmbrella()
        {
            Umbrella.SetParent(transform.parent, true);
            Umbrella.position = new Vector3(Umbrella.position.x + 0.4f, 0.05f, Umbrella.position.z);
            Umbrella.rotation = Quaternion.Euler(80, Random.Range(0, 360f), 0);
            Umbrella = null;
        }
        public void Panic() { if (Civ && !Dead) flee = Random.Range(5f, 8f); }
        public void Kill(Vector3 dir, Vector3 point)
        {
            if (Dead) return;
            Dead = true; deadT = 0;
            if (Umbrella) DropUmbrella();
            fallDir = new Vector3(dir.x, 0, dir.z).normalized; deadPos = transform.position;
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            Fx.I.Blood(point, (dir + Vector3.up * 0.3f).normalized, 16);
            Fx.I.BloodPool(transform.position + fallDir * 0.9f, Random.Range(1.1f, 1.5f));
            Sfx.I.At(Sfx.I.hurt, point, 0.7f, 1.4f);
            People.Panic(transform.position, 35);
            Story.I?.CivKilled();
        }

        // Уже мёртвое тело (жертвы кибербезумца): без потери репутации и розыска.
        public void Lay()
        {
            Dead = true; deadT = 0; Yaw = Random.Range(0, 360f);
            fallDir = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward; deadPos = transform.position;
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            Fx.I.BloodPool(transform.position + fallDir * 0.9f, Random.Range(1.1f, 1.6f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var pp = Player.I.transform.position;
            float dp = (transform.position - pp).sqrMagnitude;
            if (Dead)
            {
                if (deadT > 1) return;
                deadT += dt;
                float u = Mathf.Clamp01(deadT / 0.55f); u = u * u * (3 - 2 * u);
                Vector3 axis = Vector3.Cross(Vector3.up, fallDir.sqrMagnitude > 0.01f ? fallDir : -transform.forward);
                transform.rotation = Quaternion.AngleAxis(84 * u, axis) * Quaternion.Euler(0, Yaw, 0);
                transform.position = deadPos + Vector3.up * 0.16f * u;
                Body.Limp(u);
                return;
            }
            if (dp > 140 * 140) return;
            anim += dt;
            bool moving = false;
            if (Civ)
            {
                if (flee > 0)
                {
                    flee -= dt;
                    Vector3 d = transform.position - pp; d.y = 0;
                    if (d.sqrMagnitude > 0.01f) { d.Normalize(); Step(d, 5.5f, dt); moving = true; speed = 1; }
                }
                else
                {
                    Vector3 d = Target - transform.position; d.y = 0;
                    if (d.magnitude < 0.6f) { C = (C + (Random.value < 0.5f ? 1 : 3)) % 4; }
                    else { d.Normalize(); Step(d, 1.5f, dt); moving = true; speed = 0.5f; }
                }
            }
            else
            {
                // персонаж сюжета поворачивается к игроку, когда тот рядом
                float want = HomeYaw;
                if (dp < 6 * 6 && !FixedYaw) { var d = pp - transform.position; want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
                Yaw = Mathf.MoveTowardsAngle(Yaw, want, dt * 160);
            }
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            if (dp < 70 * 70)
            {
                Body.Pose(anim, moving ? speed : 0, 0, 0, 0, 0, 3);
                if (Umbrella) { Body.ShR.localRotation = Quaternion.Euler(-25, 0, 0); Body.ElR.localRotation = Quaternion.Euler(-100, 0, 0); }
                PoseHook?.Invoke(Body, anim);
                // лицо: говорит — двигается челюсть; игрок рядом — смотрит на него
                var st = Story.I;
                float talk = Talking && st != null && st.SpeakingNow ? Mathf.Clamp01(Mathf.Abs(Mathf.Sin(anim * 17)) * 0.9f + Mathf.Sin(anim * 5.3f) * 0.2f) : 0;
                Body.Face(talk, dp < 9 * 9 ? Player.I.Eye : (Vector3?)null, dt);
                if (Talking) Body.ShR.localRotation = Quaternion.Euler(-30 - 15 * Mathf.Sin(anim * 3), 0, -12); // жестикулирует
            }
        }
        void Step(Vector3 d, float sp, float dt)
        {
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * 230);
            Vector3 np = transform.position + d * sp * dt;
            if (!Physics.CheckCapsule(np + Vector3.up * 0.5f, np + Vector3.up * 1.5f, 0.3f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) transform.position = np;
            else C = (C + 1) % 4;
        }
    }

    public class People : MonoBehaviour
    {
        public static People I;
        public readonly List<Person> All = new List<Person>();
        public Person Marta, Barge, Caliber;
        public readonly List<Person> Extra = new List<Person>(); // персонажи режима «Корпорат»: доктор Вейс, Лиса
        // Молох в «Корпорате» может убить любого прохожего и NPC, кроме тех, без кого не пройти сюжет (Вейс, Лиса).
        public bool Killable(Person p) => p != null && !p.Dead && p.gameObject.activeSelf && !Vital(p);
        // Сюжетные персонажи и заказчики неуязвимы в обоих режимах: без них историю не закончить.
        public bool Vital(Person p) => p == Marta || p == Barge || p == Caliber || Extra.Contains(p) || (Quests.I != null && Quests.I.IsNpc(p));
        const int Layer = 11;

        public void Setup()
        {
            I = this;
            Color32[] neon = { new Color32(255, 45, 150, 255), new Color32(40, 230, 255, 255), new Color32(255, 220, 60, 255), new Color32(70, 255, 140, 255), new Color32(170, 90, 255, 255) };
            for (int k = 0; k < 80; k++)
            {
                int i = Random.Range(0, City.NB), j = Random.Range(0, City.NB), c = Random.Range(0, 4);
                var p = Make("Прохожий", Random.Range(Body.CivShort, Body.CivHood + 1), neon[Random.Range(0, neon.Length)], Jacket(), Pants(), Vector3.zero, 0, true);
                p.I = i; p.J = j; p.C = c;
                var a = p.Target; p.C = (c + 1) % 4;
                p.transform.position = Vector3.Lerp(a, p.Target, Random.value);
                if (Random.value < 0.35f) Umbrella(p);
            }
            // персонажи сюжета: Марта «Зуб», Артур, Калибр (позиции из world.h)
            Marta = Make("Марта «Зуб»", Body.Coat, new Color32(70, 255, 140, 255), new Color32(210, 215, 220, 255), new Color32(40, 44, 52, 255), Story.P_DOC, 0.3f * Mathf.Rad2Deg, false);
            Barge = Make("Артур", Body.Bald, new Color32(255, 45, 150, 255), new Color32(46, 30, 50, 255), new Color32(26, 24, 30, 255), Story.P_FIXER, Mathf.Atan2(330 - Story.P_FIXER.x, 276 - Story.P_FIXER.z) * Mathf.Rad2Deg, false, 1.12f);
            Caliber = Make("Калибр", (int)EType.Gunner, new Color32(255, 220, 60, 255), new Color32(70, 80, 50, 255), new Color32(36, 36, 30, 255), Story.P_VENDOR, 180, false);
        }

        public Person Make(string name, int style, Color32 accent, Color32 jacket, Color32 pants, Vector3 pos, float yaw, bool civ, float scale = 1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = Layer;
            go.transform.position = pos;
            var p = go.AddComponent<Person>();
            p.Name = name; p.Accent = accent; p.Civ = civ; p.Yaw = p.HomeYaw = yaw;
            var col = go.AddComponent<CapsuleCollider>(); col.center = new Vector3(0, 0.9f * scale, 0); col.height = 1.8f * scale; col.radius = 0.3f * scale;
            p.Body = Body.Make(go.transform, style, scale, accent, jacket, pants, false);
            if (civ) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; // восемьдесят теней — слишком дорого
            go.AddComponent<FarCull>(); // дальние прохожие не рисуются
            All.Add(p);
            return p;
        }
        // Одежда прохожих: приглушённые городские цвета, изредка яркий дождевик; джинсы, чёрные и серые брюки.
        static readonly Color32[] JACKETS = { new Color32(26, 26, 30, 255), new Color32(58, 60, 66, 255), new Color32(30, 38, 60, 255), new Color32(62, 64, 44, 255), new Color32(86, 58, 40, 255),
            new Color32(92, 30, 36, 255), new Color32(146, 132, 108, 255), new Color32(38, 66, 76, 255), new Color32(110, 106, 100, 255), new Color32(44, 36, 52, 255) };
        static readonly Color32[] RAINCOATS = { new Color32(170, 36, 50, 255), new Color32(210, 180, 50, 255), new Color32(40, 120, 150, 255) };
        static readonly Color32[] PANTS = { new Color32(32, 44, 70, 255), new Color32(44, 58, 86, 255), new Color32(22, 22, 26, 255), new Color32(54, 54, 58, 255), new Color32(66, 58, 44, 255) };
        public static Color32 Jacket() => Random.value < 0.12f ? RAINCOATS[Random.Range(0, RAINCOATS.Length)] : JACKETS[Random.Range(0, JACKETS.Length)];
        public static Color32 Pants() => PANTS[Random.Range(0, PANTS.Length)];

        // Купол зонта: восемь клиньев между спицами, края провисают; двусторонний.
        static Mesh canopyMesh;
        static Mesh Canopy()
        {
            if (canopyMesh) return canopyMesh;
            var v = new System.Collections.Generic.List<Vector3> { new Vector3(0, 0.26f, 0) };
            const int N = 8, S = 4; // спицы и шаги между ними
            for (int k = 0; k < N * S; k++)
            {
                float a = k * Mathf.PI * 2 / (N * S), f = (k % S) / (float)S;
                float sag = Mathf.Sin(f * Mathf.PI) * 0.045f; // между спицами ткань провисает
                float r = 0.55f - sag * 0.6f;
                v.Add(new Vector3(Mathf.Cos(a) * r, 0.02f + sag * -0.4f, Mathf.Sin(a) * r));
            }
            int nv = v.Count; v.AddRange(v.ToArray()); // отдельные вершины для изнанки, чтобы нормали не гасили друг друга
            var tri = new System.Collections.Generic.List<int>();
            for (int k = 0; k < N * S; k++) { int a = 1 + k, b = 1 + (k + 1) % (N * S); tri.Add(0); tri.Add(b); tri.Add(a); tri.Add(nv); tri.Add(nv + a); tri.Add(nv + b); }
            canopyMesh = new Mesh { name = "Canopy" };
            canopyMesh.SetVertices(v); canopyMesh.SetTriangles(tri, 0); canopyMesh.RecalculateNormals(); canopyMesh.RecalculateBounds();
            return canopyMesh;
        }
        // Зонт в правой руке: рука согнута, кисть у груди, древко вертикально, купол над головой.
        static void Umbrella(Person p)
        {
            var t = p.Body.Torso;
            var cols = new[] { new Color32(18, 18, 22, 255), new Color32(110, 20, 38, 255), new Color32(20, 52, 84, 255), new Color32(190, 190, 200, 255), new Color32(30, 60, 40, 255) };
            var m = Mats.Plain(cols[Random.Range(0, cols.Length)], 0.85f, 0);
            var u = new GameObject("Umbrella").transform; u.SetParent(t, false); u.localPosition = new Vector3(0.19f, 0, 0.36f);
            Body.Part(u, Mats.DarkMetal, new Vector3(0, 0.7f, 0), new Vector3(0.016f, 0.8f, 0.016f), PrimitiveType.Cylinder); // древко
            Body.Part(u, Mats.Rubber, new Vector3(0, 0.33f, 0), new Vector3(0.03f, 0.07f, 0.03f), PrimitiveType.Cylinder);   // ручка в кулаке
            var hook = Body.Part(u, Mats.Rubber, new Vector3(-0.025f, 0.24f, 0), new Vector3(0.025f, 0.06f, 0.025f), PrimitiveType.Capsule); // загнутый конец
            hook.localRotation = Quaternion.Euler(0, 0, -50);
            var cg = new GameObject("Canopy"); cg.transform.SetParent(u, false); cg.transform.localPosition = new Vector3(0, 1.22f, 0);
            cg.AddComponent<MeshFilter>().sharedMesh = Canopy();
            cg.AddComponent<MeshRenderer>().sharedMaterial = m;
            Body.Part(u, Mats.DarkMetal, new Vector3(0, 1.52f, 0), new Vector3(0.02f, 0.05f, 0.02f), PrimitiveType.Cylinder); // наконечник
            for (int k = 0; k < 8; k++) // кончики спиц
            {
                float a = k * Mathf.PI / 4;
                Body.Part(u, Mats.DarkMetal, new Vector3(Mathf.Cos(a) * 0.55f, 1.23f, Mathf.Sin(a) * 0.55f), new Vector3(0.012f, 0.012f, 0.012f), PrimitiveType.Sphere);
            }
            p.Umbrella = u;
        }

        // Выстрелы и взрывы распугивают прохожих.
        public static void Panic(Vector3 p, float r)
        {
            if (I == null) return;
            foreach (var c in I.All) if (c.Civ && !c.Dead && (c.transform.position - p).sqrMagnitude < r * r) c.Panic();
        }
        // Плотность толпы (пресет графики): лишние прохожие прячутся.
        public void SetCrowd(float k)
        {
            int n = 0, total = 0; foreach (var c in All) if (c.Civ) total++;
            int keep = Mathf.RoundToInt(total * k);
            foreach (var c in All) if (c.Civ && !c.Dead && c.name == "Прохожий") c.gameObject.SetActive(n++ < keep);
        }
        public Person NearNpc(Vector3 p, float r = 3.4f)
        {
            // ближайший, а не первый по списку: иначе за стоящего рядом отвечал бы Артур
            Person best = null;
            void Try(Person n)
            {
                if (n == null || !n.gameObject.activeSelf) return;
                float d = (n.transform.position - p).WithY(0).magnitude;
                if (d < r) { r = d; best = n; }
            }
            Try(Marta); Try(Barge); Try(Caliber);
            if (Quests.I != null) foreach (var n in Quests.I.Npc) Try(n);
            foreach (var n in Extra) Try(n);
            return best;
        }
    }
}
