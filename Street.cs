using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Живые улицы: уличные музыканты, патрули «Гелиоса» (не трогают, пока нет розыска),
    // перестрелки банд между собой, люки с паром.
    public class Street : MonoBehaviour
    {
        public static Street I;
        Spawner sp;
        readonly List<Vector3> manholes = new List<Vector3>();
        public readonly List<ParticleSystem> steam = new List<ParticleSystem>();
        float steamT, warT = 60, patrolT;
        public const int GPatrol = 97, GWarA = 80, GWarB = 81;
        public bool WarOn;
        Vector3 warAt;

        public void Setup(Spawner s)
        {
            I = this; sp = s;
            Musicians();
            Manholes();
            SpawnPatrols();
        }

        // ---------- Музыканты ----------
        void Musicians()
        {
            var spots = new[] { (new Vector3(309.6f, 0.12f, 285), 270f), (new Vector3(249.6f, 0.12f, 304), 270f), (new Vector3(350.6f, 0.12f, 251.5f), 90f) };
            var guitarM = Mats.Plain(new Color32(96, 46, 22, 255), 0.75f, 0); var neck = Mats.Plain(new Color32(40, 28, 20, 255), 0.5f, 0);
            foreach (var (pos, yaw) in spots)
            {
                var m = People.I.Make("Музыкант", Random.Range(Body.CivShort, Body.CivHood + 1), new Color32(255, 220, 60, 255), People.Jacket(), People.Pants(), pos, yaw, false);
                m.FixedYaw = true;
                var g = new GameObject("Guitar").transform; g.SetParent(m.Body.Torso, false); g.localPosition = new Vector3(0.02f, 0.2f, 0.19f); g.localRotation = Quaternion.Euler(0, 0, 32);
                Body.Part(g, guitarM, new Vector3(0.06f, -0.04f, 0), new Vector3(0.34f, 0.3f, 0.09f), PrimitiveType.Sphere);
                Body.Part(g, guitarM, new Vector3(-0.08f, 0.04f, 0), new Vector3(0.26f, 0.24f, 0.09f), PrimitiveType.Sphere);
                Body.Part(g, Mats.Rubber, new Vector3(0, 0, 0.046f), new Vector3(0.08f, 0.08f, 0.005f), PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                Body.Part(g, neck, new Vector3(-0.42f, 0.0f, 0.01f), new Vector3(0.5f, 0.05f, 0.03f));
                Body.Part(g, neck, new Vector3(-0.7f, 0.0f, 0.01f), new Vector3(0.1f, 0.07f, 0.03f));
                // футляр с монетами у ног
                var cs = Body.Part(m.transform, Mats.Plain(new Color32(30, 30, 34, 255), 0.4f, 0), new Vector3(0.5f, 0.05f, 0.7f), new Vector3(0.36f, 0.08f, 0.9f));
                cs.localRotation = Quaternion.Euler(0, 20, 0);
                Body.Part(m.transform, Mats.Plain(new Color32(200, 170, 80, 255), 0.9f, 1), new Vector3(0.5f, 0.1f, 0.7f), new Vector3(0.2f, 0.02f, 0.3f));
                float ph = Random.Range(0, 3f);
                m.PoseHook = (b, t) =>
                {
                    // левая рука держит гриф, правая бьёт по струнам у корпуса
                    b.ShL.localRotation = Quaternion.Euler(-50, 0, -30); b.ElL.localRotation = Quaternion.Euler(-70, 0, 0);
                    b.ShR.localRotation = Quaternion.Euler(-22 + Mathf.Sin(t * 13 + ph) * 6, 0, 12); b.ElR.localRotation = Quaternion.Euler(-78, 0, 0);
                    // гитара ставится по рукам: корпус под правой кистью, гриф проходит через левую
                    Vector3 lh = b.ElL.TransformPoint(0, -0.29f, 0), rh = b.ElR.TransformPoint(0, -0.29f, 0), fw = b.Torso.forward;
                    Vector3 ax = (rh - lh).normalized; // локальная ось X гитары: от грифа к корпусу
                    Vector3 z = (fw - Vector3.Dot(fw, ax) * ax).normalized, y = Vector3.Cross(z, ax);
                    g.rotation = Quaternion.LookRotation(z, y);
                    g.position = rh - ax * 0.04f - fw * 0.05f;
                    b.Head.localRotation = Quaternion.Euler(10 + Mathf.Sin(t * 2.6f) * 4, -15, Mathf.Sin(t * 1.3f) * 6); // покачивает головой в такт
                };
                var s = Sfx.I.Loop(Sfx.I.busker, m.transform, 0.6f, 2.5f); s.maxDistance = 45;
            }
        }

        // ---------- Люки с паром ----------
        void Manholes()
        {
            var lid = Mats.Plain(new Color32(30, 30, 32, 255), 0.75f, 0.9f);
            var root = new GameObject("Manholes").transform; root.SetParent(transform, false);
            for (int k = 0; k < 70; k++)
            {
                int line = Random.Range(0, City.NB + 1); float a = Random.Range(10f, 590f);
                Vector3 p = Random.value < 0.5f ? new Vector3(line * City.PITCH + Random.Range(-2.5f, 2.5f), 0, a) : new Vector3(a, 0, line * City.PITCH + Random.Range(-2.5f, 2.5f));
                manholes.Add(p);
                var t = Body.Part(root, lid, new Vector3(p.x, 0.012f, p.z), new Vector3(0.9f, 0.012f, 0.9f), PrimitiveType.Cylinder);
                t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (int g = -2; g <= 2; g++) Body.Part(root, Mats.Rubber, new Vector3(p.x + g * 0.14f, 0.026f, p.z), new Vector3(0.05f, 0.004f, 0.6f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < 10; i++)
            {
                var go = new GameObject("Steam"); go.transform.SetParent(transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startColor = new Color(0.85f, 0.85f, 0.9f, 0.35f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var em = ps.emission; em.rateOverTime = 14;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.35f; sh.rotation = new Vector3(-90, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 3.2f));
                Mats.Puffs(ps, 3f);
                var vo = ps.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.World; vo.x = new ParticleSystem.MinMaxCurve(0.4f); vo.y = new ParticleSystem.MinMaxCurve(0.3f); vo.z = new ParticleSystem.MinMaxCurve(0.2f);
                var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mats.Steam; r.shadowCastingMode = ShadowCastingMode.Off;
                steam.Add(ps);
            }
        }
        public Vector3 NearestManhole(Vector3 c) { Vector3 b = c; float bd = 1e9f; foreach (var m in manholes) { float d = (m - c).sqrMagnitude; if (d < bd) { bd = d; b = m; } } return b; }
        void SteamUpdate()
        {
            Vector3 c = Player.I.Cam.transform.position;
            var idx = new List<int>();
            for (int i = 0; i < manholes.Count; i++) if ((manholes[i] - c).sqrMagnitude < 90 * 90) idx.Add(i);
            idx.Sort((a, b) => (manholes[a] - c).sqrMagnitude.CompareTo((manholes[b] - c).sqrMagnitude));
            for (int k = 0; k < steam.Count; k++)
            {
                if (k < idx.Count)
                {
                    var p = manholes[idx[k]] + Vector3.up * 0.05f;
                    if ((steam[k].transform.position - p).sqrMagnitude > 0.01f) { steam[k].Clear(); steam[k].transform.position = p; }
                    if (!steam[k].isPlaying) steam[k].Play();
                }
                else if (steam[k].isPlaying) steam[k].Stop();
            }
        }

        // ---------- Патрули «Гелиоса» ----------
        // Пара охранников обходит квартал по углам тротуара. Без розыска не трогают игрока.
        void SpawnPatrols()
        {
            for (int n = 0; n < 4; n++)
            {
                int i = 0, j = 0;
                for (int t = 0; t < 40; t++) { i = Random.Range(0, City.NB); j = Random.Range(0, City.NB); if (City.blockKind(i, j) == 0) break; }
                var route = new Vector3[4];
                for (int c = 0; c < 4; c++) route[c] = new Vector3((c == 0 || c == 3) ? i * City.PITCH + 9.5f : i * City.PITCH + 50.5f, 0, c < 2 ? j * City.PITCH + 9.5f : j * City.PITCH + 50.5f);
                int start = Random.Range(0, 4);
                for (int m = 0; m < 2; m++)
                {
                    var e = sp.Sp(EType.Guard, route[start].x + m * 1.2f, route[start].z + m * 0.8f, GPatrol);
                    e.Name = "Патруль «Гелиоса»"; e.IsPatrol = true; e.Route = route; e.RouteI = (start + 1) % 4;
                }
            }
        }

        // ---------- Перестрелка банд ----------
        // Время от времени две банды сходятся на перекрёстке недалеко от игрока и стреляют друг в друга.
        void StartWar()
        {
            Vector3 pp = Player.I.transform.position;
            for (int t = 0; t < 30; t++)
            {
                int i = Random.Range(1, City.NB), j = Random.Range(1, City.NB);
                Vector3 c = new Vector3(i * City.PITCH, 0, j * City.PITCH);
                float d = Vector3.Distance(c, pp);
                if (d < 50 || d > 110) continue;
                warAt = c; WarOn = true;
                Vector3 ax = Random.value < 0.5f ? Vector3.right : Vector3.forward;
                for (int side = -1; side <= 1; side += 2)
                {
                    int g = side < 0 ? GWarA : GWarB;
                    Vector3 b = c + ax * side * 13;
                    for (int k = 0; k < 4; k++)
                    {
                        var e = sp.Sp(k == 3 ? EType.Gunner : EType.Thug, b.x + Random.Range(-3f, 3f), b.z + Random.Range(-3f, 3f), g);
                        e.RivalGroup = side < 0 ? GWarB : GWarA;
                    }
                }
                Hud.I.Note("Где-то рядом перестрелка банд");
                return;
            }
        }
        void WarUpdate()
        {
            bool a = false, b = false;
            foreach (var e in Enemy.All) { if (e.Dead) continue; if (e.Group == GWarA) a = true; if (e.Group == GWarB) b = true; }
            if (a && b) return;
            foreach (var e in Enemy.All) if (e.Group == GWarA || e.Group == GWarB) e.RivalGroup = 0; // одна банда победила — остальные успокаиваются
            if ((Player.I.transform.position - warAt).sqrMagnitude > 150 * 150 || !(a || b))
            {
                for (int k = Enemy.All.Count - 1; k >= 0; k--) { var e = Enemy.All[k]; if (e.Group == GWarA || e.Group == GWarB) Destroy(e.gameObject); }
                WarOn = false; warT = Random.Range(120f, 240f);
            }
        }

        void Update()
        {
            if (Menu.Paused || Cut.Playing || Player.I == null) return;
            float dt = Time.deltaTime;
            steamT -= dt; if (steamT <= 0) { steamT = 0.5f; SteamUpdate(); }
            if (WarOn) WarUpdate();
            else { warT -= dt; if (warT <= 0) { warT = 30; StartWar(); } }
            // перебитые патрули через три минуты появляются снова
            bool any = false; foreach (var e in Enemy.All) if (e.Group == GPatrol && !e.Dead) { any = true; break; }
            if (!any) { patrolT += dt; if (patrolT > 180) { patrolT = 0; for (int k = Enemy.All.Count - 1; k >= 0; k--) if (Enemy.All[k].Group == GPatrol) Destroy(Enemy.All[k].gameObject); SpawnPatrols(); } }
        }
        public void TestWar(Vector3 at) { warT = 999; foreach (var e in Enemy.All) if (e.Group == GWarA || e.Group == GWarB) Destroy(e.gameObject); WarOn = false; Vector3 keep = Player.I.transform.position; StartWarAt(at); }
        void StartWarAt(Vector3 c)
        {
            warAt = c; WarOn = true;
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 4; k++)
                {
                    var e = sp.Sp(k == 3 ? EType.Gunner : EType.Thug, c.x + side * 11 + Random.Range(-2f, 2f), c.z + Random.Range(-3f, 3f), side < 0 ? GWarA : GWarB);
                    e.RivalGroup = side < 0 ? GWarB : GWarA;
                }
        }
    }
}
