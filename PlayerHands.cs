using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    // Руки, тело и мелкая моторика Эхо: перезарядка руками, палец на спуске, бег и упор в стену, оружие в кобуре,
    // действия рукой, подтягивание на уступ, тихое устранение, тело от первого лица, мокрые руки, окраски и брелоки.
    public partial class Player
    {
        public bool Holstered;
        public Enemy TakedownTarget { get; private set; }
        float holsterK, sprintK, wallK, reachT, tdT, mantleT, wetK, panicT, rackK, prevRel, bodyT;
        bool aimLatch, crouchLatch, tdDone;
        Enemy tdE;
        Transform bare, knife, shell, forend, fpRoot;
        Body fpBody;
        Arm bareL, bareR;
        readonly Transform[] magT = new Transform[5], trig = new Transform[5];
        readonly Vector3[] magP = new Vector3[5], trigP = new Vector3[5];
        readonly Quaternion[] magR = new Quaternion[5];
        static readonly float[] MAG_HALF = { 0.055f, 0.08f, 0, 0.05f, 0 };
        Vector3 forendP;
        // какой набор рук сейчас: пустые (5) — оружие убрано, идёт устранение или подтягивание
        int ArmSet => holsterK >= 0.5f || tdT > 0 || mantleT > 0 ? 5 : Weapon;

        static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        void BuildExtras()
        {
            for (int w = 0; w < 5; w++)
            {
                if (magT[w]) { magP[w] = magT[w].localPosition; magR[w] = magT[w].localRotation; }
                if (trig[w]) trigP[w] = trig[w].localPosition;
            }
            if (forend) forendP = forend.localPosition;
            // пустые руки: свободные кулаки внизу экрана
            bare = new GameObject("Bare").transform; bare.SetParent(holder, false);
            var hr = Fist(bare, 5, new Vector3(0.03f, -0.075f, -0.06f), new Vector3(70, 0, -10), false, new Vector3(0.3f, -0.6f, 0.2f));
            Fist(bare, 5, new Vector3(-0.37f, -0.075f, -0.06f), new Vector3(70, 0, 10), true, new Vector3(-0.3f, -0.6f, 0.2f));
            bareR = arms[5][0]; bareL = arms[5][1];
            // нож для тихого устранения — в правом кулаке, клинок вдоль оси хвата
            var steel = Mats.Plain(new Color32(185, 190, 198, 255), 0.9f, 1f);
            knife = new GameObject("Knife").transform; knife.SetParent(hr, false);
            Bit(knife, Mats.Rubber, Vector3.zero, new Vector3(0.026f, 0.1f, 0.03f));
            Bit(knife, Mats.DarkMetal, new Vector3(0, 0.055f, 0), new Vector3(0.03f, 0.008f, 0.05f));
            Bit(knife, steel, new Vector3(0, 0.125f, 0.004f), new Vector3(0.004f, 0.13f, 0.026f));
            Bit(knife, cuffM, new Vector3(0, 0.125f, 0.018f), new Vector3(0.002f, 0.12f, 0.002f));
            knife.gameObject.SetActive(false);
            bare.gameObject.SetActive(false);
            // патрон дробовика в левой руке при перезарядке
            shell = new GameObject("Shell").transform; shell.SetParent(guns[2], false);
            Bit(shell, Mats.Plain(new Color32(170, 30, 30, 255), 0.5f, 0), Vector3.zero, new Vector3(0.022f, 0.026f, 0.022f), PrimitiveType.Cylinder);
            Bit(shell, Mats.Plain(new Color32(200, 160, 70, 255), 0.8f, 1f), new Vector3(0, -0.029f, 0), new Vector3(0.024f, 0.006f, 0.024f), PrimitiveType.Cylinder);
            shell.gameObject.SetActive(false);
            BuildLooks(); BuildDrops(); BuildBody();
        }

        Arm LeftArm(int w) { if (arms[w] != null) foreach (var a in arms[w]) if (a.left) return a; return default; }
        // Увести кисть из её места на оружии в точку мира (k — доля пути). restOff — сдвиг «родного» места (ход цевья).
        static void OverrideHand(Arm a, Vector3 pos, Quaternion rot, float k, Vector3 restOff = default)
        {
            if (a.hand == null) return;
            var par = a.hand.parent;
            Vector3 rp = par.TransformPoint(a.restP + restOff); Quaternion rr = par.rotation * a.restR;
            a.hand.SetPositionAndRotation(Vector3.Lerp(rp, pos, k), Quaternion.Slerp(rr, rot, k));
        }

        public void Holster(bool on)
        {
            if (on == Holstered || (on && (reloadT > 0 || tdT > 0))) return;
            Holstered = on; inspT = 0; aimLatch = false;
            Sfx.I.Play(Sfx.I.reload, 0.25f, on ? 0.8f : 1.1f);
        }
        public void Reach() { if (reachT <= 0) reachT = 0.55f; }
        // для тестовых снимков
        public bool ForceSprint, ForceMantle; public float ForceWet = -1;
        public float TdT => tdT; public float MantleT => mantleT; public float HolsterK => holsterK;
        public void TryTakedown() { FindTakedown(false); if (TakedownTarget != null) StartTakedown(); }

        // ---------- каждый кадр, после позы оружия и до предплечий ----------
        void HandsUpdate(float dt, float hs, bool sprinting, bool ground)
        {
            bool ex = Exo != null && Exo.Worn;
            holsterK = Mathf.MoveTowards(holsterK, Holstered ? 1 : 0, dt * 3.2f);
            bool bareOn = ArmSet == 5;
            bool gunOn = !bareOn && Has[Weapon];
            if (guns[Weapon].gameObject.activeSelf != gunOn) guns[Weapon].gameObject.SetActive(gunOn);
            if (bare.gameObject.activeSelf != bareOn) bare.gameObject.SetActive(bareOn);
            if (knife.gameObject.activeSelf != tdT > 0) knife.gameObject.SetActive(tdT > 0);
            float mid = 1 - Mathf.Abs(2 * holsterK - 1); // середина взмаха «убрать/достать»: руки ныряют вниз
            if (bareOn)
            {
                holder.localPosition = HIP + new Vector3(swayX, swayY, 0) + new Vector3(0, -0.3f * mid, 0);
                holder.localRotation = Quaternion.Euler(35 * mid, 0, 0);
            }
            else
            {
                holder.localPosition += new Vector3(0, -0.3f * mid, -0.05f * mid);
                holder.localRotation = Quaternion.Euler(35 * mid, 0, 0) * holder.localRotation;
            }
            // бег: ствол вниз-влево; стена перед носом — оружие к груди стволом вверх
            sprintK = Mathf.MoveTowards(sprintK, ForceSprint || sprinting && ground && hs > 5 && !Aiming && reloadT <= 0 && inspT <= 0 ? 1 : 0, dt * 5);
            float wantWall = 0;
            if (!bareOn && Physics.Raycast(Cam.transform.position, Cam.transform.forward, out var wh, 0.95f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) wantWall = Mathf.Clamp01((0.95f - wh.distance) / 0.5f);
            wallK = Mathf.MoveTowards(wallK, wantWall, dt * 6);
            float sk = Mathf.SmoothStep(0, 1, sprintK), wk = Mathf.SmoothStep(0, 1, wallK);
            if (!bareOn && Weapon == KATANA)
            {
                // катана при беге: клинок вверх-вперёд-вправо, остриём от тела (а не поперёк груди)
                holder.localRotation = Quaternion.Slerp(holder.localRotation, Quaternion.Euler(-30, 34, -18), sk);
                holder.localPosition += new Vector3(0.04f * sk, -0.05f * sk, -0.06f * sk)
                                      + new Vector3(Mathf.Sin(bob * Mathf.PI) * 0.02f, Mathf.Abs(Mathf.Cos(bob * Mathf.PI)) * 0.02f, 0) * sk;
                holder.localRotation = Quaternion.Euler(-38 * wk, 0, 8 * wk) * holder.localRotation;
                holder.localPosition += new Vector3(-0.04f, -0.03f, -0.2f) * wk;
            }
            else if (!bareOn)
            {
                holder.localRotation = Quaternion.Euler(24 * sk - 38 * wk, -32 * sk, 14 * sk + 8 * wk) * holder.localRotation;
                holder.localPosition += new Vector3(-0.06f * sk - 0.04f * wk, -0.05f * sk - 0.03f * wk, -0.05f * sk - 0.2f * wk)
                                      + new Vector3(Mathf.Sin(bob * Mathf.PI) * 0.025f, Mathf.Abs(Mathf.Cos(bob * Mathf.PI)) * 0.02f, 0) * sk;
            }
            // рука к кнопке / двери / патронам
            float rk = 0;
            if (reachT > 0) { reachT -= dt; rk = Mathf.Sin(Mathf.Clamp01(1 - reachT / 0.55f) * Mathf.PI); }
            if (!bareOn && rk > 0) { holder.localPosition += new Vector3(0.03f, -0.05f, 0) * rk; holder.localRotation = Quaternion.Euler(8 * rk, 0, -12 * rk) * holder.localRotation; }

            // кисти — на свои места; магазины, цевьё, патрон — тоже
            var set = arms[ArmSet];
            if (set != null) foreach (var a in set) { a.hand.localPosition = a.restP; a.hand.localRotation = a.restR; }
            for (int w = 0; w < 5; w++) if (magT[w]) { magT[w].localPosition = magP[w]; magT[w].localRotation = magR[w]; }
            if (forend) forend.localPosition = forendP;
            shell.gameObject.SetActive(false);
            rackK = 0;

            if (bareOn)
            {
                // свободные руки покачиваются в такт шагам, при беге — сильнее
                float s = Mathf.Sin(bob * Mathf.PI), k = Mathf.Min(1, hs / 4) * (sprinting ? 1.8f : 1);
                bareR.hand.localPosition = bareR.restP + new Vector3(0, Mathf.Abs(s) * 0.012f, s * 0.04f * k);
                bareL.hand.localPosition = bareL.restP + new Vector3(0, Mathf.Abs(s) * 0.012f, -s * 0.04f * k);
            }
            float rel = ReloadFrac;
            if (reloadT > 0 && !bareOn) ReloadHands(rel);
            KatanaToss();
            prevRel = reloadT > 0 ? rel : 0;
            if (rk > 0)
            {
                var a = bareOn ? bareR : LeftArm(Weapon);
                OverrideHand(a, Cam.transform.TransformPoint(new Vector3(0.05f, -0.08f, 0.48f)), Cam.transform.rotation * Quaternion.Euler(-20, 0, 0), rk);
            }
            TakedownUpdate(dt);
            MantleHands();
            // палец на спуске и затвор
            if (trig[Weapon]) trig[Weapon].localPosition = trigP[Weapon] + new Vector3(0, 0, -0.011f * kick);
            if (slide) slide.localPosition = new Vector3(0, 0, -kick * 0.05f - pressCheck * 0.022f - rackK * 0.035f);
            // прохожие пугаются, если в них целятся
            panicT -= dt;
            if (Aiming && !bareOn && Weapon < KATANA && panicT <= 0 && People.I != null)
            {
                panicT = 0.3f;
                Vector3 e = Eye, f = Cam.transform.forward;
                foreach (var c in People.I.All)
                {
                    if (!c.Civ || c.Dead) continue;
                    Vector3 d = c.transform.position + Vector3.up * 1.2f - e; float l = d.magnitude;
                    if (l < 25 && Vector3.Dot(d / l, f) > 0.995f) c.Panic();
                }
            }
            WetUpdate(dt, bareOn);
            CharmUpdate(dt, bareOn);
            BodyUpdate(dt, hs, ex);
        }

        // ---------- перезарядка руками ----------
        bool Passed(float x, float u) => prevRel < x && u >= x;
        void ReloadHands(float u)
        {
            int w = Weapon; var g = guns[w]; var a = LeftArm(w);
            if (a.hand == null || w >= KATANA) return;
            Vector3 belt = Cam.transform.TransformPoint(new Vector3(-0.14f, -0.62f, 0.22f));
            Quaternion beltR = Cam.transform.rotation * Quaternion.Euler(40, 0, 0);
            if (w == 2) { ShotgunHands(u, g, a, belt, beltR); return; }
            if (magT[w] == null) return;
            // магазин: выщелкнуть вниз, унести к поясу, принести новый, вставить до щелчка, дослать патрон
            Vector3 down = magR[w] * Vector3.down; float hl = MAG_HALF[w];
            float off = 0.14f * (u < 0.5f ? S(0.12f, 0.28f, u) : 1 - S(0.64f, 0.74f, u));
            float travel = u < 0.5f ? S(0.28f, 0.42f, u) : 1 - S(0.5f, 0.64f, u);
            Vector3 magLocal = magP[w] + down * off, gripLocal = magLocal + down * (hl - 0.035f);
            Vector3 gripP = g.TransformPoint(gripLocal); Quaternion gripR = g.rotation * magR[w];
            Vector3 cp = w == 0 ? new Vector3(0, 0.05f, -0.07f) : new Vector3(-0.055f, 0.03f, -0.03f); // затвор пистолета / рукоять затвора
            Quaternion cr = Quaternion.Euler(0, 0, w == 0 ? 90 : -20);
            if (u < 0.12f) OverrideHand(a, gripP, gripR, S(0, 0.12f, u));
            else if (u < 0.74f) OverrideHand(a, Vector3.Lerp(gripP, belt, travel), Quaternion.Slerp(gripR, beltR, travel), 1);
            else
            {
                float to = S(0.74f, 0.82f, u), pull = S(0.84f, 0.89f, u) * (1 - S(0.9f, 0.92f, u)), back = S(0.92f, 1f, u);
                Vector3 lp = Vector3.Lerp(gripLocal, cp, to) + new Vector3(0, 0, -0.05f * pull);
                OverrideHand(a, g.TransformPoint(lp), g.rotation * Quaternion.Slerp(magR[w], cr, to), 1 - back);
                rackK = w == 0 ? pull : 0;
            }
            if (u > 0.12f && u < 0.74f) { magT[w].position = a.hand.position + a.hand.up * (hl - 0.035f); magT[w].rotation = a.hand.rotation; }
            if (Passed(0.2f, u)) { Sfx.I.Play(Sfx.I.reload, 0.22f, 1.7f); Rumble.Add(0.05f, 0.25f, 0.05f); }
            if (Passed(0.74f, u)) { Sfx.I.Play(Sfx.I.reload, 0.4f, 1.5f); Rumble.Add(0.2f, 0.45f, 0.07f); } // магазин встал на место
            if (Passed(0.86f, u)) { Sfx.I.Play(Sfx.I.reload, 0.3f, 2.1f); Rumble.Add(0.05f, 0.3f, 0.05f); }
            if (Passed(0.91f, u)) { Sfx.I.Play(Sfx.I.punch, 0.25f, 2.8f); Rumble.Add(0.25f, 0.5f, 0.08f); } // затвор дослан
        }
        // дробовик: три патрона по одному в окно снизу, затем передёрнуть цевьё
        void ShotgunHands(float u, Transform g, Arm a, Vector3 belt, Quaternion beltR)
        {
            Vector3 port = g.TransformPoint(new Vector3(0, -0.085f, 0.04f)); Quaternion portR = g.rotation * Quaternion.Euler(-60, 0, 0);
            if (u < 0.8f)
            {
                float sh = u / 0.8f * 3; int c = Mathf.Min(2, (int)sh); float cu = sh - c;
                float toBelt = cu < 0.35f ? S(0, 0.35f, cu) : 1 - S(0.35f, 0.75f, cu), push = S(0.75f, 0.88f, cu) * (1 - S(0.9f, 1, cu));
                OverrideHand(a, Vector3.Lerp(port, belt, toBelt) + g.up * 0.025f * push, Quaternion.Slerp(portR, beltR, toBelt), c == 0 ? S(0, 0.06f, u) : 1);
                if (cu > 0.3f && cu < 0.9f) { shell.gameObject.SetActive(true); shell.SetPositionAndRotation(a.hand.position + a.hand.forward * 0.02f + a.hand.up * 0.03f, a.hand.rotation); }
                float pc = (c + 0.86f) * 0.8f / 3; if (Passed(pc, u)) { Sfx.I.Play(Sfx.I.reload, 0.3f, 1.9f); Rumble.Add(0.05f, 0.3f, 0.05f); }
            }
            else
            {
                float back = S(0.84f, 0.9f, u) * (1 - S(0.93f, 0.98f, u));
                Vector3 po = new Vector3(0, 0, -0.07f * back);
                forend.localPosition = forendP + po;
                OverrideHand(a, port, portR, 1 - S(0.8f, 0.84f, u), po);
                if (Passed(0.88f, u)) { Sfx.I.Play(Sfx.I.reload, 0.4f, 1.2f); Rumble.Add(0.3f, 0.4f, 0.08f); }
                if (Passed(0.97f, u)) { Sfx.I.Play(Sfx.I.punch, 0.3f, 2.2f); Rumble.Add(0.4f, 0.5f, 0.1f); }
            }
        }


        // ---------- осмотр катаны: подбросить и поймать одной рукой ----------
        // Левая рука отпускает рукоять и уходит вниз; правая чуть приседает и подбрасывает катану — та взлетает,
        // делает полный оборот и падает рукоятью обратно в правую ладонь; затем левая возвращается на хват.
        const float TOSS0 = 0.6f, TOSS1 = 1.36f;
        Arm RightArm(int w) { if (arms[w] != null) foreach (var a in arms[w]) if (!a.left) return a; return default; }
        Vector3? armBase; // поза оружия до броска — по ней считаются локти
        void KatanaToss()
        {
            armBase = null;
            if (Weapon != KATANA || inspT <= 0 || ArmSet == 5) return;
            float t = InspectLen - inspT;
            var cam = Cam.transform; var g = guns[KATANA];
            Arm r = RightArm(KATANA), l = LeftArm(KATANA);
            if (r.hand == null || l.hand == null) return;
            if (t >= TOSS0 && t <= TOSS1 + 0.08f)
            {
                // где ладонь держала рукоять в момент броска — там она и ждёт катану
                armBase = holder.localPosition;
                Vector3 grip = g.TransformPoint(r.restP); Quaternion gripR = g.rotation * r.restR;
                float s = Mathf.Clamp01((t - TOSS0) / (TOSS1 - TOSS0));
                float h = 4 * 0.3f * s * (1 - s);                    // высота полёта, м
                float ang = 360 * Mathf.SmoothStep(0, 1, s);           // полный оборот в плоскости экрана — клинок не проходит сквозь камеру
                Vector3 pivot = g.TransformPoint(new Vector3(0, 0, 0.3f)); // вращается вокруг центра тяжести, а не рукояти
                var q = Quaternion.AngleAxis(-ang, cam.forward);
                holder.SetPositionAndRotation(pivot + q * (holder.position - pivot) + Vector3.up * h, q * holder.rotation);
                // ладонь остаётся на месте, слегка раскрываясь вверх; в момент поимки снова садится на рукоять
                float kr = s < 1 ? 1 : 1 - S(TOSS1, TOSS1 + 0.08f, t);
                OverrideHand(r, grip + Vector3.up * 0.02f * Mathf.Sin(s * Mathf.PI), gripR * Quaternion.Euler(-12 * Mathf.Sin(s * Mathf.PI), 0, 0), kr);
            }
            // левая: отпустить (0–0.3 с) и вернуться на рукоять (2.2–2.65 с); ставится после броска, иначе улетит вместе с катаной
            float kl = S(0, 0.3f, t) * (1 - S(2.2f, 2.65f, t));
            OverrideHand(l, cam.TransformPoint(new Vector3(-0.22f, -0.5f, 0.3f)), cam.rotation * Quaternion.Euler(60, 0, 20), kl);
        }
        // ---------- тихое устранение ----------
        const float TD = 0.95f;
        void FindTakedown(bool ex)
        {
            TakedownTarget = null;
            if (Dead || ex || tdT > 0 || mantleT > 0 || Enemy.All == null) return;
            float best = 9;
            foreach (var e in Enemy.All)
            {
                if (e.Dead || e.D.mech || e.Fly || e.State >= 2 || e.IsMolokh || e.FriendT > 0) continue;
                if (e.T == EType.Turret || e.T == EType.Interceptor || e.T == EType.Collector) continue;
                Vector3 d = e.transform.position - transform.position; d.y = 0; float l = d.magnitude;
                if (l > 1.7f || l < 0.01f || Mathf.Abs(e.transform.position.y - transform.position.y) > 1) continue;
                d /= l;
                if (Vector3.Dot(e.transform.forward, d) < 0.35f) continue; // враг смотрит не на нас — мы у него за спиной
                if (Vector3.Dot(transform.forward, d) < 0.5f) continue;
                if (l < best) { best = l; TakedownTarget = e; }
            }
        }
        void StartTakedown()
        {
            tdE = TakedownTarget; TakedownTarget = null; tdT = TD; tdDone = false; inspT = 0; reloadT = 0;
            Sfx.I.Play(Sfx.I.dash, 0.25f, 1.6f);
        }
        void TakedownUpdate(float dt)
        {
            if (tdT <= 0) return;
            tdT -= dt; float u = 1 - Mathf.Max(0, tdT) / TD;
            if (tdE != null)
            {
                Vector3 d = tdE.Center - Eye;
                Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * 10);
                Pitch = Mathf.Lerp(Pitch, Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -10, 30), dt * 8);
            }
            var cam = Cam.transform;
            float a1 = S(0, 0.3f, u), a2 = S(0.3f, 0.42f, u), back = S(0.7f, 1f, u);
            Vector3 tp = Vector3.Lerp(cam.TransformPoint(new Vector3(0.16f, 0.02f, 0.32f)), cam.TransformPoint(new Vector3(0.02f, -0.12f, 0.62f)), a2);
            Quaternion tr = Quaternion.Slerp(cam.rotation * Quaternion.Euler(40, 0, -20), cam.rotation * Quaternion.Euler(100, 0, 0), a2);
            OverrideHand(bareR, tp, tr, a1 * (1 - back));
            OverrideHand(bareL, cam.TransformPoint(new Vector3(-0.1f, -0.02f, 0.55f)), cam.rotation * Quaternion.Euler(-20, 0, 30), S(0.05f, 0.25f, u) * (1 - back));
            if (!tdDone && u >= 0.4f)
            {
                tdDone = true;
                if (tdE != null && !tdE.Dead) tdE.Takedown((tdE.transform.position - transform.position).WithY(0).normalized);
                Sfx.I.Play(Sfx.I.punch, 0.45f, 0.75f); Shake(0.12f);
            }
            if (tdT <= 0) tdE = null;
        }

        // ---------- подтягивание на уступ ----------
        const float MANTLE = 0.75f;
        Vector3 mFrom, mTo, mFwd, mEdge;
        void MantleCheck(float dt, Vector3 f, Vector2 move, bool jump, bool ground)
        {
            if (mantleT > 0)
            {
                mantleT -= dt; float u = 1 - Mathf.Max(0, mantleT) / MANTLE;
                float up = S(0, 0.55f, u), fw = S(0.4f, 1f, u);
                cc.enabled = false; vel = Vector3.zero;
                if (u < 0.55f) Pitch = Mathf.Lerp(Pitch, 32, Rt.Dt * 7); // взгляд на руки, хватающиеся за край
                transform.position = new Vector3(Mathf.Lerp(mFrom.x, mTo.x, fw), Mathf.Lerp(mFrom.y, mTo.y, up), Mathf.Lerp(mFrom.z, mTo.z, fw));
                if (mantleT <= 0) cc.enabled = true;
                return;
            }
            if (!ForceMantle && (tdT > 0 || Crouching || move.y < 0.3f || !(jump || (!ground && Keys.Held(Act.Jump))))) return;
            Vector3 feet = transform.position;
            if (!Physics.Raycast(feet + Vector3.up * 0.6f, f, out var wh, 0.75f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return;
            if (!Physics.Raycast(feet + f * (wh.distance + 0.35f) + Vector3.up * 2.5f, Vector3.down, out var th, 2.5f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return;
            float h = th.point.y - feet.y;
            if (h < 0.7f || h > 2.3f || th.normal.y < 0.7f) return;
            Vector3 to = th.point + Vector3.up * 0.05f;
            if (Physics.CheckCapsule(to + Vector3.up * 0.45f, to + Vector3.up * 1.5f, 0.3f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return; // наверху не встать
            mFrom = feet; mTo = to; mFwd = f; mantleT = MANTLE; inspT = 0; ForceMantle = false;
            mEdge = new Vector3(wh.point.x, th.point.y, wh.point.z);
            Sfx.I.Play(Sfx.I.step, 0.5f, 0.8f); Sfx.I.Play(Sfx.I.dash, 0.2f, 0.7f);
        }
        void MantleHands()
        {
            if (mantleT <= 0) return;
            float u = 1 - mantleT / MANTLE, hk = S(0, 0.12f, u) * (1 - S(0.7f, 1f, u));
            Vector3 r = Vector3.Cross(Vector3.up, mFwd);
            var rot = Quaternion.LookRotation((mFwd * 0.6f - Vector3.up * 0.8f).normalized, r);
            OverrideHand(bareL, mEdge - r * 0.25f + Vector3.up * 0.03f, rot, hk);
            OverrideHand(bareR, mEdge + r * 0.25f + Vector3.up * 0.03f, rot, hk);
        }

        // ---------- тело от первого лица ----------
        void BuildBody()
        {
            fpRoot = new GameObject("FpBody").transform; fpRoot.SetParent(transform, false);
            fpRoot.gameObject.layer = 9; fpRoot.localPosition = new Vector3(0, 0, -0.12f);
            fpBody = Body.Make(fpRoot, Body.CivShort, 1, new Color32(40, 230, 255, 255), new Color32(30, 30, 38, 255), new Color32(30, 36, 52, 255), false);
            // всё выше пояса (центр выше 1,05 м в позе покоя): грудь и живот в 10–40 см под глазами заслоняли бы обзор, руки и ноги
            foreach (var mr in fpBody.Torso.GetComponentsInChildren<MeshRenderer>(true))
                if (fpRoot.InverseTransformPoint(mr.bounds.center).y > 1.05f) upper.Add(mr);
            BodyVis(false);
        }
        readonly HashSet<MeshRenderer> upper = new HashSet<MeshRenderer>();
        // От первого лица видны ноги, таз и пояс; голова, грудь, живот и руки тела рисуются лишь в тени
        // (голова закрыла бы обзор изнутри, а руки у камеры свои). В катсцене видно всё.
        void BodyVis(bool full)
        {
            foreach (var mr in fpBody.Torso.GetComponentsInChildren<MeshRenderer>(true)) mr.shadowCastingMode = ShadowCastingMode.On;
            if (full) return;
            foreach (var t in new[] { fpBody.Head, fpBody.ShL, fpBody.ShR })
                foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true)) mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            // грудь, шея и плечи — только в тени: вблизи глаз они заполняли бы весь кадр
            foreach (var mr in fpBody.Torso.GetComponentsInChildren<MeshRenderer>(true))
                if (upper.Contains(mr)) mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        // В катсцене камера смотрит со стороны: тело Эхо видно целиком (торс и голова тоже), оружие у камеры игрока спрятано.
        bool fullBody, inCut;
        void SetFullBody(bool on)
        {
            if (fullBody == on) return; fullBody = on;
            BodyVis(on);
        }
        public void CutBody(float dt, bool ex)
        {
            inCut = true;
            ExoBody(0, 0, false); // в катсцене каркас показывают свои модели
            holder.gameObject.SetActive(false);
            bool on = !ex && !Dead && Cars.I.Driving == null && !Corp.On; // в «Корпорате» игрок — Молох, Эхо в кадре не нужен
            if (fpRoot.gameObject.activeSelf != on) fpRoot.gameObject.SetActive(on);
            SetFullBody(on);
            if (!on) return;
            bodyT += dt;
            fpRoot.localPosition = new Vector3(0, 0, -0.12f);
            fpBody.Crouch = 0;
            fpBody.Pose(bodyT, 0, 0, 0, 0, 0, 0);
        }
        void BodyUpdate(float dt, float hs, bool ex)
        {
            ExoBody(dt, hs, ex && !Dead && !Trailer.Active);
            SetFullBody(false);
            if (inCut) { inCut = false; holder.gameObject.SetActive(!ex); } // катсцена кончилась — оружие снова в руках
            bool on = !ex && !Dead && mantleT <= 0;
            if (fpRoot.gameObject.activeSelf != on) fpRoot.gameObject.SetActive(on);
            if (!on) return;
            bodyT += dt;
            // глаза над передним краем пояса: при взгляде вниз шагающие ноги выходят из-за него
            fpRoot.localPosition = new Vector3(0, 0, -0.1f);
            fpBody.Crouch = Mathf.MoveTowards(fpBody.Crouch, Crouching ? 1 : 0, dt * 5);
            fpBody.Pose(bodyT, Mathf.Clamp01(hs / 7.2f), Aiming ? 1 : 0, 0, 0, 0, hs * 0.45f);
        }

        // ---------- ноги каркаса от первого лица: «Атлант» и «Молох» ----------
        // Как и у Эхо: в кадре ноги и таз с шагом, корпус, голова и руки модели — только в тени (руки у камеры свои).
        Transform exoRoot; AtlasRig exoAtlas; MolokhBody exoMol; float exoPh;
        void BuildExoBody()
        {
            exoRoot = new GameObject("FpExo").transform; exoRoot.SetParent(transform, false);
            var a = new GameObject("Atlas").transform; a.SetParent(exoRoot, false); a.localPosition = new Vector3(0, 0, 0.25f); // ноги «Атланта» прямые — ставим их чуть впереди глаз, иначе они за нижним краем кадра
            exoAtlas = AtlasRig.Build(a);
            // Молох выше «Атланта» (4,2 м против 3,4 м капсулы игрока) — уменьшен, чтобы глаза были на уровне его шлема
            var m = new GameObject("Molokh").transform; m.SetParent(exoRoot, false); m.localPosition = new Vector3(0, 0, -0.3f); m.localScale = Vector3.one * 0.8f;
            exoMol = MolokhBody.Build(m);
            foreach (var t in new[] { exoAtlas.Torso, exoMol.Torso })
                foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true)) mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            // тёмная коробка таза «Атланта» сверху закрывает бёдра чёрным пятном — только тень
            foreach (Transform c in exoAtlas.Pelvis) if (c.TryGetComponent<MeshRenderer>(out var pr)) pr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            exoRoot.gameObject.SetActive(false);
        }
        public void ExoBody(float dt, float hs, bool on)
        {
            if (exoRoot == null) { if (!on) return; BuildExoBody(); }
            if (exoRoot.gameObject.activeSelf != on) exoRoot.gameObject.SetActive(on);
            if (!on) return;
            bool mol = Exo != null && Exo.Frame == 1;
            exoAtlas.Root.parent.gameObject.SetActive(!mol);
            exoMol.Root.parent.gameObject.SetActive(mol);
            bool fly = Exo != null && Exo.Flying;
            float walk = fly ? 0 : Mathf.Clamp01(hs / 6f);
            exoPh += dt * (2.2f + hs * 0.55f);
            if (mol) exoMol.Pose(exoPh / 6.5f, walk > 0.15f, false, false, 9);
            else exoAtlas.Pose(exoPh, walk, 0, 0, 0, Crouching ? 0.4f : 0, 4 * walk);
        }

        // ---------- мокрые руки и капли на оружии ----------
        readonly List<Transform>[] drops = new List<Transform>[5];
        static readonly float[] DROP_Y = { 0.058f, 0.062f, 0.054f, 0.037f, 0 };
        static readonly Vector2[] DROP_Z = { new Vector2(-0.08f, 0.12f), new Vector2(-0.1f, 0.14f), new Vector2(-0.05f, 0.4f), new Vector2(-0.15f, 0.4f), Vector2.zero };
        void BuildDrops()
        {
            var m = Mats.Plain(new Color32(150, 165, 180, 255), 0.98f, 0);
            for (int w = 0; w < 4; w++)
            {
                drops[w] = new List<Transform>();
                for (int i = 0; i < 7; i++)
                {
                    float s = Random.Range(0.0035f, 0.006f);
                    var d = Bit(guns[w], m, new Vector3(Random.Range(-0.012f, 0.012f), DROP_Y[w], Random.Range(DROP_Z[w].x, DROP_Z[w].y)), new Vector3(s, s * 0.55f, s * 1.3f), PrimitiveType.Sphere);
                    d.gameObject.SetActive(false); drops[w].Add(d);
                }
            }
        }
        void WetUpdate(float dt, bool bareOn)
        {
            float target = Atmos.I != null ? Atmos.I.Wetness : 0;
            wetK = Mathf.MoveTowards(wetK, target, dt / (target > wetK ? 6f : 30f)); // промокает за секунды, сохнет полминуты
            if (ForceWet >= 0) wetK = ForceWet;
            float sm = wetK * 0.6f;
            skinM.SetFloat("_SmoothnessRemapMin", sm); gloveM.SetFloat("_SmoothnessRemapMin", sm); sleeveM.SetFloat("_SmoothnessRemapMin", sm * 0.8f);
            for (int w = 0; w < 5; w++) gunMat[w].SetFloat("_Smoothness", Mathf.Lerp(PAINT_S[Paint[w]], 0.97f, wetK * 0.6f));
            if (Weapon >= 4 || drops[Weapon] == null) return;
            bool show = wetK > 0.3f && !bareOn;
            float lo = DROP_Z[Weapon].x, hi = DROP_Z[Weapon].y;
            for (int i = 0; i < drops[Weapon].Count; i++)
            {
                var d = drops[Weapon][i];
                if (d.gameObject.activeSelf != show) d.gameObject.SetActive(show);
                if (!show) continue;
                var p = d.localPosition; p.z -= dt * (0.004f + i * 0.0015f); // капли медленно сползают к рукояти
                if (p.z < lo) p = new Vector3(Random.Range(-0.012f, 0.012f), DROP_Y[Weapon], hi);
                d.localPosition = p;
            }
        }

        // ---------- окраски и брелоки (мастерская Калибра) ----------
        public readonly int[] Paint = new int[5], Charm = new int[5];
        public static readonly string[] PAINT_NAME = { "Заводская окраска", "Окраска «Хром»", "Окраска «Неоновый лак»", "Окраска «Ржавчина»", "Окраска «Арктика»" };
        static readonly Color32[] PAINT_C = { new Color32(36, 38, 44, 255), new Color32(190, 194, 202, 255), new Color32(200, 30, 120, 255), new Color32(110, 60, 35, 255), new Color32(215, 218, 222, 255) };
        static readonly float[] PAINT_S = { 0.55f, 0.92f, 0.8f, 0.3f, 0.45f }, PAINT_M = { 0.85f, 1f, 0.3f, 0.4f, 0f };
        public static readonly string[] CHARM_NAME = { "Без брелока", "Брелок «Неоновая кость»", "Брелок «Жетон Меридиана»", "Брелок «Кошка-маска»" };
        static readonly Vector3[] CHARM_AT = { new Vector3(-0.026f, -0.03f, -0.085f), new Vector3(-0.03f, -0.02f, -0.2f), new Vector3(-0.03f, -0.04f, -0.28f), new Vector3(-0.026f, -0.04f, -0.3f), new Vector3(0, -0.02f, -0.13f) };
        readonly Material[] gunMat = new Material[5];
        readonly Transform[] charmPivot = new Transform[5];
        readonly GameObject[,] charmVis = new GameObject[5, 4];
        Vector3 charmP, charmPrev; int charmW = -1;
        void BuildLooks()
        {
            var neonPink = Mats.Neon(new Color32(255, 45, 150, 255), 6); var gold = Mats.Plain(new Color32(200, 170, 80, 255), 0.85f, 1f);
            var white = Mats.Plain(new Color32(235, 235, 240, 255), 0.6f, 0); var cyan = Mats.Neon(new Color32(40, 230, 255, 255), 5);
            for (int w = 0; w < 5; w++)
            {
                gunMat[w] = new Material(Mats.DarkMetal);
                foreach (var mr in guns[w].GetComponentsInChildren<MeshRenderer>(true)) if (mr.sharedMaterial == Mats.DarkMetal) mr.sharedMaterial = gunMat[w];
                var pv = new GameObject("Charm").transform; pv.SetParent(guns[w], false); pv.localPosition = CHARM_AT[w];
                charmPivot[w] = pv;
                for (int c = 1; c < 4; c++)
                {
                    var v = new GameObject(CHARM_NAME[c]).transform; v.SetParent(pv, false);
                    Bit(v, Mats.Metal, new Vector3(0, -0.012f, 0), new Vector3(0.002f, 0.012f, 0.002f), PrimitiveType.Cylinder); // цепочка
                    if (c == 1) Bit(v, neonPink, new Vector3(0, -0.034f, 0), Vector3.one * 0.017f, PrimitiveType.Cube, 35, 45, 0);
                    else if (c == 2) Bit(v, gold, new Vector3(0, -0.036f, 0), new Vector3(0.026f, 0.0015f, 0.026f), PrimitiveType.Cylinder, 90, 0, 0);
                    else
                    {
                        Bit(v, white, new Vector3(0, -0.036f, 0), Vector3.one * 0.022f, PrimitiveType.Sphere);
                        Bit(v, white, new Vector3(-0.007f, -0.024f, 0), new Vector3(0.006f, 0.008f, 0.004f), PrimitiveType.Cube, 0, 0, 20);
                        Bit(v, white, new Vector3(0.007f, -0.024f, 0), new Vector3(0.006f, 0.008f, 0.004f), PrimitiveType.Cube, 0, 0, -20);
                        Bit(v, cyan, new Vector3(-0.004f, -0.034f, 0.01f), new Vector3(0.004f, 0.002f, 0.002f));
                        Bit(v, cyan, new Vector3(0.004f, -0.034f, 0.01f), new Vector3(0.004f, 0.002f, 0.002f));
                    }
                    charmVis[w, c] = v.gameObject;
                }
            }
            ApplyLooks();
        }
        public void ApplyLooks()
        {
            if (gunMat[0] == null) return;
            for (int w = 0; w < 5; w++)
            {
                int p = Mathf.Clamp(Paint[w], 0, PAINT_C.Length - 1); Paint[w] = p;
                gunMat[w].SetColor("_BaseColor", PAINT_C[p]); gunMat[w].SetFloat("_Smoothness", PAINT_S[p]); gunMat[w].SetFloat("_Metallic", PAINT_M[p]);
                Charm[w] = Mathf.Clamp(Charm[w], 0, 3);
                for (int c = 1; c < 4; c++) charmVis[w, c].SetActive(Charm[w] == c);
            }
            charmW = -1;
        }
        // брелок — маятник на цепочке: отстаёт от рывков оружия и раскачивается
        void CharmUpdate(float dt, bool bareOn)
        {
            if (bareOn || Charm[Weapon] == 0) { charmW = -1; return; }
            var pv = charmPivot[Weapon];
            Vector3 anchor = pv.position; const float L = 0.034f;
            if (charmW != Weapon) { charmW = Weapon; charmP = charmPrev = anchor + Vector3.down * L; }
            Vector3 v = (charmP - charmPrev) * 0.93f; charmPrev = charmP;
            charmP += v + Physics.gravity * dt * dt;
            Vector3 dir = charmP - anchor; if (dir.sqrMagnitude < 1e-8f) dir = Vector3.down;
            charmP = anchor + dir.normalized * L;
            pv.rotation = Quaternion.FromToRotation(Vector3.down, dir.normalized) * Quaternion.Euler(0, guns[Weapon].eulerAngles.y, 0);
        }
    }
}
