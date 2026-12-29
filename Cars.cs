using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Машина (перенос Car / drawCar): на земле колёса, в воздухе колёса ложатся плашмя и светятся как сопла.
    public class Car
    {
        public Transform T, Tilt, Body;
        public readonly Transform[] Wheel = new Transform[4], Spin = new Transform[4];
        public GameObject[] Jets;
        public Vector3 P, Vel, Target;
        public float Yaw, Speed, Steer, SpinA, Brake, Alt, BlockT, PassT; // BlockT — сколько стоит в пробке, PassT — объезд поверху
        public bool Traffic = true, Van, Crushed, Bike;
        public int Dir, A, B;
        public Material Tail;
        public AudioSource Engine;
        public float Len => Bike ? 2.1f : Van ? 5.0f : 4.5f;
        public float Half => Bike ? 0.4f : 1.0f;
    }

    public class Cars : MonoBehaviour
    {
        public static Cars I;
        public readonly List<Car> All = new List<Car>();
        public Car Driving;
        readonly List<Light> heads = new List<Light>();
        Light myHead;
        float poolT;
        Material glass, trim, dark, headM, plate, jet, tire, rim;
        const int CarLayer = 10;
        const float PITCH = City.PITCH; const int NB = City.NB;

        static Vector3 DirV(int d) { switch (d & 3) { case 0: return Vector3.right; case 1: return Vector3.forward; case 2: return Vector3.left; default: return Vector3.back; } }
        static Vector3 LanePoint(int a, int b, int d) { var f = DirV(d); return new Vector3(a * PITCH - f.z * 4, 0, b * PITCH + f.x * 4); }

        public void Setup()
        {
            I = this;
            glass = Mats.Plain(new Color32(8, 12, 20, 255), 0.95f, 0.3f);
            trim = Mats.Plain(new Color32(18, 18, 22, 255), 0.4f, 0.2f);
            tire = Mats.Plain(new Color32(12, 12, 14, 255), 0.35f, 0);
            rim = Mats.Plain(new Color32(90, 92, 100, 255), 0.8f, 1f);
            plate = Mats.Plain(new Color32(210, 210, 200, 255), 0.5f, 0);
            headM = Mats.Neon(new Color32(255, 244, 214, 255), 60);
            jet = Mats.Neon(new Color32(120, 220, 255, 255), 30);
            // трафик по воздушным полосам: встречные и поперечные потоки на разных высотах
            for (int k = 0; k < 40; k++)
            {
                var c = new Car { A = Random.Range(1, NB), B = Random.Range(1, NB), Dir = Random.Range(0, 4) };
                c.Alt = ((c.Dir & 1) == 1 ? 21f : 14f) + (k % 3) * 2.2f;
                c.P = LanePoint(c.A, c.B, c.Dir); c.P.y = c.Alt;
                var d = DirV(c.Dir); c.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Build(c, RandomPaint());
                PickNext(c);
                All.Add(c);
            }
            Parked(262, 293.6f, 90, new Color32(160, 30, 60, 255), false);
            Parked(322, 293.6f, 90, new Color32(30, 110, 150, 255), false);
            for (int k = 0; k < 10; k++) Parked(Random.Range(1, 10) * PITCH + 6.4f, Random.Range(0, 10) * PITCH + 30 + Random.Range(-12f, 12f), 0, RandomPaint(), false);
            Parked(150, 502, 90, new Color32(120, 110, 40, 255), true);
            Parked(303.2f, 244, 0, new Color32(150, 20, 40, 255), false); // у старта игрока
            // мотоциклы: только по земле, быстрее разгоняются, в повороте ложатся набок
            ParkedBike(297.2f, 241, 0, new Color32(30, 30, 34, 255)); ParkedBike(262.5f, 300.5f, 90, new Color32(180, 30, 50, 255)); ParkedBike(340, 299.4f, 270, new Color32(40, 140, 170, 255));
            for (int i = 0; i < 12; i++) heads.Add(HeadLight());
            myHead = HeadLight();
        }
        static Color32 RandomPaint() => new Color32((byte)Random.Range(30, 160), (byte)Random.Range(30, 120), (byte)Random.Range(40, 170), 255);
        Light HeadLight()
        {
            var l = Atmos.MakeLight(transform, LightType.Spot, new Color(1f, 0.93f, 0.82f), 2600, 40);
            l.spotAngle = 55; l.innerSpotAngle = 25;
            l.enabled = false;
            return l;
        }
        public Car ParkedBike(float x, float z, float yaw, Color32 col)
        {
            var c = new Car { P = new Vector3(x, 0, z), Yaw = yaw, Traffic = false, Bike = true };
            BuildBike(c, col);
            All.Add(c);
            return c;
        }
        void BuildBike(Car c, Color32 col)
        {
            var root = new GameObject("Bike").transform; root.SetParent(transform, false); root.gameObject.layer = CarLayer;
            c.T = root;
            var paint = Mats.Plain(col, 0.86f, 0.55f);
            c.Tail = new Material(Mats.Neon(new Color32(255, 30, 30, 255), 4));
            c.Tilt = new GameObject("Tilt").transform; c.Tilt.SetParent(root, false);
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("Wheel").transform; w.SetParent(c.Tilt, false); w.localPosition = new Vector3(0, 0.36f, i == 0 ? 0.72f : -0.72f);
                var s = new GameObject("Spin").transform; s.SetParent(w, false);
                if (i < 2)
                {
                    var tr = Box(s, tire, 0, 0, 0, 0.72f, 0.12f, 0.72f, PrimitiveType.Cylinder); tr.localRotation = Quaternion.Euler(0, 0, 90);
                    Box(s, rim, 0, 0, 0, 0.4f, 0.13f, 0.4f, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(0, 0, 90);
                }
                c.Wheel[i] = w; c.Spin[i] = s;
            }
            c.Body = new GameObject("Body").transform; c.Body.SetParent(c.Tilt, false);
            var b = c.Body;
            Box(b, paint, 0, 0.75f, 0.05f, 0.34f, 0.32f, 1.0f, PrimitiveType.Cube);               // бак и корпус
            Box(b, paint, 0, 0.82f, 0.55f, 0.3f, 0.3f, 0.36f, PrimitiveType.Cube).localRotation = Quaternion.Euler(-25, 0, 0); // обтекатель
            Box(b, glass, 0, 1.0f, 0.62f, 0.26f, 0.18f, 0.04f, PrimitiveType.Cube).localRotation = Quaternion.Euler(-35, 0, 0);
            Box(b, trim, 0, 0.88f, -0.45f, 0.28f, 0.1f, 0.6f, PrimitiveType.Cube);                 // седло
            Box(b, trim, 0, 0.55f, -0.2f, 0.26f, 0.3f, 0.5f, PrimitiveType.Cube);                  // мотор
            Box(b, rim, 0.12f, 0.45f, -0.6f, 0.08f, 0.08f, 0.6f, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0); // выхлоп
            Box(b, trim, 0, 1.02f, 0.5f, 0.7f, 0.04f, 0.04f, PrimitiveType.Cube);                  // руль
            Box(b, rim, 0, 0.62f, 0.62f, 0.05f, 0.62f, 0.05f, PrimitiveType.Cube).localRotation = Quaternion.Euler(-20, 0, 0); // вилка
            Box(b, Mats.Neon(col, 10), 0, 0.62f, 0.05f, 0.36f, 0.02f, 0.9f, PrimitiveType.Cube);  // подсветка
            Box(b, headM, 0, 0.86f, 0.74f, 0.16f, 0.1f, 0.04f, PrimitiveType.Cube);
            Box(b, c.Tail, 0, 0.9f, -0.78f, 0.18f, 0.06f, 0.04f, PrimitiveType.Cube);
            c.Jets = new GameObject[0];
            var bc = root.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.7f, 0); bc.size = new Vector3(0.6f, 1.2f, 2.1f);
            Apply(c);
        }
        public Car Parked(float x, float z, float yaw, Color32 col, bool van)
        {
            var c = new Car { P = new Vector3(x, 0, z), Yaw = yaw, Traffic = false, Van = van };
            Build(c, col);
            All.Add(c);
            return c;
        }

        // ---------- Модель ----------
        static Transform Box(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz)
        {
            var t = Body.Part(p, m, new Vector3(x, y, z), new Vector3(sx, sy, sz));
            t.gameObject.layer = CarLayer;
            return t;
        }
        void Build(Car c, Color32 col)
        {
            var root = new GameObject(c.Van ? "Van" : "Car").transform; root.SetParent(transform, false);
            root.gameObject.layer = CarLayer;
            c.T = root;
            var paint = Mats.Plain(col, 0.86f, 0.55f); // лак
            var darkPaint = Mats.Plain(new Color32((byte)(col.r * 0.55f), (byte)(col.g * 0.55f), (byte)(col.b * 0.55f), 255), 0.7f, 0.5f);
            c.Tail = new Material(Mats.Neon(new Color32(255, 30, 30, 255), 4));
            float len = c.Len, wb = len / 2 - 0.85f;
            c.Tilt = new GameObject("Tilt").transform; c.Tilt.SetParent(root, false);
            // колёса
            float[] wx = { -0.92f, 0.92f, -0.92f, 0.92f }, wz = { wb, wb, -wb, -wb };
            var jets = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("Wheel").transform; w.SetParent(c.Tilt, false); w.localPosition = new Vector3(wx[i], 0.34f, wz[i]);
                var s = new GameObject("Spin").transform; s.SetParent(w, false);
                var tr = Box(s, tire, 0, 0, 0, 0.26f, 0.62f, 0.62f, PrimitiveType.Cylinder);
                tr.localRotation = Quaternion.Euler(0, 0, 90); tr.localScale = new Vector3(0.64f, 0.13f, 0.64f);
                var rr = Box(s, rim, wx[i] > 0 ? 0.13f : -0.13f, 0, 0, 0.36f, 0.02f, 0.36f, PrimitiveType.Cylinder);
                rr.localRotation = Quaternion.Euler(0, 0, 90);
                var j = Box(w, jet, wx[i] > 0 ? -0.2f : 0.2f, 0, 0, 0.06f, 0.46f, 0.46f); jets.Add(j.gameObject);
                c.Wheel[i] = w; c.Spin[i] = s;
            }
            c.Body = new GameObject("Body").transform; c.Body.SetParent(c.Tilt, false);
            var b = c.Body;
            if (c.Van)
            {
                Box(b, paint, 0, 1.15f, -0.3f, 2.0f, 1.6f, len - 0.9f);
                Box(b, paint, 0, 0.85f, len / 2 - 0.5f, 1.96f, 1.0f, 1.0f);
                Box(b, glass, 0, 1.45f, len / 2 - 0.72f, 1.8f, 0.5f, 0.52f);
                Box(b, trim, 0, 0.42f, 0, 2.04f, 0.16f, len + 0.1f);
            }
            else
            {
                Box(b, paint, 0, 0.62f, 0, 1.92f, 0.46f, len);
                Box(b, paint, 0, 0.9f, wb + 0.1f, 1.8f, 0.12f, 1.25f);                       // капот
                Box(b, paint, 0, 0.9f, -wb - 0.15f, 1.8f, 0.14f, 1.0f);                      // багажник
                Box(b, glass, 0, 1.14f, -0.15f, 1.62f, 0.44f, 2.0f);                         // кабина
                Box(b, glass, 0, 1.12f, 0.92f, 1.6f, 0.42f, 0.5f).localRotation = Quaternion.Euler(-48, 0, 0); // лобовое стекло
                Box(b, glass, 0, 1.12f, -1.2f, 1.6f, 0.42f, 0.4f).localRotation = Quaternion.Euler(45, 0, 0);
                Box(b, darkPaint, 0, 1.39f, -0.2f, 1.56f, 0.07f, 1.55f);                     // крыша
                Box(b, darkPaint, -0.8f, 1.14f, -0.15f, 0.05f, 0.44f, 0.09f); Box(b, darkPaint, 0.8f, 1.14f, -0.15f, 0.05f, 0.44f, 0.09f);
                Box(b, trim, 0, 0.4f, 0, 1.96f, 0.14f, len + 0.12f);
                Box(b, darkPaint, -1.0f, 1.0f, 0.75f, 0.14f, 0.08f, 0.16f); Box(b, darkPaint, 1.0f, 1.0f, 0.75f, 0.14f, 0.08f, 0.16f);
                Box(b, Mats.Neon(col, 6), 0, 0.5f, len / 2 + 0.02f, 1.2f, 0.03f, 0.02f);     // светящаяся полоса решётки
            }
            float fy = c.Van ? 0.75f : 0.72f;
            Box(b, headM, -0.66f, fy, len / 2 + 0.01f, 0.42f, 0.13f, 0.04f);
            Box(b, headM, 0.66f, fy, len / 2 + 0.01f, 0.42f, 0.13f, 0.04f);
            Box(b, c.Tail, -0.66f, fy + 0.03f, -len / 2 - 0.01f, 0.44f, 0.1f, 0.04f);
            Box(b, c.Tail, 0.66f, fy + 0.03f, -len / 2 - 0.01f, 0.44f, 0.1f, 0.04f);
            Box(b, plate, 0, fy - 0.12f, -len / 2 - 0.02f, 0.5f, 0.12f, 0.02f);
            // днищевые сопла в полёте
            jets.Add(Box(c.Tilt, jet, 0, 0.26f, wb, 1.5f, 0.04f, 0.5f).gameObject);
            jets.Add(Box(c.Tilt, jet, 0, 0.26f, -wb, 1.5f, 0.04f, 0.5f).gameObject);
            c.Jets = jets.ToArray();
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, c.Van ? 1.0f : 0.8f, 0); bc.size = new Vector3(2.0f, c.Van ? 1.9f : 1.4f, len);
            Apply(c);
        }
        static Transform Box(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz, PrimitiveType pt)
        {
            var t = Body.Part(p, m, new Vector3(x, y, z), new Vector3(sx, sy, sz), pt);
            t.gameObject.layer = CarLayer;
            return t;
        }

        void Apply(Car c)
        {
            c.T.position = c.P;
            c.T.rotation = Quaternion.Euler(0, c.Yaw, 0);
            if (c.Crushed) { c.T.localScale = new Vector3(1.18f, 0.26f, 1.08f); }
            if (c.Bike) // мотоцикл: ложится в поворот, колёса крутятся, полёта нет
            {
                float lean = Mathf.Clamp(c.Steer * Mathf.Abs(c.Speed) * 1.1f, -32, 32);
                c.Tilt.localRotation = Quaternion.Euler(c.Brake * Mathf.Clamp(c.Speed * 0.1f, -2, 2), 0, -lean);
                c.Spin[0].localRotation = c.Spin[1].localRotation = Quaternion.Euler(c.SpinA * Mathf.Rad2Deg, 0, 0);
                c.Wheel[0].localRotation = Quaternion.Euler(0, c.Steer * 20, 0);
                float tb0 = c.Brake > 0 ? 30 : 4;
                if (Mathf.Abs(c.Tail.GetVector("_EmissiveColor").x - tb0) > 0.5f) c.Tail.SetVector("_EmissiveColor", (Vector4)(new Color(1f, 0.12f, 0.12f).linear * tb0));
                return;
            }
            float fly = c.Crushed ? 0 : Mathf.Clamp01(c.P.y / 1.5f);
            float roll = Mathf.Clamp(c.Steer * c.Speed * 0.35f, -5, 5), pitch = -Mathf.Clamp(c.Vel.y * 1.2f, -10, 10) * fly + c.Brake * Mathf.Clamp(c.Speed * 0.15f, -1.5f, 1.5f);
            c.Tilt.localRotation = Quaternion.Euler(pitch, 0, -roll);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.92f : 0.92f, z = i < 2 ? c.Len / 2 - 0.85f : -(c.Len / 2 - 0.85f);
                c.Wheel[i].localPosition = new Vector3(x + (x > 0 ? 0.16f : -0.16f) * fly, 0.34f + 0.1f * fly, z);
                c.Wheel[i].localRotation = Quaternion.Euler(0, 0, (x > 0 ? 90f : -90f) * fly); // колесо ложится плашмя
                c.Spin[i].localRotation = Quaternion.Euler(c.SpinA * Mathf.Rad2Deg * (1 - fly), 0, 0);
            }
            float tb = c.Brake > 0 ? 30 : 4;
            if (Mathf.Abs(c.Tail.GetVector("_EmissiveColor").x - tb) > 0.5f) c.Tail.SetVector("_EmissiveColor", (Vector4)(new Color(1f, 0.12f, 0.12f).linear * tb)); // стоп-сигналы
            bool jetsOn = fly > 0.5f;
            foreach (var j in c.Jets) if (j.activeSelf != jetsOn) j.SetActive(jetsOn);
        }

        // ---------- Трафик ----------
        void PickNext(Car c)
        {
            int[] opts = { c.Dir, (c.Dir + 1) & 3, (c.Dir + 3) & 3 };
            var ok = new List<int>();
            for (int k = 0; k < 3; k++)
            {
                var f = DirV(opts[k]);
                int na = c.A + (int)f.x, nb = c.B + (int)f.z;
                if (na >= 0 && na <= NB && nb >= 0 && nb <= NB) { ok.Add(opts[k]); if (k == 0) ok.Add(opts[k]); }
            }
            c.Dir = ok.Count > 0 ? ok[Random.Range(0, ok.Count)] : (c.Dir + 2) & 3;
            var d = DirV(c.Dir);
            c.A += (int)d.x; c.B += (int)d.z;
            c.Target = LanePoint(c.A, c.B, c.Dir);
        }
        void TrafficUpdate(Car c, int idx, float dt)
        {
            Vector3 tg = c.Target; tg.y = c.P.y;
            Vector3 d = tg - c.P;
            float l = d.magnitude;
            if (l < 2.5f) { PickNext(c); return; }
            d /= l;
            c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * 143);
            Vector3 f = Quaternion.Euler(0, c.Yaw, 0) * Vector3.forward;
            bool blocked = false;
            System.Func<Vector3, bool> ahead = q => { var r = q - c.P; if (Mathf.Abs(r.y) > 1.6f) return false; /* соседние воздушные полосы (2,2 м выше/ниже) не мешают */ r.y = 0; float fw = Vector3.Dot(r, f); return fw > 0.5f && fw < 12 && (r - f * fw).magnitude < 1.7f; };
            if (ahead(Player.I.transform.position)) blocked = true;
            for (int i = 0; i < All.Count && !blocked; i++) if (i != idx && ahead(All[i].P)) blocked = true;
            // взаимная пробка (машины ждут друг друга по кругу): постояв 2,5 с, машина поднимается и проходит над затором
            if (c.PassT > 0) { c.PassT -= dt; blocked = false; }
            else { c.BlockT = blocked ? c.BlockT + dt : 0; if (c.BlockT > 2.5f) { c.BlockT = 0; c.PassT = 3.5f; blocked = false; } }
            float tgt = blocked ? 0 : 13;
            c.Brake = tgt < c.Speed - 0.5f ? 1 : 0;
            c.Speed += (tgt - c.Speed) * Mathf.Min(1, dt * 3);
            c.P += f * (c.Speed * dt);
            c.Vel = f * c.Speed;
            c.P.y += (c.Alt + (c.PassT > 0 ? 3f : 0) + Mathf.Sin(Time.time * 1.3f + idx) * 0.25f - c.P.y) * Mathf.Min(1, dt * 1.5f);
        }

        // Гравиполе сминает машины в радиусе.
        public void CrushNear(Vector3 p, float r)
        {
            foreach (var c in All)
            {
                if (c.Crushed || c.Van || c.Bike || c == Driving || Vector3.Distance(c.P + Vector3.up * 0.7f, p) > r) continue;
                c.Crushed = true; c.Traffic = false; c.Speed = 0; c.Vel = Vector3.zero;
                Fx.I.Sparks(c.P + Vector3.up * 0.8f, Vector3.up, 24);
                Sfx.I.At(Sfx.I.punch, c.P, 1, 0.6f);
                if (c.Engine) c.Engine.Stop();
            }
        }

        // ---------- Машина игрока: на земле едет, пробел — вверх, Ctrl/C — вниз, Shift — тормоз и занос ----------
        float GroundAt(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var h, 60, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return h.point.y;
            return 0;
        }
        bool Blocked(Car c, Vector3 p)
        {
            var half = new Vector3(c.Half, 0.6f, c.Len / 2);
            return Physics.CheckBox(p + Vector3.up * 0.9f, half, Quaternion.Euler(0, c.Yaw, 0), Enemy.WorldMask, QueryTriggerInteraction.Ignore);
        }
        public void Enter(Car c)
        {
            Driving = c; c.Traffic = false; c.Speed = 0; c.Vel = Vector3.zero;
            c.T.GetComponent<BoxCollider>().enabled = false;
            if (c.Engine == null) c.Engine = Sfx.I.Loop(Sfx.I.engine, c.T, 0.5f, 6);
            Sfx.I.Play(Sfx.I.ui, 0.8f, 0.6f);
        }
        public bool CanExit => Driving != null && Driving.P.y <= GroundAt(Driving.P) + 0.6f;
        public Vector3 Exit()
        {
            var c = Driving;
            Vector3 side = Quaternion.Euler(0, c.Yaw, 0) * Vector3.right;
            Vector3 o = c.P + side * 2.2f;
            if (Physics.CheckCapsule(o + Vector3.up * 0.5f, o + Vector3.up * 1.6f, 0.4f, Enemy.WorldMask)) o = c.P - side * 2.2f;
            if (Physics.CheckCapsule(o + Vector3.up * 0.5f, o + Vector3.up * 1.6f, 0.4f, Enemy.WorldMask)) o = c.P + Vector3.up * 2;
            c.Speed = 0; c.Vel = Vector3.zero; c.Steer = 0; c.Brake = 0;
            c.T.GetComponent<BoxCollider>().enabled = true;
            Driving = null;
            return o;
        }
        public Car Near(Vector3 p)
        {
            foreach (var c in All)
                if (!c.Crushed && new Vector2(c.P.x - p.x, c.P.z - p.z).magnitude < 3.3f && Mathf.Abs(p.y - c.P.y) < 2) return c;
            return null;
        }
        void Drive(Car c, float dt)
        {
            var kb = Keyboard.current;
            bool inp = kb != null && Player.I.Locked;
            Vector2 mv = inp ? Keys.Move() : Vector2.zero; if (inp && Gamepad.current != null) mv.y += Gamepad.current.rightTrigger.ReadValue() - Gamepad.current.leftTrigger.ReadValue(); // на геймпаде — газ и тормоз курками
            mv += Player.I.ForceMove;
            float thr = Mathf.Clamp(mv.y, -1, 1);
            float st = mv.x;
            if (inp) { float sp = Mathf.Min(1, Mathf.Abs(c.Speed) / 40); Rumble.Engine(0.03f + sp * (c.Bike ? 0.08f : 0.12f), sp * 0.08f); } // гул двигателя в руках
            float up = inp && !c.Bike ? (Keys.Held(Act.Jump) ? 1 : 0) - (Keys.Held(Act.Crouch) ? 1 : 0) : Player.I.ForceUp;
            bool hb = inp && Keys.Held(Act.Sprint);
            float gnd = GroundAt(c.P);
            bool air = c.P.y > gnd + 0.25f;
            Vector3 f = Quaternion.Euler(0, c.Yaw, 0) * Vector3.forward, rg = new Vector3(f.z, 0, -f.x);
            float fs = Vector3.Dot(c.Vel, f), ls = Vector3.Dot(c.Vel, rg), vy = c.Vel.y;
            fs += thr * (c.Bike ? 24 : c.Van ? 10 : 15) * (fs * thr < 0 ? 1.8f : 1) * dt;
            fs -= fs * (hb ? 2.2f : 0.35f) * dt;
            fs = Mathf.Clamp(fs, -9, c.Bike ? 44 : c.Van ? 24 : (air ? 38 : 31));
            ls -= ls * Mathf.Min(1, (hb ? (c.Bike ? 0.8f : 1.2f) : air ? 3.0f : (c.Bike ? 8f : 6.5f)) * dt);
            c.Brake = (hb || fs * thr < -0.5f) ? 1 : 0;
            c.Steer += (st - c.Steer) * Mathf.Min(1, dt * 5);
            float turn = air ? (Mathf.Abs(fs) > 2 ? Mathf.Clamp(fs / 7, -1, 1) : 0.6f) : Mathf.Clamp(fs / 7, -1, 1);
            c.Yaw += c.Steer * dt * (c.Bike ? 2.8f : 2.1f) * turn / (1 + Mathf.Abs(fs) * 0.02f) * Mathf.Rad2Deg;
            if (c.Bike) vy -= 20 * dt; else vy += (up * 9 - vy) * Mathf.Min(1, dt * 3);
            if (c.P.y > 150 && vy > 0) vy = 0;
            if (!air && vy < 0) vy = 0;
            c.Vel = f * fs + rg * ls + Vector3.up * vy; c.Speed = fs; c.SpinA += fs * dt * 3;
            if (!air && Mathf.Abs(ls) > 3 && Mathf.Abs(fs) > 5 && Random.value < 0.5f) Fx.I.Sparks(c.P - f * 1.5f + Vector3.up * 0.1f, Vector3.up, 1);
            // столкновения: по горизонтали и по вертикали отдельно
            Vector3 np = c.P + new Vector3(c.Vel.x, 0, c.Vel.z) * dt;
            if (Blocked(c, np))
            {
                float sp = new Vector2(c.Vel.x, c.Vel.z).magnitude;
                if (sp > 6)
                {
                    Sfx.I.At(Sfx.I.punch, np, Mathf.Clamp01(sp / 20), 0.8f); Player.I.Shake(0.25f); Fx.I.Sparks(np + Vector3.up * 0.6f, -f, 10);
                    if (sp > 16) Player.I.Hurt((sp - 16) * 1.5f, np + f * 2);
                }
                c.Vel = new Vector3(-c.Vel.x * 0.3f, c.Vel.y, -c.Vel.z * 0.3f);
            }
            else c.P = np;
            float ny = c.P.y + c.Vel.y * dt;
            gnd = GroundAt(c.P);
            if (ny <= gnd)
            {
                if (c.Vel.y < -7) { Sfx.I.At(Sfx.I.punch, c.P, 0.8f, 0.7f); Player.I.Shake(0.3f); Fx.I.Sparks(c.P + Vector3.up * 0.3f, Vector3.up, 10); }
                c.P.y = gnd; c.Vel.y = 0;
            }
            else
            {
                var tq = c.P; tq.y = ny;
                if (c.Vel.y > 0 && Blocked(c, tq)) c.Vel.y = 0; else c.P.y = ny;
            }
            // сбить врага
            if (Mathf.Abs(c.Speed) > 6 && c.P.y < 1.2f)
                foreach (var e in Enemy.All)
                    if (!e.Dead && !e.Fly && e.T != EType.Turret && !e.IsMolokh && new Vector2(e.transform.position.x - c.P.x, e.transform.position.z - c.P.z).magnitude < 2.0f)
                    { e.Damage(Mathf.Abs(c.Speed) * 6, false, e.Center, f); c.Vel *= 0.7f; Sfx.I.At(Sfx.I.punch, e.Center, 1, 1.1f); }
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (o != c && Mathf.Abs(o.P.y - c.P.y) < 1.8f && new Vector2(o.P.x - c.P.x, o.P.z - c.P.z).magnitude < 2.6f)
                { var push = new Vector3(c.P.x - o.P.x, 0, c.P.z - o.P.z).normalized; c.P += push * 0.15f; c.Vel *= 0.9f; }
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = 0; i < All.Count; i++)
            {
                var c = All[i];
                if (c.Crushed)
                {
                    if (c.P.y > 0) { c.Vel.y -= 20 * dt; c.P.y = Mathf.Max(0, c.P.y + c.Vel.y * dt); if (c.P.y <= 0 && c.Vel.y < -6) { Fx.I.Sparks(c.P + Vector3.up * 0.4f, Vector3.up, 20); Sfx.I.At(Sfx.I.punch, c.P, 1, 0.5f); c.Vel.y = 0; } }
                }
                else if (c == Driving) { if (!Menu.Paused) Drive(c, Mathf.Min(Rt.Dt, 0.05f)); }
                else if (c.Traffic && !Cut.Playing) TrafficUpdate(c, i, dt);
                Apply(c);
                if (c.Engine != null && c != Driving && !c.Traffic) { c.Engine.Stop(); Destroy(c.Engine.gameObject); c.Engine = null; }
            }
            if (Driving != null && Driving.Engine != null)
            {
                Driving.Engine.pitch = (0.55f + Mathf.Abs(Driving.Speed) / 28f) * (Driving.P.y > 0.5f ? 1.25f : 1f) * (Driving.Bike ? 1.5f : 1f);
                Driving.Engine.volume = 0.35f + Mathf.Abs(Driving.Speed) / 60f;
            }
            poolT -= Rt.Dt;
            if (poolT <= 0) { poolT = 0.3f; Pools(); }
            if (Driving != null)
            {
                myHead.enabled = true;
                myHead.transform.position = Driving.T.TransformPoint(new Vector3(0, 0.8f, Driving.Len / 2 + 0.2f));
                myHead.transform.rotation = Driving.T.rotation * Quaternion.Euler(8, 0, 0);
            }
            else myHead.enabled = false;
            for (int i = 0; i < heads.Count; i++) if (heads[i].enabled && hcar[i] != null)
                {
                    var c = hcar[i];
                    heads[i].transform.position = c.T.TransformPoint(new Vector3(0, 0.8f, c.Len / 2 + 0.2f));
                    heads[i].transform.rotation = c.T.rotation * Quaternion.Euler(c.P.y > 2 ? 20 : 8, 0, 0);
                }
        }
        readonly Car[] hcar = new Car[12];
        readonly List<Car> hums = new List<Car>();
        // Ближайшим машинам — свет фар и звук антиграва.
        void Pools()
        {
            Vector3 cp = Player.I.Cam.transform.position;
            var near = new List<Car>();
            foreach (var c in All) if (c.Traffic && !c.Crushed && (c.P - cp).sqrMagnitude < 160 * 160) near.Add(c);
            near.Sort((a, b) => (a.P - cp).sqrMagnitude.CompareTo((b.P - cp).sqrMagnitude));
            for (int i = 0; i < heads.Count; i++) { bool on = i < near.Count; heads[i].enabled = on; hcar[i] = on ? near[i] : null; }
            // звук: шесть ближайших машин гудят антигравом
            for (int i = hums.Count - 1; i >= 0; i--)
                if (near.IndexOf(hums[i]) < 0 || near.IndexOf(hums[i]) >= 6) { if (hums[i].Engine) { Destroy(hums[i].Engine.gameObject); hums[i].Engine = null; } hums.RemoveAt(i); }
            for (int i = 0; i < Mathf.Min(6, near.Count); i++)
                if (near[i].Engine == null) { near[i].Engine = Sfx.I.Loop(Sfx.I.hover, near[i].T, 0.5f, 6); near[i].Engine.pitch = Random.Range(0.85f, 1.15f); hums.Add(near[i]); }
        }
    }
}
