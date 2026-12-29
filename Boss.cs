using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Signal
{
    // Сценарий Молоха (перенос molokhUpdate / cutMolokhIntro / cutMolokhKill / takeMolokhBody):
    // надел «Атлант» → через 8 с прилетает транспорт и сбрасывает Молоха → бой → победа: голова отлетает,
    // корпус можно забрать; поражение: Молох со спины пробивает «Атлант» насквозь.
    public class Boss : MonoBehaviour
    {
        public static Boss I;
        public int Stage;              // 0 — не началось, 1 — транспорт в пути, 2 — бой, 3 — корпус лежит, 4 — корпус забран
        public Enemy Mol;
        public bool NearBody;
        float pendT;
        Vector3 dropP;
        Transform ship; float shipT = -1; Vector3 shipFrom, shipTo;
        Light shipLight;
        AudioSource shipSnd;
        // голова
        Transform head; Vector3 headV, headSpin; float headT = -1;
        // сцена поражения
        Transform kneel, fist; Material kneelGlow; float punchT = -1;
        readonly List<(Transform t, Vector3 v)> debris = new List<(Transform, Vector3)>();
        public bool SkipIntro;

        public void Setup()
        {
            I = this;
            ship = BuildShip(transform, out shipLight);
            ship.gameObject.SetActive(false);
        }

        // ---------- транспорт «Гелиоса»: тёмный конвертоплан с красными огнями ----------
        public static Transform BuildShip(Transform parent, out Light shipLight)
        {
            var r = new GameObject("Transport").transform; r.SetParent(parent, false);
            var hull = Mats.Plain(new Color32(24, 25, 30, 255), 0.6f, 0.8f); var dk = Mats.Plain(new Color32(10, 10, 12, 255), 0.4f, 0.5f);
            var red = Mats.Neon(new Color32(255, 40, 30, 255), 40); var jet = Mats.UnlitAdd(new Color32(255, 150, 70, 255), 12);
            Body.Part(r, hull, new Vector3(0, 0, 0), new Vector3(4.2f, 1.8f, 11));
            Body.Part(r, hull, new Vector3(0, 0.9f, -1), new Vector3(3.2f, 0.8f, 7));
            Body.Part(r, dk, new Vector3(0, 0.2f, 5.4f), new Vector3(3, 1.1f, 1.2f)).localRotation = Quaternion.Euler(-14, 0, 0);
            Body.Part(r, Mats.Neon(new Color32(255, 60, 40, 255), 6), new Vector3(0, 0.45f, 5.9f), new Vector3(2.2f, 0.3f, 0.05f));
            Body.Part(r, dk, new Vector3(0, -1.0f, 0), new Vector3(3, 0.3f, 4)); // открытый люк
            for (int s = -1; s <= 1; s += 2)
            {
                Body.Part(r, hull, new Vector3(s * 3.6f, 0.2f, 0.5f), new Vector3(3.2f, 0.25f, 2.6f));
                Body.Part(r, dk, new Vector3(s * 5.4f, 0, 0.5f), new Vector3(1.6f, 1.6f, 3.2f));
                Body.Part(r, jet, new Vector3(s * 5.4f, -0.85f, 0.5f), new Vector3(1.2f, 0.08f, 2.6f));
                Body.Part(r, red, new Vector3(s * 6.25f, 0.2f, 0.5f), new Vector3(0.12f, 0.12f, 0.12f));
                Body.Part(r, hull, new Vector3(s * 1.2f, 0.4f, -6.2f), new Vector3(0.2f, 1.8f, 1.6f)).localRotation = Quaternion.Euler(0, 0, s * 20);
            }
            shipLight = Atmos.MakeLight(r, LightType.Spot, new Color(1f, 0.3f, 0.25f), 9000, 90);
            shipLight.transform.localPosition = new Vector3(0, -1.2f, 0);
            shipLight.transform.localRotation = Quaternion.Euler(90, 0, 0);
            shipLight.spotAngle = 40;
            return r;
        }

        public void Reset()
        {
            if (Mol) Destroy(Mol.gameObject);
            Mol = null; Stage = 0; pendT = 0; shipT = -1; ship.gameObject.SetActive(false);
            if (head) Destroy(head.gameObject); headT = -1;
        }

        // Найти открытое место в 14–20 м от игрока.
        static readonly Vector3 WAREHOUSE_ROAD = new Vector3(60, 0, 28); // дорога напротив ворот склада (x = 60 — середина проезжей части)
        Vector3 FindDrop()
        {
            Vector3 pp = Player.I.transform.position;
            for (int k = 0; k < 60; k++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(14f, 20f);
                var p = new Vector3(Mathf.Clamp(pp.x + Mathf.Sin(a) * r, 6, 594), 0, Mathf.Clamp(pp.z + Mathf.Cos(a) * r, 6, 594));
                if (!Physics.CheckCapsule(p + Vector3.up * 1.2f, p + Vector3.up * 80, 1.4f, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return p;
            }
            return pp + Vector3.forward * 15;
        }

        public void StartEvent(float delay = 8, Vector3? at = null)
        {
            Stage = 1; pendT = delay;
            // «Атлант» только что забран со склада «Гелиос-Арм» — Молох падает на дорогу у ворот склада, а не внутрь двора
            dropP = at ?? ((Player.I.transform.position - Exo.P_EXO).WithY(0).magnitude < 50 ? WAREHOUSE_ROAD : FindDrop());
            Hud.I.Note("«Гелиос» отследил угнанный «Атлант». За тобой выслали Молоха");
        }
        public void Drop()
        {
            Mol = Enemy.Spawn(EType.Molokh, dropP + Vector3.up * 66, 60, transform);
            Mol.Alert(Player.I.transform.position);
            Stage = 2;
        }

        public void MolokhLanded(Enemy e)
        {
            if (SkipIntro) return;
            Vector3 m = e.transform.position, pp = Player.I.transform.position;
            Vector3 f = new Vector3(pp.x - m.x, 0, pp.z - m.z).normalized, sd = new Vector3(f.z, 0, -f.x);
            e.Yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            Cut.I.Play(new List<Cut.Shot>
            {
                new Cut.Shot(4.5f, m + f * 9 + sd * 4 + Vector3.up * 0.6f, m + Vector3.up * 2.6f, m + f * 7 + sd * 2 + Vector3.up * 0.4f, m + Vector3.up * 3.1f, "Молох",
                    "Корпус «Атланта» — собственность «Гелиоса». Его вернут на склад. Тебя — спишут."),
                new Cut.Shot(4.5f, m + f * 4.6f + sd * 1.6f + Vector3.up * 3.1f, m + f * 0.5f + Vector3.up * 3.25f, m + f * 3.9f + sd * 0.9f + Vector3.up * 3.25f, m + f * 0.5f + Vector3.up * 3.35f, "Молох",
                    "Я последний взыскатель. После меня долгов не остаётся. Как и должников."),
            }, null);
        }

        public void MolokhDied(Enemy e)
        {
            Stage = 3;
            // голова отрывается и, кувыркаясь, летит прочь от игрока
            var mbHead = e.MB.Head;
            head = mbHead; head.SetParent(transform, true);
            Vector3 away = new Vector3(e.transform.position.x - Player.I.transform.position.x + 0.01f, 0, e.transform.position.z - Player.I.transform.position.z).normalized;
            headV = away * 7 + new Vector3(Random.Range(-2f, 2f), 11, Random.Range(-2f, 2f));
            headSpin = new Vector3(Random.Range(-500f, 500f), Random.Range(-300f, 300f), Random.Range(-500f, 500f));
            headT = 0;
            e.MB.Stump.gameObject.SetActive(true);
            Fx.I.Sparks(head.position + Vector3.up * 1.2f, Vector3.up, 60);
            Sfx.I.Play(Sfx.I.kill, 0.8f, 0.6f);
            Fx.I.Explode(e.Center + Vector3.up * 1.5f, 0.1f, 0, false, false);
            Fx.I.Wreck(e.MB.Chest.position, 1.2f, e.MB.Chest); // огонь на груди корпуса и падает вместе с ним
            Player.I.Shake(0.7f);
            Hud.I.Note("МОЛОХ УНИЧТОЖЕН. Его корпус уцелел — подойди и забери его (F)");
        }

        // Игрок погиб в бою с Молохом: вместо обычной смерти — сцена. true — смерть перехвачена.
        public bool InterceptDeath()
        {
            if (Stage != 2 || Mol == null || Mol.Dead) return false;
            KillScene();
            return true;
        }

        void Update()
        {
            if (Menu.Paused) return;
            float dt = Mathf.Min(Rt.Dt, 0.05f), gdt = Time.deltaTime;
            var ex = Exo.I; var pl = Player.I;
            if (Stage == 0 && Story.I.Stage != 7 && ex != null && ex.Owned && ex.Worn && ex.Frame == 0 && !Cut.Playing) StartEvent();
            if (Stage == 1)
            {
                pendT -= gdt;
                if (pendT < 3.5f && shipT < 0)
                {
                    shipT = 0; ship.gameObject.SetActive(true);
                    if (shipSnd == null) shipSnd = Sfx.I.Loop(Sfx.I.hover, ship, 1, 25);
                    shipSnd.pitch = 0.45f; shipSnd.Play();
                    Sfx.I.Play(Sfx.I.alarm, 0.5f, 0.5f);
                    shipTo = dropP + Vector3.up * 70;
                    shipFrom = shipTo + (shipTo - pl.transform.position).WithY(0).normalized * 160 + Vector3.up * 20;
                }
                if (pendT <= 0) Drop();
            }
            if (shipT >= 0)
            {
                shipT += gdt;
                Vector3 p;
                if (shipT < 3.5f) p = Vector3.Lerp(shipFrom, shipTo, 1 - Mathf.Pow(1 - shipT / 3.5f, 3));
                else p = shipTo + new Vector3(0, (shipT - 4.5f) * (shipT - 4.5f) * 4 * (shipT > 4.5f ? 1 : 0), 0) + (shipTo - shipFrom).normalized * Mathf.Max(0, shipT - 4.5f) * 25;
                Vector3 vel = (p - ship.position);
                ship.position = p;
                if (vel.WithY(0).sqrMagnitude > 1e-4f) ship.rotation = Quaternion.Slerp(ship.rotation, Quaternion.LookRotation(vel.WithY(0)), gdt * 3);
                if (shipT > 12) { shipT = -1; ship.gameObject.SetActive(false); }
            }
            if (headT >= 0 && head) // голова: летит, кувыркается, катится по асфальту
            {
                headT += gdt; headV.y -= 20 * gdt;
                head.position += headV * gdt;
                head.Rotate(headSpin * gdt, Space.World);
                if (head.position.y < -0.9f) { var hp = head.position; hp.y = -0.9f; head.position = hp; headV.y *= -0.35f; headV.x *= 0.7f; headV.z *= 0.7f; headSpin *= 0.6f; }
                if (headT < 1.5f && Random.value < 0.5f) Fx.I.Sparks(head.TransformPoint(new Vector3(0, 1.0f, 0)), Vector3.up, 2);
            }
            NearBody = Stage == 3 && Mol != null && (pl.transform.position - Mol.transform.position).WithY(0).magnitude < 5.5f && !Cut.Playing;
            if (NearBody && pl.Locked && Keyboard.current != null && Keys.Down(Act.Use)) TakeBody();
            if (punchT >= 0) KillSceneFx(dt);
        }

        public void TakeBody()
        {
            Vector3 m = Mol.transform.position, pp = Player.I.transform.position;
            Vector3 f = new Vector3(pp.x - m.x, 0, pp.z - m.z).normalized, sd = new Vector3(f.z, 0, -f.x);
            Cut.I.Play(new List<Cut.Shot>
            {
                new Cut.Shot(5.5f, m + f * 3 + sd * 2 + Vector3.up * 2.6f, m + Vector3.up * 0.6f, m + f * 2 + sd * 3 + Vector3.up * 3.2f, m + Vector3.up * 0.4f, "ДЕКА",
                    "БОЕВОЙ КОРПУС «МОЛОХ». ГОЛОВНОЙ МОДУЛЬ ОТСУТСТВУЕТ. ПРОТОКОЛ ПРИВЯЗКИ: ВЛАДЕЛЕЦ УНИЧТОЖЕН — ПЕРЕДАЧА РАЗРЕШЕНА.", Cut.FX_FADEIN),
                Cut.Shot.Black(5, "НЕЙРОСОПРЯЖЕНИЕ", "ЧУЖОЙ КОРПУС ПОМНИТ ЧУЖИЕ ДВИЖЕНИЯ. ПАЛЕЦ САМ ИЩЕТ СПУСК. ТЕПЕРЬ ЭТО ТВОЙ СПУСК.", Cut.FX_GLITCH),
                Cut.Shot.Black(4.5f, "", "ПОЛУЧЕНО: БОЕВОЙ КОРПУС «МОЛОХ»"),
            }, () =>
            {
                Stage = 4; Exo.I.Owned2 = true;
                if (Mol) Destroy(Mol.gameObject); Mol = null;
                Hud.I.Note("B — сменить корпус: «Атлант» или «Молох» (пулемёт и ракетный залп)");
                Save.Write();
            });
        }

        // ---------- Сцена поражения: «Атлант» на коленях, Молох со спины пробивает его насквозь ----------
        Vector3 kStart, kMid, kEnd, kFeet; float kYaw;
        void KillScene()
        {
            var pl = Player.I;
            Vector3 pp = pl.transform.position; pp.y = 0;
            float py = pl.Yaw;
            Vector3 X = new Vector3(Mathf.Cos(py * Mathf.Deg2Rad), 0, -Mathf.Sin(py * Mathf.Deg2Rad)), Z = new Vector3(Mathf.Sin(py * Mathf.Deg2Rad), 0, Mathf.Cos(py * Mathf.Deg2Rad));
            kFeet = pp; kYaw = py;
            kStart = pp - Z * 9.0f - X * 3.0f;
            kMid = pp - Z * 4.5f - X * 1.0f;
            kEnd = pp - Z * 1.55f + X * 1.04f; // правая (ударная) рука Молоха ровно по центру каркаса
            if (Exo.I.Worn) Exo.I.Toggle();
            kneel = BuildKneeling(pp, py);
            Mol.Scripted = true; Mol.ScriptedWalk = true;
            Mol.Teleport(kStart); Mol.Yaw = py;
            punchT = -1;
            Vector3 up = Vector3.up;
            Cut.I.Play(new List<Cut.Shot>
            {
                new Cut.Shot(5.0f, pp + Z * 7.5f + X * 7.0f + up * 3.2f, pp - Z * 2.5f + up * 1.9f, pp + Z * 6.4f + X * 6.2f + up * 3.0f, pp - Z * 1.8f + up * 2.0f, "Молох",
                    "Лимит исчерпан. Корпус больше не слушается тебя — он слушается владельца.", Cut.FX_FADEIN),
                new Cut.Shot(2.8f, pp + X * 8.0f - Z * 5.5f + up * 3.4f, pp - Z * 0.9f + up * 2.0f, pp + X * 7.4f - Z * 5.0f + up * 3.2f, pp - Z * 0.8f + up * 1.9f, "Молох", "Списать."),
                new Cut.Shot(2.6f, pp + Z * 7.2f + X * 2.2f + up * 1.6f, pp + up * 1.6f, pp + Z * 6.4f + X * 1.8f + up * 1.5f, pp + up * 1.65f, "", ""),
                Cut.Shot.Black(4.5f, "ГЕЛИОС КРЕДИТ", "ДОЛЖНИК № 7731 СПИСАН. КОРПУС «АТЛАНТ» ВОЗВРАЩЁН. ОСТАТОЧНЫЙ СИГНАЛ: НЕ ОБНАРУЖЕН.", Cut.FX_GLITCH),
            }, () =>
            {
                if (kneel) Destroy(kneel.gameObject);
                foreach (var d in debris) if (d.t) Destroy(d.t.gameObject);
                debris.Clear(); punchT = -1;
                Reset();
                Player.I.Die();
            }, KillTick);
        }
        void KillTick(int i, float t)
        {
            if (Mol == null) return;
            if (i == 0) // подход со спины
            {
                float u = Mathf.Clamp01(t / 4.6f);
                Vector3 a = u < 0.5f ? kStart : kMid, b = u < 0.5f ? kMid : kEnd;
                float v = u < 0.5f ? u / 0.5f : (u - 0.5f) / 0.5f;
                Vector3 np = Vector3.Lerp(a, b, v), d = np - Mol.transform.position;
                if (d.sqrMagnitude > 1e-6f) Mol.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Mol.Teleport(np); Mol.ScriptedWalk = u < 1;
                if (u >= 1) Mol.Yaw = kYaw;
                Mol.ForcedArm[0] = Mol.ForcedArm[1] = 999;
            }
            else
            {
                Mol.Teleport(kEnd); Mol.Yaw = kYaw; Mol.ScriptedWalk = false;
                if (i == 1)
                {
                    if (t < 1.2f) Mol.ForcedArm[0] = 40 * (t / 1.2f);                           // медленный замах
                    else if (t < 1.4f) Mol.ForcedArm[0] = 40;                                   // пауза
                    else Mol.ForcedArm[0] = 40 - 105 * Mathf.Clamp01((t - 1.4f) / 0.12f);       // удар насквозь
                    Mol.ForcedArm[1] = -20;
                    if (t >= 1.52f && punchT < 0) Impact();
                }
                else { Mol.ForcedArm[0] = -65; Mol.ForcedArm[1] = -20; }
            }
        }
        void Impact()
        {
            punchT = 0;
            Player.I.Shake(0.7f);
            kneelGlow.SetVector("_EmissiveColor", Vector4.zero); // огни каркаса гаснут
            if (pilotHead) pilotHead.localRotation = Quaternion.Euler(58, 0, 0);
            var dk = Mats.Plain(new Color32(58, 58, 63, 255), 0.6f, 0.9f); var red = Mats.Plain(new Color32(120, 30, 26, 255), 0.5f, 0.3f);
            for (int k = 0; k < 14; k++)
            {
                var d = Body.Part(transform, k % 3 == 0 ? red : dk, kneel.TransformPoint(new Vector3(0, 1.45f, 0.4f)), new Vector3(0.12f, 0.08f, 0.1f) * Random.Range(0.8f, 1.8f));
                d.SetParent(transform, true);
                float a = k * 0.63f, sp = 2 + (k % 3);
                debris.Add((d, kneel.TransformDirection(new Vector3(Mathf.Sin(a) * 0.5f * sp, sp, sp * 1.4f))));
            }
        }
        void KillSceneFx(float dt)
        {
            punchT += dt;
            float out01 = Mathf.Clamp01(punchT / 0.08f);
            if (fist) { fist.gameObject.SetActive(true); fist.localPosition = new Vector3(0, 0, 0.85f * out01); }
            for (int k = 0; k < debris.Count; k++)
            {
                var (t, v) = debris[k];
                if (!t) continue;
                v.y -= 10 * dt; t.position += v * dt; t.Rotate(300 * dt, 200 * dt, 0);
                if (t.position.y < 0.05f) { var p = t.position; p.y = 0.05f; t.position = p; v = Vector3.zero; }
                debris[k] = (t, v);
            }
            if (Random.value < 0.5f && kneel) Fx.I.Sparks(kneel.TransformPoint(new Vector3(Random.Range(-0.3f, 0.3f), 1.45f, 0.42f)), kneel.forward, 3);
        }

        Transform pilotHead;
        // «Атлант» на коленях с пилотом в кабине (drawKneelingAtlas) и кулак Молоха, спрятанный внутри корпуса.
        Transform BuildKneeling(Vector3 p, float yaw)
        {
            var arm = Mats.Plain(new Color32(40, 40, 45, 255), 0.55f, 0.85f); var edge = Mats.Plain(new Color32(64, 64, 70, 255), 0.65f, 0.9f);
            var dk = Mats.Plain(new Color32(20, 20, 24, 255), 0.45f, 0.6f); var pist = Mats.Plain(new Color32(120, 122, 130, 255), 0.85f, 1f);
            kneelGlow = new Material(Mats.Neon(new Color32(255, 50, 36, 255), 22));
            var gl = kneelGlow;
            var root = new GameObject("KneelingAtlas").transform; root.SetParent(transform, false);
            root.position = p; root.rotation = Quaternion.Euler(0, yaw, 0);
            var r = new GameObject("Lean").transform; r.SetParent(root, false); r.localRotation = Quaternion.Euler(6, 0, 0);
            System.Func<Transform, Material, float, float, float, float, float, float, Transform> C = (par, m, x, y, z, sx, sy, sz) => Body.Part(par, m, new Vector3(x, y, z), new Vector3(sx, sy, sz));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float x = sgn * 0.42f;
                C(r, arm, x, 0.9f, 0.18f, 0.38f, 0.95f, 0.44f);
                C(r, edge, x + sgn * 0.21f, 0.9f, 0.18f, 0.05f, 0.6f, 0.34f);
                C(r, dk, x, 0.3f, 0.3f, 0.44f, 0.34f, 0.52f);
                C(r, arm, x, 0.22f, -0.42f, 0.34f, 0.4f, 1.05f);
                C(r, edge, x, 0.44f, -0.42f, 0.28f, 0.06f, 0.8f);
                C(r, dk, x, 0.16f, -1.08f, 0.44f, 0.28f, 0.42f);
            }
            var u = new GameObject("Upper").transform; u.SetParent(r, false); u.localPosition = new Vector3(0, -0.95f, 0);
            C(u, dk, 0, 2.3f, 0, 1.1f, 0.34f, 0.56f);
            C(u, arm, 0, 3.2f, -0.46f, 0.3f, 1.8f, 0.3f);
            for (int k = 0; k < 4; k++) C(u, edge, 0, 2.6f + k * 0.42f, -0.62f, 0.5f, 0.12f, 0.1f);
            C(u, dk, 0, 3.0f, -0.82f, 0.72f, 0.82f, 0.36f);
            C(u, gl, 0, 3.0f, -1.005f, 0.5f, 0.56f, 0.02f);
            C(u, edge, -0.46f, 3.1f, 0.1f, 0.08f, 1.5f, 0.08f); C(u, edge, 0.46f, 3.1f, 0.1f, 0.08f, 1.5f, 0.08f);
            C(u, edge, 0, 3.88f, 0.1f, 1.0f, 0.08f, 0.08f);
            C(u, dk, 0, 3.0f, -0.24f, 0.7f, 1.2f, 0.12f);
            C(u, dk, 0, 2.52f, 0.02f, 0.72f, 0.12f, 0.5f);
            C(u, gl, -0.18f, 3.1f, -0.17f, 0.06f, 0.9f, 0.02f); C(u, gl, 0.18f, 3.1f, -0.17f, 0.06f, 0.9f, 0.02f);
            C(u, arm, 0, 3.72f, -0.2f, 0.36f, 0.26f, 0.2f);
            C(u, gl, 0, 3.72f, -0.09f, 0.14f, 0.08f, 0.02f);
            C(u, arm, 0, 2.74f, 0.3f, 0.9f, 0.3f, 0.1f);
            C(u, gl, 0, 2.74f, 0.36f, 0.5f, 0.05f, 0.02f);
            // пилот
            var jacket = Mats.Plain(new Color32(40, 42, 60, 255), 0.4f, 0); var skin = Mats.Plain(new Color32(196, 160, 138, 255), 0.35f, 0); var hair = Mats.Plain(new Color32(20, 20, 26, 255), 0.3f, 0);
            C(u, jacket, 0, 3.0f, -0.06f, 0.42f, 0.56f, 0.26f);
            C(u, jacket, -0.27f, 2.92f, 0.04f, 0.12f, 0.44f, 0.14f); C(u, jacket, 0.27f, 2.92f, 0.04f, 0.12f, 0.44f, 0.14f);
            C(u, Mats.Plain(new Color32(30, 30, 40, 255), 0.3f, 0), -0.12f, 2.62f, 0.26f, 0.16f, 0.14f, 0.44f); C(u, Mats.Plain(new Color32(30, 30, 40, 255), 0.3f, 0), 0.12f, 2.62f, 0.26f, 0.16f, 0.14f, 0.44f);
            C(u, skin, 0, 3.36f, -0.06f, 0.12f, 0.08f, 0.12f);
            pilotHead = new GameObject("PilotHead").transform; pilotHead.SetParent(u, false); pilotHead.localPosition = new Vector3(0, 3.4f, -0.06f);
            C(pilotHead, skin, 0, 0.12f, 0, 0.21f, 0.25f, 0.22f);
            C(pilotHead, hair, 0, 0.23f, -0.02f, 0.23f, 0.08f, 0.25f);
            C(pilotHead, hair, 0, 0.14f, -0.11f, 0.23f, 0.2f, 0.06f);
            C(u, Mats.Neon(new Color32(40, 230, 255, 255), 10), 0, 3.3f, 0.07f, 0.26f, 0.03f, 0.02f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float sx = sgn * 1.72f;
                C(u, dk, sx - sgn * 0.75f, 3.5f, -0.2f, 0.7f, 0.4f, 0.5f);
                C(u, arm, sx, 3.62f, 0, 1.5f, 1.3f, 1.56f);
                C(u, edge, sx, 4.36f, 0, 1.2f, 0.2f, 1.3f).localRotation = Quaternion.Euler(0, 0, -sgn * 9f);
                C(u, edge, sx + sgn * 0.8f, 3.66f, 0, 0.16f, 1.1f, 1.36f).localRotation = Quaternion.Euler(0, 0, sgn * 7f);
                C(u, edge, sx, 3.7f, 0.82f, 1.2f, 1.0f, 0.12f).localRotation = Quaternion.Euler(-6, 0, 0);
                C(u, gl, sx, 3.74f, 0.9f, 0.1f, 0.7f, 0.02f);
                // рука опущена вперёд, кулак почти касается асфальта
                var a = new GameObject("Arm").transform; a.SetParent(u, false); a.localPosition = new Vector3(sx, 2.86f, 0); a.localRotation = Quaternion.Euler(-50, 0, 0);
                float fx = sgn * 1.92f - sx;
                C(a, pist, 0, 0, 0, 0.7f, 0.3f, 0.7f);
                C(a, dk, 0, -0.2f, 0, 0.56f, 0.16f, 0.56f);
                C(a, arm, fx, -1.12f, 0.1f, 1.34f, 1.8f, 1.5f);
                C(a, edge, fx + sgn * 0.72f, -1.08f, 0.1f, 0.14f, 1.5f, 1.2f);
                C(a, edge, fx, -1.0f, 0.9f, 1.0f, 1.3f, 0.12f);
                C(a, gl, fx, -1.84f, 0.88f, 1.1f, 0.1f, 0.02f);
                C(a, dk, fx, -2.24f, 0.14f, 0.9f, 0.5f, 0.8f);
                for (int k = 0; k < 4; k++) C(a, edge, fx - 0.33f + k * 0.22f, -2.62f, 0.36f, 0.18f, 0.36f, 0.22f);
            }
            // кулак Молоха: выходит из груди после удара
            var fr = new GameObject("FistRoot").transform; fr.SetParent(r, false); fr.localPosition = new Vector3(0, 1.45f, 0.35f);
            fist = new GameObject("Fist").transform; fist.SetParent(fr, false);
            var marm = Mats.Plain(new Color32(30, 32, 38, 255), 0.55f, 0.85f); var mpl = Mats.Plain(new Color32(52, 54, 62, 255), 0.6f, 0.85f); var mdk = Mats.Plain(new Color32(12, 12, 15, 255), 0.45f, 0.6f);
            C(fist, marm, 0, 0, -0.7f, 0.52f, 0.5f, 1.4f);
            C(fist, mpl, 0, 0.27f, -0.35f, 0.4f, 0.05f, 0.5f);
            C(fist, mdk, 0, 0, 0.22f, 0.6f, 0.48f, 0.46f);
            for (int k = 0; k < 4; k++) C(fist, mpl, -0.2f + k * 0.135f, -0.1f, 0.46f, 0.11f, 0.2f, 0.08f);
            var torn = Mats.Plain(new Color32(58, 58, 63, 255), 0.6f, 0.9f);
            C(fist, torn, -0.42f, 0.3f, -0.01f, 0.3f, 0.12f, 0.06f); C(fist, torn, 0.4f, -0.28f, -0.01f, 0.26f, 0.1f, 0.06f);
            fist.gameObject.SetActive(false);
            return root;
        }
    }
}
