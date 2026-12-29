using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Экзокаркас «Атлант» (перенос из game.h): лимит нагрузки вместо перезарядки,
    // удар кулаком, ударная волна, антиграв на 15 с, гравиполе, сокрушение при приземлении; «Хронос».
    public class Exo : MonoBehaviour
    {
        public static Exo I;
        public static readonly Vector3 P_EXO = new Vector3(18.5f, 0, 28);
        public bool Owned, Worn, Over, Flying;
        public int Parts; public readonly int[] Upg = new int[3]; // детали и улучшения: броня, волна, антиграв
        public float FlyMax => 15 + 5 * Upg[2];
        public float E = 100, FlyT = 15, GravCd, ShockCd, PunchCd, PunchAnim, ChronoT, ChronoCd, GlitchT;
        public bool NearCradle;
        AudioSource flySnd;
        Player pl;
        Transform cradleFrame, arms, armL, armR;
        Transform[] fingersL = new Transform[4], fingersR = new Transform[4];
        Material glow, glow2;
        Light cradleLight;
        // эффекты
        Transform ring; float ringT = -1; Vector3 ringP; float ringR;
        Material ringMat, gravMat;
        const int RingSeg = 48;
        static void Fade(Material m, Color c, float nits, float k)
        {
            m.SetColor("_UnlitColor", c * k);
            m.SetVector("_EmissiveColor", (Vector4)(c.linear * nits * k));
        }
        Transform grav; float gravT = -1; Vector3 gravP;
        Light fxLight;
        ParticleSystem gravPs;
        static readonly Color32 NEON_RED = new Color32(255, 60, 60, 255);

        public void Setup(Player p)
        {
            I = this; pl = p;
            glow = Mats.Neon(new Color32(255, 50, 36, 255), 22);
            glow2 = Mats.Neon(new Color32(255, 110, 90, 255), 14);
            cradleFrame = BuildFrame(P_EXO, 90);
            cradleLight = Atmos.MakeLight(transform, LightType.Spot, new Color(1f, 0.85f, 0.75f), 1300, 16);
            cradleLight.transform.position = P_EXO + new Vector3(4, 7.2f, 0);
            cradleLight.transform.rotation = Quaternion.LookRotation(P_EXO + Vector3.up * 2.5f - cradleLight.transform.position);
            cradleLight.spotAngle = 70;
            BuildArms();
            arms.gameObject.SetActive(false);

            // ударная волна — кольцо из сегментов, расходится и гаснет
            ringMat = new Material(Mats.UnlitAdd(new Color32(255, 220, 60, 255), 10));
            ring = new GameObject("Ring").transform; ring.SetParent(transform, false);
            for (int i = 0; i < RingSeg; i++)
            {
                var sgo = Body.Part(ring, ringMat, Vector3.zero, Vector3.one);
                sgo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            ring.gameObject.SetActive(false);
            gravMat = new Material(Mats.UnlitAdd(new Color32(150, 80, 255, 255), 3));
            grav = Body.Part(transform, gravMat, Vector3.zero, Vector3.one, PrimitiveType.Sphere);
            grav.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            grav.gameObject.SetActive(false);
            fxLight = Atmos.MakeLight(transform, LightType.Point, Color.white, 0, 30);
            fxLight.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0.15f;
            fxLight.enabled = false;
            gravPs = MakeGravPs();
        }

        ParticleSystem MakeGravPs()
        {
            var go = new GameObject("GravPs"); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false;
            main.startLifetime = 0.45f; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 2000; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = ps.emission; em.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1;
            r.sharedMaterial = Mats.UnlitAdd(new Color32(170, 90, 255, 255), 14);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ---------- Модель на ложементе (drawExoFrame) ----------
        static Transform C(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz, float rx = 0, float rz = 0)
        {
            var t = Body.Part(p, m, new Vector3(x, y, z), new Vector3(sx, sy, sz));
            if (rx != 0 || rz != 0) t.localRotation = Quaternion.Euler(rx, 0, rz);
            return t;
        }
        Transform BuildFrame(Vector3 p, float yaw)
        {
            var arm = Mats.Plain(new Color32(58, 58, 63, 255), 0.55f, 0.85f);
            var edge = Mats.Plain(new Color32(86, 86, 92, 255), 0.65f, 0.9f);
            var dk = Mats.Plain(new Color32(20, 20, 24, 255), 0.45f, 0.6f);
            var pist = Mats.Plain(new Color32(120, 122, 130, 255), 0.85f, 1f);
            var rail = Mats.Plain(new Color32(44, 42, 40, 255), 0.4f, 0.7f);
            var root = new GameObject("Atlas").transform;
            root.SetParent(transform, false);
            root.position = p + Vector3.up * 0.3f;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var r = new GameObject("Tilt").transform; r.SetParent(root, false);
            r.localRotation = Quaternion.Euler(-24, 0, 0); // откинут назад на ложемент
            C(r, rail, -0.7f, 2.3f, -1.0f, 0.16f, 5.0f, 0.16f); C(r, rail, 0.7f, 2.3f, -1.0f, 0.16f, 5.0f, 0.16f);
            for (int k = 0; k < 4; k++) C(r, rail, 0, 0.6f + k * 1.3f, -1.02f, 1.6f, 0.1f, 0.12f);
            C(r, rail, 0, 4.1f, -0.95f, 4.4f, 0.14f, 0.2f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float x = sgn * 0.42f;
                C(r, dk, x, 0.12f, 0.14f, 0.44f, 0.24f, 0.86f);
                C(r, edge, x, 0.28f, 0.44f, 0.42f, 0.09f, 0.36f, 20);
                C(r, arm, x, 0.74f, 0, 0.34f, 1.0f, 0.4f);
                C(r, edge, x, 0.8f, 0.23f, 0.28f, 0.7f, 0.07f, -5);
                C(r, dk, x, 1.32f, 0.04f, 0.42f, 0.24f, 0.5f);
                C(r, arm, x, 1.82f, 0, 0.38f, 0.8f, 0.44f);
                C(r, edge, x + sgn * 0.21f, 1.82f, 0, 0.05f, 0.6f, 0.34f);
                C(r, glow, x, 1.5f, 0.23f, 0.2f, 0.04f, 0.02f);
            }
            C(r, dk, 0, 2.3f, 0, 1.1f, 0.34f, 0.56f);
            C(r, arm, 0, 3.2f, -0.46f, 0.3f, 1.8f, 0.3f);
            for (int k = 0; k < 4; k++) C(r, edge, 0, 2.6f + k * 0.42f, -0.62f, 0.5f, 0.12f, 0.1f);
            C(r, edge, -0.46f, 3.1f, 0.1f, 0.08f, 1.5f, 0.08f); C(r, edge, 0.46f, 3.1f, 0.1f, 0.08f, 1.5f, 0.08f);
            C(r, edge, 0, 3.88f, 0.1f, 1.0f, 0.08f, 0.08f);
            C(r, edge, -0.46f, 3.1f, -0.16f, 0.08f, 1.5f, 0.08f, -12); C(r, edge, 0.46f, 3.1f, -0.16f, 0.08f, 1.5f, 0.08f, -12);
            C(r, dk, 0, 3.0f, -0.24f, 0.7f, 1.2f, 0.12f);
            C(r, dk, 0, 2.52f, 0.02f, 0.72f, 0.12f, 0.5f);
            C(r, glow2, -0.18f, 3.1f, -0.17f, 0.06f, 0.9f, 0.02f); C(r, glow2, 0.18f, 3.1f, -0.17f, 0.06f, 0.9f, 0.02f);
            C(r, arm, 0, 3.72f, -0.2f, 0.36f, 0.26f, 0.2f);
            C(r, glow, 0, 3.72f, -0.09f, 0.14f, 0.08f, 0.02f);
            C(r, arm, 0, 2.74f, 0.3f, 0.9f, 0.3f, 0.1f);
            C(r, glow, 0, 2.74f, 0.36f, 0.5f, 0.05f, 0.02f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float sx = sgn * 1.72f;
                C(r, dk, sx - sgn * 0.75f, 3.5f, -0.2f, 0.7f, 0.4f, 0.5f);
                C(r, arm, sx, 3.62f, 0, 1.5f, 1.3f, 1.56f);
                C(r, edge, sx, 4.36f, 0, 1.2f, 0.2f, 1.3f, 0, -sgn * 9f);
                C(r, edge, sx + sgn * 0.8f, 3.66f, 0, 0.16f, 1.1f, 1.36f, 0, sgn * 7f);
                C(r, edge, sx, 3.7f, 0.82f, 1.2f, 1.0f, 0.12f, -6);
                C(r, glow, sx, 3.74f, 0.9f, 0.1f, 0.7f, 0.02f);
                for (int k = 0; k < 4; k++) C(r, dk, sx + sgn * 0.34f, 3.4f + k * 0.2f, 0.9f, 0.3f, 0.06f, 0.02f);
                C(r, dk, sx, 4.5f, -0.3f, 0.5f, 0.16f, 0.4f);
                C(r, glow, sx, 4.6f, -0.3f, 0.3f, 0.04f, 0.24f);
                C(r, pist, sx, 2.86f, 0, 0.7f, 0.3f, 0.7f);
                C(r, dk, sx, 2.66f, 0, 0.56f, 0.16f, 0.56f);
                float fx = sgn * 1.92f;
                C(r, arm, fx, 1.74f, 0.1f, 1.34f, 1.8f, 1.5f);
                C(r, edge, fx + sgn * 0.72f, 1.78f, 0.1f, 0.14f, 1.5f, 1.2f, 0, sgn * 5f);
                C(r, edge, fx, 1.86f, 0.9f, 1.0f, 1.3f, 0.12f, -4);
                C(r, edge, fx, 2.7f, 0.1f, 1.1f, 0.16f, 1.2f, 0, -sgn * 6f);
                C(r, glow, fx, 1.02f, 0.88f, 1.1f, 0.1f, 0.02f);
                C(r, glow2, fx + sgn * 0.3f, 2.3f, 0.98f, 0.22f, 0.22f, 0.02f);
                for (int k = 0; k < 3; k++) C(r, pist, fx - sgn * 0.4f + sgn * k * 0.4f, 1.9f, -0.72f, 0.14f, 1.3f, 0.14f);
                C(r, dk, fx, 0.62f, 0.14f, 0.9f, 0.5f, 0.8f);
                for (int k = 0; k < 4; k++)
                {
                    float kx = fx - 0.33f + k * 0.22f;
                    C(r, edge, kx, 0.24f, 0.36f, 0.18f, 0.36f, 0.22f);
                    C(r, arm, kx, 0.0f, 0.28f, 0.16f, 0.3f, 0.18f, 24);
                }
                C(r, edge, fx - sgn * 0.52f, 0.34f, 0.06f, 0.2f, 0.44f, 0.24f, 0, -sgn * 20f);
            }
            return root;
        }

        // ---------- Руки от первого лица (drawExoArms) ----------
        void BuildArms()
        {
            arms = new GameObject("ExoArms").transform;
            arms.SetParent(pl.Cam.transform, false);
            var arm = Mats.Plain(new Color32(60, 60, 66, 255), 0.6f, 0.85f);
            var edge = Mats.Plain(new Color32(88, 88, 96, 255), 0.7f, 0.9f);
            var dk = Mats.Plain(new Color32(20, 20, 24, 255), 0.45f, 0.6f);
            var pist = Mats.Plain(new Color32(124, 126, 134, 255), 0.85f, 1f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var a = new GameObject(sgn < 0 ? "L" : "R").transform; a.SetParent(arms, false);
                var c = new GameObject("Rot").transform; c.SetParent(a, false);
                c.localRotation = Quaternion.Euler(-8, -sgn * 12f, 0);
                C(c, arm, 0, 0, 0, 0.4f, 0.38f, 0.7f);
                C(c, edge, 0, 0.21f, 0, 0.32f, 0.05f, 0.6f, 0, sgn * 5f);
                C(c, edge, sgn * 0.22f, 0.02f, 0, 0.05f, 0.3f, 0.56f);
                C(c, glow, sgn * 0.25f, 0.06f, 0.24f, 0.01f, 0.07f, 0.07f);
                C(c, glow, 0, 0.24f, 0.3f, 0.3f, 0.012f, 0.03f);
                C(c, pist, 0.1f, 0.25f, -0.12f, 0.04f, 0.04f, 0.36f); C(c, pist, -0.1f, 0.25f, -0.12f, 0.04f, 0.04f, 0.36f);
                C(c, dk, 0, -0.02f, -0.4f, 0.44f, 0.42f, 0.14f);
                C(c, dk, 0, 0, 0.4f, 0.26f, 0.24f, 0.1f);
                C(c, dk, 0, 0, 0.55f, 0.36f, 0.24f, 0.24f);
                var f = sgn < 0 ? fingersL : fingersR;
                for (int k = 0; k < 4; k++)
                {
                    float kx = -0.135f + k * 0.09f;
                    C(c, edge, kx, 0.03f, 0.72f, 0.075f, 0.11f, 0.12f);
                    var j = new GameObject("F").transform; j.SetParent(c, false); j.localPosition = new Vector3(kx, 0.0f, 0.77f);
                    C(j, arm, 0, -0.03f, 0.03f, 0.07f, 0.1f, 0.1f);
                    f[k] = j;
                }
                C(c, edge, sgn * 0.2f, -0.04f, 0.6f, 0.08f, 0.1f, 0.2f);
                foreach (var mr in a.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
                if (sgn < 0) armL = a; else armR = a;
            }
        }

        // ---------- Приёмы ----------
        // Удар как у боксёра: замах (плечо и кулак уходят назад, корпус доворачивается), резкий выброс
        // с поворотом кулака, урон в момент полного разгибания, возврат в стойку. Руки чередуются.
        const float P_WIND = 0.14f, P_HIT = 0.22f, P_LEN = 0.6f;
        float punchT = -1; int punchSide = 1; bool punchHit;
        public float PunchPhase => punchT;
        public void Punch()
        {
            PunchCd = P_LEN - 0.04f; punchT = 0; punchHit = false; punchSide = -punchSide;
            if (!Over) E -= 3.5f;
            Sfx.I.Play(Sfx.I.stepHeavy, 0.35f, 1.6f); // сервоприводы плеча на замахе
        }
        void PunchUpdate(float dt)
        {
            if (punchT < 0) return;
            float was = punchT;
            punchT += dt;
            if (was < P_WIND && punchT >= P_WIND) { Sfx.I.Play(Sfx.I.dash, 0.8f, 0.55f); pl.Shake(0.06f); }
            if (!punchHit && punchT >= P_HIT - 0.02f) { punchHit = true; PunchHit(); }
            if (punchT > P_LEN) punchT = -1;
        }
        // Кривая удара: wind 0..1 — замах, ext 0..1 — выброс руки.
        static void PunchCurve(float t, out float wind, out float ext)
        {
            wind = 0; ext = 0;
            if (t < 0) return;
            if (t < P_WIND) { float u = t / P_WIND; wind = u * u * (3 - 2 * u); }
            else if (t < P_HIT) { float u = (t - P_WIND) / (P_HIT - P_WIND); ext = 1 - (1 - u) * (1 - u) * (1 - u); wind = 1 - u; }
            else if (t < P_HIT + 0.06f) ext = 1;
            else { float u = Mathf.Clamp01((t - P_HIT - 0.06f) / (P_LEN - P_HIT - 0.06f)); ext = 1 - u * u * (3 - 2 * u); }
        }
        void PunchHit()
        {
            Vector3 eye = pl.Eye, f = pl.Cam.transform.forward;
            bool hit = false;
            foreach (var e in Enemy.All)
            {
                if (e.Dead) continue;
                Vector3 d = e.Center - eye; float l = d.magnitude;
                if (l < 5.0f + e.D.scale * 0.5f && Vector3.Dot(d / l, f) > 0.45f)
                {
                    e.Damage(170, false, e.Center, f); e.Stun(0.6f);
                    Fx.I.Sparks(e.Center, -f, 20);
                    hit = true;
                }
            }
            if (hit) { pl.Shake(0.35f); Sfx.I.Play(Sfx.I.punch, 1, Random.Range(0.85f, 1.0f)); }
            else pl.Shake(0.1f);
            Enemy.Noise(pl.transform.position, 25);
        }
        public void Blast(Vector3 p, float r, float dmg)
        {
            pl.Shake(0.45f);
            Sfx.I.At(Sfx.I.boom, p, 1, 1.3f, 10);
            foreach (var e in Enemy.All)
            {
                if (e.Dead) continue;
                float d = Vector3.Distance(e.Center, p);
                if (d > r) continue;
                e.Damage(dmg * (1 - d / r * 0.6f), false, e.Center, (e.Center - p).normalized);
                e.Stun(2.2f);
            }
            ringT = 0; ringP = new Vector3(p.x, 0.05f, p.z); ringR = r;
            Flash(new Vector3(p.x, 0.3f, p.z), new Color(1f, 0.85f, 0.4f), 900, 0.3f);
            Enemy.Noise(p, 40);
        }
        public void Crush()
        {
            Vector3 eye = pl.Eye, d = pl.Cam.transform.forward;
            Vector3 c = eye + d * 55;
            // толстый луч: поле садится на цель, даже если прицел чуть мимо
            if (Physics.SphereCast(eye, 0.6f, d, out var h, 55, ~(1 << 9), QueryTriggerInteraction.Ignore)) c = h.point;
            const float R = 5.5f;
            gravT = 0; gravP = c;
            pl.Shake(0.5f); GlitchT = 0.2f;
            Sfx.I.At(Sfx.I.boom, c, 1, 0.5f, 10); Sfx.I.Play(Sfx.I.hack, 0.6f, 0.3f);
            Cars.I?.CrushNear(c, 6.5f);
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < 140; k++)
            {
                Vector3 off = Random.onUnitSphere * R; off.y = Mathf.Abs(off.y) * 0.8f;
                ep.position = c + off; ep.velocity = -off * 2.2f;
                gravPs.Emit(ep, 1);
            }
            Flash(c + Vector3.up, new Color(0.6f, 0.3f, 1f), 9000, 0.6f);
            foreach (var e in Enemy.All)
                if (!e.Dead && Vector3.Distance(e.Center, c) < R) e.Crush();
            Enemy.Noise(c, 45);
        }
        float flashT, flashMax, flashLm;
        void Flash(Vector3 p, Color c, float lm, float t)
        {
            fxLight.transform.position = p; fxLight.color = c; flashLm = lm; flashT = flashMax = t; fxLight.enabled = true;
        }
        public void Landed(float vy)
        {
            if (Worn && !Over && vy < -9) { Blast(pl.transform.position + Vector3.up * 0.5f, 8, 125); if (!Corp.On) E -= 8; }
        }

        public void HideCradle() { cradleFrame.gameObject.SetActive(false); cradleLight.enabled = false; }
        public void HideFpArms() { arms.gameObject.SetActive(false); if (molArms) molArms.gameObject.SetActive(false); } // трейлер: руки от первого лица не лезут в кадр
        public void GiveFromCradle() { Owned = true; cradleFrame.gameObject.SetActive(false); cradleLight.enabled = false; Toggle(); }
        public void Toggle()
        {
            if (!Owned) return;
            Worn = !Worn;
            Flying = false;
            pl.SetExo(Worn);
            arms.gameObject.SetActive(Worn && Frame == 0);
            if (Worn && Frame == 1) BuildMolokhArms();
            if (molArms) molArms.gameObject.SetActive(Worn && Frame == 1);
            GlitchT = 0.3f; pl.Shake(0.3f);
            Sfx.I.Play(Sfx.I.hack, 0.8f, 0.4f); if (Worn) Sfx.I.Play(Sfx.I.boom, 0.35f, 1.7f);
            Hud.I.Note(!Worn ? "Каркас снят" : Frame == 1 ? (Corp.On ? "Корпус «МОЛОХ»: ЛКМ пулемёт · ПКМ ракетный залп" : "Корпус «МОЛОХ»: ЛКМ пулемёт · ПКМ ракетный залп · B сменить корпус")
                : Over ? "«АТЛАНТ»: перегрузка, только кулаки" : "«АТЛАНТ» АКТИВЕН: ЛКМ удар · ПКМ волна · E антиграв · G гравиполе · прыжок — сокрушение");
        }

        // ---------- Корпус «Молох»: пулемёт в правой руке, ракетная кассета в левой ----------
        public int Frame;            // 0 — «Атлант», 1 — «Молох»
        public bool Owned2;
        public float MgCd, RocketCd, MgSpin;
        Transform molArms, mgBarrels, mgFlash, mgL, mgR;
        Material rocketsMat;
        float mgFlashT;
        public void SwitchFrame()
        {
            if (!Owned2 || !Worn || Corp.On) return;
            Frame ^= 1; Flying = false; GlitchT = 0.35f;
            pl.SetExo(true);
            arms.gameObject.SetActive(Frame == 0);
            BuildMolokhArms();
            molArms.gameObject.SetActive(Frame == 1);
            Hud.I.Note(Frame == 1 ? "Корпус «МОЛОХ»: ЛКМ пулемёт · ПКМ ракетный залп" : "Корпус «АТЛАНТ»: удар, волна, антиграв, гравиполе");
        }
        void BuildMolokhArms()
        {
            if (molArms) return;
            molArms = new GameObject("MolokhArms").transform; molArms.SetParent(pl.Cam.transform, false);
            var arm = Mats.Plain(new Color32(44, 42, 48, 255), 0.6f, 0.85f); var edge = Mats.Plain(new Color32(70, 66, 74, 255), 0.7f, 0.9f);
            var dk = Mats.Plain(new Color32(16, 14, 18, 255), 0.45f, 0.6f); var red = Mats.Neon(new Color32(255, 40, 30, 255), 5);
            // правая рука — пулемёт с вращающимся блоком стволов (на экране справа)
            mgR = new GameObject("MG").transform; mgR.SetParent(molArms, false);
            var r = new GameObject("Rot").transform; r.SetParent(mgR, false); r.localRotation = Quaternion.Euler(0, -10, 0);
            C(r, arm, 0, 0, 0, 0.44f, 0.42f, 0.74f);
            C(r, edge, 0, 0.24f, 0, 0.36f, 0.06f, 0.6f);
            C(r, red, -0.24f, 0.05f, 0.1f, 0.012f, 0.06f, 0.4f);
            C(r, dk, 0, -0.02f, -0.42f, 0.48f, 0.46f, 0.14f);
            mgBarrels = new GameObject("Barrels").transform; mgBarrels.SetParent(r, false); mgBarrels.localPosition = new Vector3(0, 0.02f, 0.62f);
            for (int k = 0; k < 6; k++) { float a = k * 1.047f; C(mgBarrels, k % 2 == 1 ? dk : edge, Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.1f, 0.1f, 0.055f, 0.055f, 0.5f); }
            C(mgBarrels, dk, 0, 0, -0.12f, 0.3f, 0.3f, 0.08f);
            mgFlash = C(r, Mats.Flash, 0, 0.02f, 0.98f, 0.2f, 0.2f, 0.1f); mgFlash.gameObject.SetActive(false);
            // левая рука — кулак-таран с ракетной кассетой
            mgL = new GameObject("Launcher").transform; mgL.SetParent(molArms, false);
            var l = new GameObject("Rot").transform; l.SetParent(mgL, false); l.localRotation = Quaternion.Euler(0, 10, 0);
            C(l, arm, 0, 0, 0, 0.46f, 0.44f, 0.72f);
            rocketsMat = new Material(Mats.Neon(new Color32(255, 40, 30, 255), 5));
            for (int k = 0; k < 3; k++) C(l, rocketsMat, -0.1f + k * 0.1f, 0.27f, 0.05f, 0.07f, 0.07f, 0.4f);
            C(l, red, -0.25f, 0.02f, 0.1f, 0.012f, 0.3f, 0.06f);
            C(l, dk, 0, 0, 0.48f, 0.4f, 0.34f, 0.3f);
            for (int k = 0; k < 4; k++) C(l, edge, -0.15f + k * 0.1f, 0.04f, 0.65f, 0.08f, 0.2f, 0.08f);
            foreach (var mr in molArms.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        // Пулемёт: трассер из дула на правой руке, 28 урона за пулю.
        public void FireMG()
        {
            Vector3 eye = pl.Eye, f = pl.Cam.transform.forward, r = pl.Cam.transform.right, up = pl.Cam.transform.up;
            Vector3 d = (f + r * Random.Range(-0.018f, 0.018f) + up * Random.Range(-0.018f, 0.018f)).normalized;
            Vector3 end = eye + d * 150;
            if (Physics.Raycast(eye, d, out var h, 150, ~(1 << 9), QueryTriggerInteraction.Ignore))
            {
                end = h.point;
                var e = h.collider.GetComponentInParent<Enemy>();
                if (e != null) { bool head = Story.I != null && Story.I.Cw[5] && e.IsHead(h.point); e.Damage(head ? 42 : 28, head, h.point, d); } // «Око»: +50% в голову
                else if (Corp.On && h.collider.GetComponentInParent<Person>() is Person who && People.I.Killable(who)) who.Kill(d, h.point); // Молох не щадит прохожих
                else { Fx.I.Sparks(h.point, h.normal, 4); if (Random.value < 0.3f) Fx.I.Mark(h.point, h.normal); }
            }
            Vector3 from = mgFlash ? mgFlash.position : eye + f * 1.15f + r * 0.62f - up * 0.53f;
            Fx.I.Tracer(from, end, Mats.UnlitAdd(new Color32(255, 60, 40, 255), 7), 0.02f, 0.06f);
            Fx.I.MuzzleFlash(from);
            mgFlashT = 0.04f; pl.Shake(0.06f);
            Sfx.I.Gun2D(Sfx.G.Hmg, 0.6f, Random.Range(0.94f, 1.02f)); // крупнокалиберный пулемёт, а не пониженный ПП
            Enemy.Noise(pl.transform.position, 40);
        }
        // Ракетный залп: шесть ракет по дуге из кассеты на левой руке; цель — враг под прицелом или точка.
        public void FireRockets()
        {
            Vector3 eye = pl.Eye, f = pl.Cam.transform.forward;
            float best = 70; Vector3 c = eye + f * 70; bool onEnemy = false;
            if (Physics.Raycast(eye, f, out var h, 70, ~(1 << 9), QueryTriggerInteraction.Ignore))
            {
                c = h.point;
                var e = h.collider.GetComponentInParent<Enemy>();
                if (e != null) { c = e.Center; onEnemy = true; }
                best = h.distance;
            }
            float spr = onEnemy ? 1.2f : 2.5f;
            Vector3 from = mgL.position + pl.Cam.transform.up * 0.3f;
            for (int k = 0; k < 6; k++)
            {
                Vector3 to = c + new Vector3(Random.Range(-spr, spr), Random.Range(-0.3f, 0.3f), Random.Range(-spr, spr));
                float fl = 0.25f + Vector3.Distance(from, to) / 55f + k * 0.07f;
                Fx.I.AddStrike(to, fl, true, from);
            }
            Fx.I.Sparks(from, f, 14);
            pl.Shake(0.3f);
            Sfx.I.Play(Sfx.I.shot[5], 0.8f, 0.5f); Sfx.I.Play(Sfx.I.dash, 0.6f, 0.7f);
        }
        public void LandingRing(Vector3 p) { ringT = 0; ringP = new Vector3(p.x, 0.05f, p.z); ringR = 9; }

        void Update()
        {
            if (Menu.Paused) { Time.timeScale = 0; return; }
            float dt = Mathf.Min(Rt.Dt, 0.05f);
            var kb = Keyboard.current; var ms = Mouse.current;
            bool input = pl.Locked && !pl.Dead && !Menu.Blocking;

            // взять каркас с ложемента
            NearCradle = false; // забрать «Атлант» с ложемента — через сюжет (Story)
            if (Owned && input && kb != null && Keys.Down(Act.Exo) && !Corp.On) Toggle(); // Молох свой корпус не снимает

            PunchCd -= dt; ShockCd -= dt; PunchAnim -= dt; GravCd -= dt; ChronoCd -= dt; GlitchT -= dt;
            // лимит нагрузки
            if (Owned)
            {
                if (Over)
                {
                    E += dt * 100 / 18;
                    if (E >= 100) { E = 100; Over = false; Hud.I.Note("«Атлант»: лимит восстановлен"); }
                }
                else if (Worn && !Corp.On) E -= dt * 0.9f; // корпус Молоха питается от «Гелиоса» — лимит не тратится
                else E = Mathf.Min(100, E + dt * 4);
                if (!Over && E <= 0) { E = 0; Over = true; Flying = false; GlitchT = 0.6f; pl.Shake(0.4f); Sfx.I.Play(Sfx.I.alarm, 0.6f, 0.7f); Sfx.I.Play(Sfx.I.deny, 0.6f); Hud.I.Note("«АТЛАНТ»: ЛИМИТ ИСЧЕРПАН — волна, гравиполе и антиграв отключены"); }
            }
            bool ok = Worn && !Over;
            // «Хронос»: мир замедляется до 15 %, игрок — нет
            if (input && kb != null && Keys.Down(Act.Chrono) && ChronoCd <= 0 && (Story.I == null || Story.I.Cw[2])) { ChronoT = 6; ChronoCd = 22; GlitchT = 0.25f; Sfx.I.Play(Sfx.I.hack, 0.6f, 0.5f); }
            ChronoT -= dt;
            Time.timeScale = ChronoT > 0 && !pl.Dead ? 0.15f : 1;

            MgCd -= dt; RocketCd -= dt;
            if (Worn && input && Keys.Down(Act.ExoSwap)) SwitchFrame();
            if (Worn && Frame == 1)
            {
                bool firing = input && !pl.InputHold && Keys.Held(Act.Fire);
                MgSpin += dt * (firing ? 1800 : 240);
                if (firing && MgCd <= 0) { MgCd = 0.075f; FireMG(); if (ok && !Corp.On) E -= 0.3f; } // у Молоха-игрока лимита нет
                if (input && Keys.Down(Act.Aim))
                {
                    if (ok && RocketCd <= 0) { RocketCd = 6; if (!Corp.On) E -= 16; FireRockets(); }
                    else Hud.I.Note(Over ? "Перегрузка: ракеты недоступны" : "Кассета перезаряжается");
                }
                if (input && Keys.Down(Act.GravField)) Hud.I.Note("У корпуса «Молох» нет гравиполя");
                if (input && Keys.Down(Act.Antigrav)) Hud.I.Note("У корпуса «Молох» нет антиграва");
                Vector2 bob = pl.ViewBob;
                mgFlashT -= dt;
                float kick = mgFlashT > 0 ? 0.03f : 0;
                mgR.localPosition = new Vector3(0.78f, -0.72f + bob.y, 0.62f - kick) + (Vector3)pl.Sway;
                mgL.localPosition = new Vector3(-0.8f, -0.72f + bob.y, 0.58f) + (Vector3)pl.Sway;
                mgBarrels.localRotation = Quaternion.Euler(0, 0, MgSpin);
                mgFlash.gameObject.SetActive(mgFlashT > 0);
                rocketsMat.SetVector("_EmissiveColor", (Vector4)(RocketCd > 0 ? Color.black : new Color(1f, 0.16f, 0.12f).linear * 5));
            }
            else if (Worn && input)
            {
                if (Keys.Down(Act.Antigrav))
                {
                    if (Flying) Flying = false;
                    else if (ok && FlyT > 1) Flying = true;
                }
                if (Keys.Down(Act.GravField) && ok && GravCd <= 0) { GravCd = 4; E -= 15; Crush(); }
                if (Keys.Held(Act.Fire) && PunchCd <= 0 && !pl.InputHold) Punch();
                if (Keys.Down(Act.Aim) && ok && ShockCd <= 0 && !pl.InputHold) { ShockCd = 5; E -= 12; Blast(pl.transform.position + Vector3.up, 12 + 2 * Upg[1], 95 * (1 + 0.3f * Upg[1])); }
            }
            if (!ok || Frame == 1) Flying = false;
            if (Flying)
            {
                FlyT -= dt; E -= dt * 1.2f;
                if (FlyT <= 0) { FlyT = 0; Flying = false; Hud.I.Note("Антиграв: запас исчерпан"); }
            }
            else FlyT = Mathf.Min(FlyMax, FlyT + dt * 0.75f);
            if (Flying && flySnd == null) flySnd = Sfx.I.Loop(Sfx.I.hover, pl.Cam.transform, 0.6f, 2);
            // гул полёта нарастает и стихает плавно, тон следует за скоростью без рывков
            if (flySnd != null) { flySnd.volume = Mathf.MoveTowards(flySnd.volume, Flying ? 0.6f * Sfx.I.Volume : 0, Rt.Dt * 2.5f); flySnd.pitch = Mathf.Lerp(flySnd.pitch, 0.8f + pl.Velocity.magnitude / 40f, Rt.Dt * 6); }

            // руки: покачивание и удар правой
            if (Worn && Frame == 0)
            {
                PunchUpdate(dt);
                PunchCurve(punchT, out float wind, out float ext);
                Vector2 bob = pl.ViewBob;
                float breath = Mathf.Sin(Time.unscaledTime * 1.6f) * 0.012f;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    var a = sgn > 0 ? armR : armL;
                    bool striking = sgn == punchSide && punchT >= 0;
                    float w = striking ? wind : 0, x = striking ? ext : 0;
                    float guard = punchT >= 0 && !striking ? Mathf.Max(wind * 0.6f, ext) : 0; // вторая рука прикрывает и уходит назад
                    // стойка: кулаки чуть внутрь и вверх
                    Vector3 pos = new Vector3(sgn * 0.6f, -0.52f + bob.y + breath, 0.56f);
                    // замах: кулак назад, вниз и наружу; выброс: вперёд, к центру экрана и чуть вверх
                    pos += new Vector3(sgn * 0.05f, 0.07f, -0.26f) * w;
                    pos += new Vector3(-sgn * 0.5f, 0.16f, 0.95f) * x;
                    pos += new Vector3(-sgn * 0.08f, 0.05f, -0.16f) * guard;
                    a.localPosition = pos + (Vector3)pl.Sway;
                    // поворот: на замахе локоть уходит в сторону, на выбросе кулак проворачивается костяшками вперёд
                    a.localRotation = Quaternion.Euler(-8 - 12 * w - 6 * x, sgn * (22 * w - 16 * x) - sgn * 6 * guard, sgn * (18 * w - 70 * x));
                    var fg = sgn > 0 ? fingersR : fingersL;
                    for (int k = 0; k < 4; k++) fg[k].localRotation = Quaternion.Euler(30 + (w + x) * 55, 0, 0);
                }
                // корпус доворачивается за ударом: камера чуть поворачивается и наклоняется
                arms.localRotation = Quaternion.Euler(0, punchSide * (5 * wind - 4 * ext), punchSide * (2 * wind - 3 * ext));
            }
            // эффекты волны и гравиполя
            if (ringT >= 0)
            {
                ringT += dt;
                float u = ringT / 0.45f;
                ring.gameObject.SetActive(u < 1);
                ring.position = ringP;
                float rr = Mathf.Max(0.5f, ringR * Mathf.Sqrt(Mathf.Clamp01(u)));
                float seg = 2 * Mathf.PI * rr / RingSeg * 1.08f, hgt = 0.05f + 0.5f * (1 - u);
                for (int i = 0; i < RingSeg; i++)
                {
                    float a = i * Mathf.PI * 2 / RingSeg;
                    var s = ring.GetChild(i);
                    s.localPosition = new Vector3(Mathf.Cos(a) * rr, hgt / 2, Mathf.Sin(a) * rr);
                    s.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    s.localScale = new Vector3(0.12f, hgt, seg);
                }
                Fade(ringMat, new Color(1f, 0.86f, 0.24f), 10, 1 - u);
                if (u >= 1) ringT = -1;
            }
            if (gravT >= 0)
            {
                gravT += dt;
                float u = gravT / 0.6f;
                grav.gameObject.SetActive(u < 1);
                grav.position = gravP;
                float s = 11 * (1 - u * u); // поле схлопывается
                grav.localScale = Vector3.one * Mathf.Max(0.01f, s);
                Fade(gravMat, new Color(0.6f, 0.32f, 1f), 3, 0.35f + 0.65f * u); // ярче к моменту схлопывания
                if (u >= 1) gravT = -1;
            }
            if (flashT > 0)
            {
                flashT -= dt;
                fxLight.intensity = flashLm * Mathf.Clamp01(flashT / flashMax);
                if (flashT <= 0) fxLight.enabled = false;
            }
            if (!Owned && cradleFrame.gameObject.activeSelf)
            {
                // огни на ложементе пульсируют
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2);
                glow.SetVector("_EmissiveColor", new Color(1f, 0.2f + 0.16f * pulse, 0.14f).linear * (14 + 10 * pulse));
            }
        }
    }
}
