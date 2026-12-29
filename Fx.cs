using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Эффекты боя: трассеры, искры, кровь, лужи крови, следы пуль, вспышки выстрелов врагов, подбираемые патроны.
    public class Fx : MonoBehaviour
    {
        public static Fx I;
        ParticleSystem sparks, blood;
        struct Tr { public LineRenderer lr; public float t, life; }
        readonly List<Tr> tracers = new List<Tr>();
        readonly Stack<LineRenderer> trPool = new Stack<LineRenderer>();
        readonly Queue<GameObject> marks = new Queue<GameObject>();
        readonly List<Light> flashes = new List<Light>();
        readonly float[] flashT = new float[8];
        struct Pool { public Transform t; public float grow, size; }
        readonly List<Pool> pools = new List<Pool>();
        public struct Pick { public GameObject go; public int weapon, amount; }
        public readonly List<Pick> Picks = new List<Pick>();

        // ---------- Ракетные удары: метка на земле, затем ракета и взрыв ----------
        class Strike { public Vector3 p, from; public float t, t0; public bool mine; public Transform marker, missile; }
        readonly List<Strike> strikes = new List<Strike>();
        ParticleSystem wsmoke;
        public ParticleSystem fire, smoke;
        Light boomLight; float boomT;
        // mine — ракета игрока: летит по дуге из пусковой (from); иначе — удар врага с неба по метке.
        public void AddStrike(Vector3 p, float delay, bool mine, Vector3 from = default)
        {
            var s = new Strike { p = new Vector3(p.x, Mathf.Max(0.2f, p.y), p.z), from = from, t = delay, t0 = delay, mine = mine };
            var m = Mats.UnlitAdd(mine ? new Color32(255, 150, 60, 255) : new Color32(255, 30, 30, 255), 4);
            s.marker = new GameObject("Strike").transform; s.marker.SetParent(transform, false);
            s.marker.position = new Vector3(p.x, 0.03f, p.z);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI * 2 / 16;
                var q = Body.Part(s.marker, m, new Vector3(Mathf.Cos(a) * 4.2f, 0, Mathf.Sin(a) * 4.2f), new Vector3(0.55f, 0.02f, 0.25f));
                q.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                q.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Body.Part(s.marker, m, Vector3.zero, new Vector3(0.6f, 0.02f, 0.6f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            s.missile = Body.Part(transform, Mats.UnlitAdd(new Color32(255, 210, 120, 255), 30), Vector3.zero, new Vector3(0.18f, 0.18f, 0.7f));
            s.missile.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            s.missile.gameObject.SetActive(false);
            strikes.Add(s);
            if (!mine) Sfx.I.At(Sfx.I.whistle, s.p + Vector3.up * 25, 0.5f, Random.Range(0.9f, 1.1f), 20);
        }
        // Съёмка трейлера: убрать кровь, патроны и дым прошлого плана.
        public void ClearGround()
        {
            foreach (var mr in GetComponentsInChildren<MeshRenderer>()) if (mr.sharedMaterial == Mats.BloodPool) Destroy(mr.gameObject);
            pools.Clear();
            foreach (var p in Picks) if (p.go) Destroy(p.go);
            Picks.Clear();
            sparks.Clear(); blood.Clear(); fire.Clear(); smoke.Clear();
        }
        public void ClearStrikes()
        {
            foreach (var s in strikes) { Destroy(s.marker.gameObject); Destroy(s.missile.gameObject); }
            strikes.Clear();
        }
        Vector3 Arc(Strike s, float u) => Vector3.Lerp(s.from, s.p, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.5f;
        void UpdateStrikes(float dt)
        {
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                var s = strikes[i];
                s.t -= dt;
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 18);
                s.marker.localScale = new Vector3(pulse, 1, pulse);
                if (s.mine)
                {
                    float u = 1 - s.t / s.t0;
                    Vector3 a = Arc(s, Mathf.Clamp01(u)), b = Arc(s, Mathf.Clamp01(u + 0.02f));
                    s.missile.gameObject.SetActive(true);
                    s.missile.position = a; if ((b - a).sqrMagnitude > 1e-6f) s.missile.rotation = Quaternion.LookRotation(b - a);
                    if (u > 0.2f && Random.value < 0.3f) Smoke(a, 1); // след не застилает экран у пусковой
                }
                else if (s.t < 0.35f) // ракета на подлёте сверху
                {
                    s.missile.gameObject.SetActive(true);
                    s.missile.position = s.p + Vector3.up * s.t * 40;
                    s.missile.rotation = Quaternion.LookRotation(Vector3.down);
                    Smoke(s.missile.position, 1);
                }
                if (s.t <= 0)
                {
                    Destroy(s.marker.gameObject); Destroy(s.missile.gameObject);
                    strikes.RemoveAt(i);
                    Explode(s.p, 4.5f, s.mine ? 130 : 70, !s.mine, s.mine);
                }
            }
        }
        void Smoke(Vector3 p, int n)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < n; k++) { ep.position = p; ep.velocity = Random.insideUnitSphere * 0.4f + Vector3.up * 0.5f; smoke.Emit(ep, 1); }
        }
        // Взрыв: огонь, дым, вспышка, урон. byPlayer — урон по врагам; иначе бьёт только по игроку.
        public void Explode(Vector3 p, float r, float dmg, bool hurtsPlayer, bool byPlayer, bool noise = true)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < 40; k++) { ep.position = p + Random.insideUnitSphere * 0.5f; ep.velocity = Random.insideUnitSphere * 7 + Vector3.up * 3; fire.Emit(ep, 1); }
            for (int k = 0; k < 18; k++) { ep.position = p + Random.insideUnitSphere * 1.2f; ep.velocity = Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f; smoke.Emit(ep, 1); }
            Sparks(p, Vector3.up, 30);
            Sfx.I.At(Sfx.I.boom, p, r < 1 ? 0.8f : 1, Random.Range(0.85f, 1.1f), 10);
            boomLight.transform.position = p + Vector3.up; boomLight.enabled = true; boomT = 0.25f;
            Mark(new Vector3(p.x, 0.01f, p.z), Vector3.up);
            var pl = Player.I;
            float dp = Vector3.Distance(pl.transform.position + Vector3.up, p);
            if (dp < 30) pl.Shake(Mathf.Clamp01(0.5f - dp / 60));
            if (byPlayer)
                foreach (var e in Enemy.All)
                {
                    if (e.Dead) continue;
                    float d = Vector3.Distance(e.Center, p);
                    if (d < r) e.Damage(dmg * (1 - d / r * 0.7f), false, e.Center, (e.Center - p).normalized);
                }
            // ракеты Молоха в «Корпорате» убивают и людей вокруг разрыва
            if (byPlayer && Corp.On)
                foreach (var c in People.I.All)
                    if (People.I.Killable(c) && Vector3.Distance(c.transform.position + Vector3.up, p) < r) c.Kill((c.transform.position - p).normalized, c.transform.position + Vector3.up);
            if (hurtsPlayer && dp < r * 0.7f + 1) pl.Hurt(35, p);
            if (noise) Enemy.Noise(p, 45); // шум взрыва поднимает тревогу (в трейлере — без него)
        }

        public void Setup()
        {
            I = this;
            sparks = MakePs("Sparks", Mats.Spark, 2f, 7f, 0.015f, 0.035f, 0.15f, 0.45f, 1.5f, true);
            blood = MakePs("Blood", Mats.Blood, 1f, 3.5f, 0.02f, 0.06f, 0.25f, 0.6f, 2.2f, false);
            fire = MakePs("Fire", Mats.FirePuff, 0, 0, 0.3f, 0.7f, 0.12f, 0.35f, -0.2f, false); Mats.Puffs(fire, 1.3f);
            smoke = MakePs("Smoke", Mats.Smoke, 0, 0, 0.4f, 1.1f, 1.2f, 2.4f, -0.05f, false);
            Mats.Puffs(smoke, 2.2f);
            wsmoke = MakePs("WreckSmoke", Mats.Smoke, 0, 0, 0.5f, 0.9f, 3f, 5f, -0.02f, false); Mats.Puffs(wsmoke, 3.5f);
            boomLight = Atmos.MakeLight(transform, LightType.Point, new Color(1f, 0.6f, 0.3f), 1000, 18);
            boomLight.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0.3f;
            boomLight.enabled = false;
            for (int i = 0; i < flashT.Length; i++)
            {
                var l = Atmos.MakeLight(transform, LightType.Point, new Color(1f, 0.75f, 0.45f), 450, 7);
                l.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0.4f;
                l.enabled = false;
                flashes.Add(l);
            }
        }
        ParticleSystem MakePs(string name, Material m, float v0, float v1, float s0, float s1, float l0, float l1, float grav, bool stretch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(l0, l1);
            main.startSpeed = new ParticleSystem.MinMaxCurve(v0, v1);
            main.startSize = new ParticleSystem.MinMaxCurve(s0, s1);
            main.gravityModifier = grav;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // иначе вне кадра частицы замирают и дым «висит»
            var em = ps.emission; em.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1; }
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }
        static void Emit(ParticleSystem ps, Vector3 p, Vector3 n, int count, float spread, float v0, float v1)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p;
                ep.velocity = (n + Random.insideUnitSphere * spread).normalized * Random.Range(v0, v1);
                ps.Emit(ep, 1);
            }
        }
        public void Sparks(Vector3 p, Vector3 n, int count = 18) { Emit(sparks, p + n * 0.02f, n, count, 0.8f, 2, 7); }
        public void Blood(Vector3 p, Vector3 dir, int count = 14) { Emit(blood, p, dir, count, 0.6f, 1, 3.5f); }

        public void Tracer(Vector3 a, Vector3 b, Material m, float width = 0.012f, float life = 0.06f)
        {
            var lr = trPool.Count > 0 ? trPool.Pop() : NewLine();
            lr.gameObject.SetActive(true);
            lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.startWidth = width; lr.endWidth = width * 0.5f;
            lr.sharedMaterial = m;
            tracers.Add(new Tr { lr = lr, t = life, life = life });
        }
        LineRenderer NewLine()
        {
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            return lr;
        }
        public void MuzzleFlash(Vector3 p)
        {
            for (int i = 0; i < flashT.Length; i++)
                if (flashT[i] <= 0) { flashT[i] = 0.05f; flashes[i].transform.position = p; flashes[i].enabled = true; return; }
        }
        // След от пули: тёмная выбоина на стене.
        public void Mark(Vector3 p, Vector3 n)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = p + n * 0.004f;
            go.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0, 0, Random.Range(0, 360));
            go.transform.localScale = Vector3.one * Random.Range(0.06f, 0.1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Rubber; mr.shadowCastingMode = ShadowCastingMode.Off;
            marks.Enqueue(go);
            if (marks.Count > 80) Destroy(marks.Dequeue());
        }
        // Лужа крови под телом: медленно растёт.
        public void BloodPool(Vector3 p, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(p.x, 0.012f + Random.Range(0, 0.004f), p.z);
            go.transform.localScale = new Vector3(0.01f, 0.002f, 0.01f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.BloodPool; mr.shadowCastingMode = ShadowCastingMode.Off;
            pools.Add(new Pool { t = go.transform, grow = 0, size = size });
        }
        public void DropAmmo(Vector3 p, int weapon, int amount)
        {
            var go = GameObject.CreatePrimitive(weapon == 9 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(p.x, 0.25f, p.z);
            go.transform.localScale = weapon == 9 ? Vector3.one * 0.22f : new Vector3(0.28f, 0.16f, 0.18f);
            go.GetComponent<MeshRenderer>().sharedMaterial = weapon == 9 ? Mats.Neon(new Color32(255, 60, 60, 255), 8) : Mats.Pickup;
            Picks.Add(new Pick { go = go, weapon = weapon, amount = amount });
        }

        // Граната игрока: летит по дуге, отскакивает, через 1,7 с взрывается.
        class Nade { public Transform t; public Vector3 v; public float fuse; }
        readonly List<Nade> nades = new List<Nade>();
        public void Grenade(Vector3 p, Vector3 v)
        {
            var t = Body.Part(transform, Mats.Neon(new Color32(255, 60, 60, 255), 20), Vector3.zero, Vector3.one * 0.16f, PrimitiveType.Sphere);
            t.position = p;
            nades.Add(new Nade { t = t, v = v, fuse = 1.7f });
        }
        void UpdateNades(float dt)
        {
            for (int i = nades.Count - 1; i >= 0; i--)
            {
                var n = nades[i];
                n.v.y -= 19 * dt;
                Vector3 step = n.v * dt;
                if (Physics.SphereCast(n.t.position, 0.08f, step.normalized, out var h, step.magnitude + 0.02f, Enemy.WorldMask | (1 << Enemy.Layer), QueryTriggerInteraction.Ignore))
                {
                    n.t.position = h.point + h.normal * 0.1f;
                    n.v = Vector3.Reflect(n.v, h.normal) * 0.4f;
                }
                else n.t.position += step;
                if (n.t.position.y < 0.08f) { n.t.position = new Vector3(n.t.position.x, 0.08f, n.t.position.z); n.v = new Vector3(n.v.x * 0.6f, Mathf.Abs(n.v.y) * 0.35f, n.v.z * 0.6f); }
                n.fuse -= dt;
                if (n.fuse <= 0) { Vector3 at = n.t.position; Destroy(n.t.gameObject); nades.RemoveAt(i); Explode(at, 7, 130, true, true); }
            }
        }


        // ---------- Горящие обломки подбитой техники ----------
        // Огонь постепенно угасает (≈50 с), вместе с ним редеет дым; потом корпус ещё немного тлеет тонкой струйкой.
        class Burn { public Vector3 p; public float t, k, acc; public Light l; public Transform scorch, follow; }
        readonly List<Burn> burns = new List<Burn>();
        const float BURN = 50, SMOULDER = 25;
        // follow — горящая часть, за которой идёт огонь (корпус Молоха падает навзничь — пламя опускается вместе с ним).
        public void Wreck(Vector3 p, float k, Transform follow = null)
        {
            if (burns.Count >= 6) { var o = burns[0]; if (o.l) Destroy(o.l.gameObject); burns.RemoveAt(0); }
            var b = new Burn { p = p, k = k, follow = follow };
            b.l = Atmos.MakeLight(transform, LightType.Point, new Color(1f, 0.5f, 0.2f), 260 * k, 9);
            b.l.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0.2f;
            b.l.transform.position = p + Vector3.up * 0.6f;
            // обугленное пятно на асфальте
            var sc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(sc.GetComponent<Collider>());
            sc.transform.SetParent(transform, false); sc.transform.position = new Vector3(p.x, 0.011f, p.z);
            sc.transform.localScale = new Vector3(2.6f * k, 0.002f, 2.2f * k);
            var mr = sc.GetComponent<MeshRenderer>(); mr.sharedMaterial = Mats.Plain(new Color32(12, 11, 11, 255), 0.15f, 0); mr.shadowCastingMode = ShadowCastingMode.Off;
            b.scorch = sc.transform;
            burns.Add(b);
        }
        void UpdateBurns(float dt)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = burns.Count - 1; i >= 0; i--)
            {
                var b = burns[i]; b.t += dt;
                if (b.follow != null) { var fp = b.follow.position; b.p = new Vector3(fp.x, Mathf.Max(0.25f, fp.y), fp.z); if (b.l) b.l.transform.position = b.p + Vector3.up * 0.6f; if (b.scorch) b.scorch.position = new Vector3(fp.x, 0.011f, fp.z); }
                float fk = Mathf.Pow(Mathf.Clamp01(1 - b.t / BURN), 1.4f) * b.k;
                float smoke = b.t < BURN ? 0.35f + 0.65f * fk : 0.3f * b.k * Mathf.Clamp01(1 - (b.t - BURN) / SMOULDER);
                if (b.l)
                {
                    b.l.intensity = 260 * fk * (0.75f + 0.25f * Mathf.PerlinNoise(b.t * 6, i)); // пламя мерцает
                    if (fk <= 0.01f) { Destroy(b.l.gameObject); b.l = null; }
                }
                b.acc += dt * (fk * 30 + smoke * 9);
                while (b.acc >= 1)
                {
                    b.acc -= 1;
                    bool f = Random.value < fk * 30 / (fk * 30 + smoke * 9 + 1e-4f);
                    ep.position = b.p + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0, 0.3f), Random.Range(-0.6f, 0.6f)) * b.k;
                    if (f) { ep.velocity = Vector3.up * Random.Range(1f, 2.4f) + Random.insideUnitSphere * 0.4f; fire.Emit(ep, 1); }
                    else { ep.position += Vector3.up * 0.6f; ep.velocity = Vector3.up * Random.Range(1.2f, 2.2f) + new Vector3(0.5f, 0, 0.25f) + Random.insideUnitSphere * 0.3f; wsmoke.Emit(ep, 1); }
                }
                if (b.t > BURN + SMOULDER) burns.RemoveAt(i); // пятно гари остаётся
            }
        }
        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var t = tracers[i]; t.t -= dt; tracers[i] = t;
                if (t.t <= 0) { t.lr.gameObject.SetActive(false); trPool.Push(t.lr); tracers.RemoveAt(i); }
            }
            for (int i = 0; i < flashT.Length; i++) { flashT[i] -= dt; if (flashT[i] <= 0) flashes[i].enabled = false; }
            UpdateStrikes(dt);
            UpdateNades(dt);
            UpdateBurns(dt);
            if (boomT > 0) { boomT -= dt; boomLight.intensity = 1000 * Mathf.Clamp01(boomT / 0.25f); if (boomT <= 0) boomLight.enabled = false; }
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                var p = pools[i];
                p.grow = Mathf.Min(1, p.grow + dt / 6f);
                float s = p.size * Mathf.Sqrt(p.grow);
                p.t.localScale = new Vector3(s, 0.002f, s * 0.8f);
                pools[i] = p;
                if (p.grow >= 1) pools.RemoveAt(i);
            }
            for (int i = 0; i < Picks.Count; i++) Picks[i].go.transform.rotation = Quaternion.Euler(0, Time.time * 90, 0);
        }
    }
}
