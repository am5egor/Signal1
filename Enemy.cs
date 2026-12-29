using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Signal
{
    public enum EType { Thug, Gunner, Brute, Drone, Turret, Guard, Collector, Molokh, Cop, Elite, Madman, Interceptor } // порядок = порядок ED

    public struct EDef
    {
        public string name; public float hp, dmg, cd, range, speed, acc; public bool mech; public float scale; public int burst;
        public Color32 body, accent;
    }

    // Враги: характеристики и поведение перенесены из game.h (enemyUpdate / enemyShoot).
    public class Enemy : MonoBehaviour
    {
        public static readonly EDef[] ED =
        {
            new EDef { name = "Ржавый", hp = 60, dmg = 7, cd = 0.75f, range = 30, speed = 3.2f, acc = 0.55f, scale = 1, body = new Color32(90, 60, 40, 255), accent = new Color32(255, 140, 40, 255) },
            new EDef { name = "Стрелок", hp = 80, dmg = 5, cd = 0.13f, range = 32, speed = 3.0f, acc = 0.42f, scale = 1, burst = 5, body = new Color32(70, 70, 50, 255), accent = new Color32(255, 220, 60, 255) },
            new EDef { name = "Громила", hp = 170, dmg = 22, cd = 1.0f, range = 26, speed = 4.8f, acc = 1, scale = 1.2f, body = new Color32(80, 40, 40, 255), accent = new Color32(255, 60, 60, 255) },
            new EDef { name = "Дрон", hp = 45, dmg = 5, cd = 0.28f, range = 30, speed = 5, acc = 0.45f, mech = true, scale = 1, burst = 3, body = new Color32(60, 60, 70, 255), accent = new Color32(255, 60, 60, 255) },
            new EDef { name = "Турель", hp = 130, dmg = 6, cd = 0.12f, range = 38, speed = 0, acc = 0.5f, mech = true, scale = 1, burst = 8, body = new Color32(50, 54, 64, 255), accent = new Color32(255, 60, 60, 255) },
            new EDef { name = "Охранник «Гелиос»", hp = 105, dmg = 9, cd = 0.5f, range = 34, speed = 3.3f, acc = 0.6f, scale = 1, body = new Color32(40, 44, 60, 255), accent = new Color32(255, 220, 60, 255) },
            // Молох — личный палач «Гелиоса», полностью стальное тело. Приходит за угнанным «Атлантом».
            // Коллектор — главный взыскатель «Гелиоса», страж архива (финальный бой сюжета)
            new EDef { name = "Коллектор", hp = 1500, dmg = 11, cd = 0.15f, range = 45, speed = 3.4f, acc = 0.5f, scale = 1.6f, burst = 10, body = new Color32(30, 30, 36, 255), accent = new Color32(255, 220, 60, 255) },
            new EDef { name = "Молох", hp = 3400, dmg = 15, cd = 0.09f, range = 60, speed = 4.6f, acc = 0.62f, scale = 1.9f, burst = 12, body = new Color32(40, 40, 46, 255), accent = new Color32(255, 40, 30, 255) },
            // патруль «Гелиоса» при розыске
            new EDef { name = "Патрульный дрон", hp = 75, dmg = 6, cd = 0.25f, range = 38, speed = 6.5f, acc = 0.5f, mech = true, scale = 1, burst = 3, body = new Color32(30, 40, 90, 255), accent = new Color32(40, 230, 255, 255) },
            // ОКВ — отдел крайнего взыскания: элитный отряд при максимальном розыске
            new EDef { name = "Оперативник ОКВ", hp = 420, dmg = 14, cd = 0.11f, range = 55, speed = 5.2f, acc = 0.7f, scale = 1.15f, burst = 6, body = new Color32(22, 24, 32, 255), accent = new Color32(235, 240, 255, 255) },
            // Кибербезумец — человек, которого свели с ума импланты; поведение задаёт Variant: 0 стрелок, 1 рывок, 2 взломщик, 3 громила
            new EDef { name = "Кибербезумец", hp = 900, dmg = 9, cd = 0.12f, range = 45, speed = 5.0f, acc = 0.55f, scale = 1.1f, burst = 3, body = new Color32(60, 50, 60, 255), accent = new Color32(255, 60, 200, 255) },
            // перехватчик «Гелиоса»: летающая машина погони при розыске
            new EDef { name = "Перехватчик «Гелиоса»", hp = 320, dmg = 7, cd = 0.16f, range = 70, speed = 40, acc = 0.4f, mech = true, scale = 1, burst = 6, body = new Color32(20, 24, 40, 255), accent = new Color32(60, 140, 255, 255) },
        };
        public bool Fly => T == EType.Drone || T == EType.Cop;
        public int Variant; public bool Pacified;
        public float Burn, BurnDps, Blind, FriendT; float burnAcc;
        public bool IsMolokh => T == EType.Molokh;
        // Каким оружием стреляет враг — по нему выбирается звук выстрела.
        public Sfx.G GunSnd => T switch
        {
            EType.Thug => Sfx.G.Handgun,
            EType.Gunner or EType.Madman => Sfx.G.Smg,
            EType.Brute => Sfx.G.Shotgun,
            EType.Drone or EType.Turret or EType.Cop or EType.Interceptor => Sfx.G.Drone,
            EType.Collector => Sfx.G.Hmg,
            EType.Molokh => Sfx.G.Cannon,
            _ => Sfx.G.Carbine, // охрана «Гелиоса», ОКВ
        };
        float GunPitch => (T == EType.Turret || T == EType.Interceptor ? 0.85f : T == EType.Elite ? 0.92f : 1) * Random.Range(0.96f, 1.04f);
        MolokhBody mb;
        public MolokhBody MB => mb;
        public void Teleport(Vector3 p) { if (cc) cc.enabled = false; transform.position = p; if (cc && !Dead) cc.enabled = true; }
        public void ForceSalvo() { wanderT = 0; }
        public bool Phase2, Landed = true;
        float chargeT, chargeCd = 5, salvoT = 99;
        public float[] ForcedArm = { 999, 999 }; // катсцены: углы рук Молоха
        public bool Scripted; // катсцена управляет положением
        public bool ScriptedWalk;
        public static readonly List<Enemy> All = new List<Enemy>();
        public static bool Frozen; // для тестовых снимков: позы без ИИ
        public const int Layer = 8;
        public static int WorldMask => 1 << 0;

        public EType T; public EDef D; public int Group; public string Name;
        public float Hp, MaxHp; public bool Dead; public int State; public float Detect;
        public float Yaw;
        bool sees; float seeT, lost, cd, strafeT, wanderT, stun, anim, flinch, deadT, aimBlend, blockT;
        int burst, strafeDir;
        Vector3 home, goal, last, avoid;
        CharacterController cc;
        float vy;
        Body body;
        Transform droneRoot, turretHead, muzzle;
        Vector3 fallDir, deadPos;
        bool pooled;

        public static Enemy Spawn(EType t, Vector3 p, int group, Transform parent)
        {
            var go = new GameObject(t.ToString());
            go.transform.SetParent(parent, false);
            go.layer = Layer;
            var e = go.AddComponent<Enemy>();
            e.Init(t, p, group);
            All.Add(e);
            return e;
        }

        void Init(EType t, Vector3 p, int group)
        {
            T = t; D = ED[(int)t]; Group = group; Name = D.name;
            Hp = MaxHp = D.hp;
            Yaw = Random.Range(0, 360f);
            cd = Random.Range(0.3f, 1.2f);
            float s = D.scale;
            if (Fly) p.y = Mathf.Max(p.y, 3.2f);
            // позиция до создания коллайдера, иначе CharacterController остаётся в начале координат
            transform.position = p;
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            if (t == EType.Interceptor)
            {
                var bc = gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.7f, 0); bc.size = new Vector3(2.0f, 1.2f, 4.6f);
                BuildInterceptor(transform);
            }
            else if (Fly)
            {
                var sc = gameObject.AddComponent<SphereCollider>(); sc.radius = 0.45f;
                droneRoot = BuildDrone(transform);
            }
            else if (t == EType.Turret)
            {
                var bc = gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.75f, 0); bc.size = new Vector3(0.9f, 1.5f, 0.9f);
                BuildTurret(transform);
            }
            else if (t == EType.Molokh)
            {
                cc = gameObject.AddComponent<CharacterController>();
                cc.height = 4.2f; cc.radius = 0.95f; cc.center = new Vector3(0, 2.1f, 0);
                cc.stepOffset = 0.5f; cc.skinWidth = 0.06f;
                mb = MolokhBody.Build(transform);
                muzzle = mb.Muzzle;
                Landed = p.y < 1;
            }
            else
            {
                cc = gameObject.AddComponent<CharacterController>();
                cc.height = 1.8f * s; cc.radius = 0.38f * s; cc.center = new Vector3(0, 0.9f * s, 0);
                cc.stepOffset = 0.4f; cc.skinWidth = 0.04f;
                body = Body.Build(transform, t, s);
                muzzle = body.Muzzle;
                if (t == EType.Elite) EliteGear();
                gameObject.AddComponent<FarCull>(); // дальнее тело не рисуется (Молох и техника — всегда)
            }
            Physics.SyncTransforms();
            home = goal = last = p;
            if (t == EType.Cop) home.y = 4.5f;
        }

        // Броня ОКВ: наплечники, ранец с антенной, белые полосы.
        void EliteGear()
        {
            var dk = Mats.Plain(new Color32(16, 17, 22, 255), 0.6f, 0.6f); var wh = Mats.Neon(D.accent, 14);
            Body.Part(body.Torso, dk, new Vector3(0, 0.3f, -0.2f), new Vector3(0.34f, 0.42f, 0.16f));
            Body.Part(body.Torso, dk, new Vector3(0.1f, 0.75f, -0.24f), new Vector3(0.02f, 0.5f, 0.02f));
            Body.Part(body.Torso, wh, new Vector3(0.1f, 1.0f, -0.24f), new Vector3(0.04f, 0.04f, 0.04f));
            Body.Part(body.ShL, dk, new Vector3(-0.03f, 0.02f, 0), new Vector3(0.2f, 0.12f, 0.24f));
            Body.Part(body.ShR, dk, new Vector3(0.03f, 0.02f, 0), new Vector3(0.2f, 0.12f, 0.24f));
            Body.Part(body.Torso, wh, new Vector3(0, 0.32f, 0.125f), new Vector3(0.3f, 0.025f, 0.01f));
        }
        // Внешность кибербезумца по варианту: гранатомёт на плече, лезвия, антенны дек, промышленные приводы.
        public void SetVariant(int v)
        {
            Variant = v;
            if (body == null) return;
            var pink = Mats.Neon(D.accent, 26); var mt = Mats.Metal; var dk = Mats.DarkMetal;
            for (int k = 0; k < 3; k++) Body.Part(body.Torso, pink, new Vector3(-0.12f + k * 0.12f, 0.15f + k * 0.1f, 0.13f), new Vector3(0.015f, 0.18f, 0.01f)); // вспухшие швы
            if (v == 0)
            {
                Body.Part(body.Torso, dk, new Vector3(0.28f, 0.62f, -0.05f), new Vector3(0.16f, 0.16f, 0.6f));
                Body.Part(body.Torso, pink, new Vector3(0.28f, 0.62f, 0.26f), new Vector3(0.12f, 0.12f, 0.02f));
                Body.Part(body.Torso, mt, new Vector3(-0.2f, 0.2f, -0.06f), new Vector3(0.1f, 0.3f, 0.1f)); // вторая пара рук
                Body.Part(body.Torso, mt, new Vector3(0.2f, 0.2f, -0.06f), new Vector3(0.1f, 0.3f, 0.1f));
            }
            else if (v == 1)
            {
                Body.Part(body.ElL, pink, new Vector3(0, -0.3f, 0.12f), new Vector3(0.02f, 0.06f, 0.55f));
                Body.Part(body.ElR, pink, new Vector3(0, -0.3f, 0.12f), new Vector3(0.02f, 0.06f, 0.55f));
                if (body.Gun) body.Gun.gameObject.SetActive(false);
            }
            else if (v == 2)
                for (int k = 0; k < 6; k++)
                {
                    var a = Body.Part(body.Head, k % 2 == 0 ? mt : pink, new Vector3(-0.1f + k * 0.04f, 0.3f, -0.05f), new Vector3(0.015f, 0.22f + 0.04f * (k % 3), 0.015f));
                    a.localRotation = Quaternion.Euler(-20, 0, (k - 2.5f) * 12);
                }
            else
            {
                Body.Part(body.Torso, mt, new Vector3(0, 0.3f, 0), new Vector3(0.62f, 0.56f, 0.36f));
                Body.Part(body.ShL, mt, new Vector3(-0.04f, -0.15f, 0), new Vector3(0.22f, 0.42f, 0.22f));
                Body.Part(body.ShR, mt, new Vector3(0.04f, -0.15f, 0), new Vector3(0.22f, 0.42f, 0.22f));
                Body.Part(body.Torso, pink, new Vector3(0, 0.4f, 0.185f), new Vector3(0.3f, 0.04f, 0.01f));
                if (body.Gun) body.Gun.gameObject.SetActive(false);
            }
        }

        public Vector3 Eye => Fly || T == EType.Turret ? transform.position + Vector3.up * (T == EType.Turret ? 1.2f : 0.1f) : transform.position + Vector3.up * 1.6f * D.scale;
        public Vector3 Center => Fly ? transform.position : transform.position + Vector3.up * (T == EType.Turret ? 0.9f : 1.0f * D.scale);
        public bool IsHead(Vector3 hit) => !D.mech && hit.y > transform.position.y + 1.45f * D.scale;

        // ---------- Урон ----------
        public bool KilledByPlayer = true;
        public void Damage(float dmg, bool head, Vector3 point, Vector3 dir, bool byPlayer = true)
        {
            if (Dead) return;
            Hp -= dmg; KilledByPlayer = byPlayer;
            if (byPlayer) Hud.I?.HitMarker(head, Hp <= 0, Mathf.RoundToInt(dmg), point);
            if (D.mech || IsMolokh) Fx.I.Sparks(point, -dir, 10);
            else Fx.I.Blood(point, (dir + Vector3.up * 0.3f).normalized, head ? 22 : 12);
            if (FriendT <= 0 && byPlayer) Alert(Player.I.transform.position);
            if (!D.mech && !IsMolokh && T != EType.Collector && Random.value < 0.35f) { stun = Mathf.Max(stun, 0.22f); flinch = 1; }
            if (IsMolokh && !Phase2 && Hp < MaxHp * 0.5f && Hp > 0)
            {
                Phase2 = true;
                Hud.I.Note("Молох: «Прекращаю беречь корпус. Он всё равно спишется вместе с тобой»");
                Player.I.Shake(0.5f);
            }
            if (Hp <= 0) Die(dir);
        }
        // Тихое устранение со спины: без шума и тревоги.
        public void Takedown(Vector3 dir) { if (Dead) return; Hp = 0; KilledByPlayer = true; Hud.I?.HitMarker(false, true, Mathf.RoundToInt(MaxHp), Center); Fx.I.Blood(Center, dir, 10); Die(dir); }
        void Die(Vector3 dir)
        {
            Dead = true; State = 0; deadT = 0;
            Story.I?.EnemyKilled(this);
            fallDir = new Vector3(dir.x, 0, dir.z).normalized;
            deadPos = transform.position;
            if (cc) cc.enabled = false;
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            if (IsMolokh) { Boss.I.MolokhDied(this); return; }
            Fx.I.Sparks(Center, Vector3.up, D.mech ? 30 : 8);
            if (D.mech && T != EType.Interceptor) Fx.I.Wreck(new Vector3(transform.position.x, Fly ? 0.3f : transform.position.y + 0.3f, transform.position.z), Fly ? 0.6f : 0.8f); // подбитая техника горит
            if (T == EType.Cop || T == EType.Interceptor) { Wanted.I?.CopKilled(); if (T == EType.Interceptor) { ivel = new Vector3(ivel.x, -2, ivel.z); Sfx.I.At(Sfx.I.alarm, transform.position, 0.6f, 0.6f, 10); } return; }
            if (Random.value < 0.08f) Fx.I.DropAmmo(transform.position + new Vector3(0.5f, 0, -0.4f), 9, 1); // граната
            if (Random.value < 0.6f) Fx.I.DropAmmo(transform.position + Random.insideUnitSphere.WithY(0) * 0.6f, Random.Range(1, 5), 0);
            if (!D.mech && fallDir.sqrMagnitude > 0.01f) Fx.I.BloodPool(transform.position + fallDir * 0.9f * D.scale, Random.Range(1.1f, 1.6f));
        }

        public void Stun(float t) { if (!Dead) stun = Mathf.Max(stun, t); }
        // Гравиполе «Атланта»: тело сплющивает.
        public bool Crushed;
        public void Crush()
        {
            if (Dead) return;
            if (IsMolokh) { Damage(320, false, Center, Vector3.down); Stun(1.0f); return; } // стальной корпус держит гравиудар
            if (T == EType.Elite) { Damage(300, false, Center, Vector3.down); Stun(1.5f); return; } // броня ОКВ держит гравиудар
            if (T == EType.Madman) { Damage(260, false, Center, Vector3.down); Stun(1.2f); return; }
            Hp = 0; Crushed = true;
            Hud.I?.HitMarker(false, true, 9999, Center);
            Die(Vector3.zero);
            if (!D.mech) Fx.I.BloodPool(transform.position, Random.Range(2f, 2.8f));
            Fx.I.Sparks(Center, Vector3.up, 30);
        }

        // Тревога: враг узнаёт, где игрок, и зовёт своих.
        public void Alert(Vector3 at)
        {
            if (Dead) return;
            bool was = State == 2;
            State = 2; Detect = 1; last = at; lost = 0;
            if (was) return;
            if (IsPatrol && Wanted.I != null && Time.time - patrolAlarm > 6) { patrolAlarm = Time.time; if (Wanted.I.Level == 0) Wanted.I.Add(); } // патруль поднял тревогу
            foreach (var o in All)
                if (o != this && !o.Dead && o.Group == Group && o.State < 2 && (o.transform.position - transform.position).sqrMagnitude < 35 * 35) o.Alert(at);
        }
        // Шум выстрела слышен вокруг.
        public static void Noise(Vector3 p, float r)
        {
            People.Panic(p, r * 0.8f);
            foreach (var e in All)
                if (!e.Dead && e.FriendT <= 0 && (e.transform.position - p).sqrMagnitude < r * r) e.Alert(p);
        }

        bool Los(Vector3 a, Vector3 b) { return !Physics.Linecast(a, b, WorldMask, QueryTriggerInteraction.Ignore); }

        void Move(Vector3 dir, float sp, float dt)
        {
            if (sp <= 0) return;
            if (blockT > 0) { blockT -= dt; dir = avoid; }
            if (LegT > 0) sp *= 0.45f; // ранен в ногу — хромает
            if (Fly)
            {
                Vector3 step = dir * sp * dt;
                if (!Physics.SphereCast(transform.position, 0.45f, dir, out _, step.magnitude + 0.3f, WorldMask)) transform.position += step;
                else { avoid = Quaternion.Euler(0, Random.value < 0.5f ? 90 : -90, 0) * dir; blockT = 0.7f; }
                return;
            }
            Vector3 before = transform.position;
            cc.Move(dir * sp * dt + Vector3.up * vy * dt);
            float moved = new Vector2(transform.position.x - before.x, transform.position.z - before.z).magnitude;
            if (blockT <= 0 && moved < sp * dt * 0.3f) { avoid = Quaternion.Euler(0, Random.value < 0.5f ? 70 : -70, 0) * dir; blockT = 0.6f; }
            moving = true;
        }
        bool moving;

        void Update()
        {
            float dt = Time.deltaTime;
            var pl = Player.I;
            if (T == EType.Interceptor) { if (!Frozen && !Cut.Playing) InterceptorUpdate(dt); return; }
            if (Dead) { DeadUpdate(dt); return; }
            anim += dt; moving = false;
            if (Scripted) { moving = ScriptedWalk; Animate(dt); return; }
            if (IsMolokh && !Landed) // сброс с транспорта: падает и бьёт о землю
            {
                var p = transform.position; p.y = Mathf.Max(0, p.y - 42 * dt);
                cc.enabled = false; transform.position = p; cc.enabled = true;
                if (p.y <= 0)
                {
                    Landed = true;
                    Fx.I.Explode(p + Vector3.up * 0.3f, 0.1f, 0, false, false);
                    Exo.I?.LandingRing(p);
                    var pl0 = Player.I; pl0.Shake(0.8f);
                    if (new Vector2(pl0.transform.position.x - p.x, pl0.transform.position.z - p.z).magnitude < 9) { pl0.Hurt(25, p); pl0.Knock((pl0.transform.position - p).normalized * 12 + Vector3.up * 6); }
                    Boss.I.MolokhLanded(this);
                }
                Animate(dt);
                return;
            }
            if (cc)
            {
                if (cc.isGrounded) vy = -2; else vy -= 19 * dt;
            }
            if (IsMolokh && State < 2) Alert(pl0Pos()); // Молох не теряет цель
            Vector3 pp = pl.transform.position, pe = pl.Eye - Vector3.up * 0.25f, ee = Eye;
            float dp = Vector3.Distance(transform.position, pp);
            if (dp > 120 && !Trailer.Active) return; // далеко от игрока ИИ спит (кроме съёмки трейлера)
            if (Frozen || Cut.Playing) { Animate(dt); return; }
            if (Burn > 0) // «Перегрев»: горит и теряет здоровье
            {
                Burn -= dt; burnAcc += BurnDps * dt;
                if (Random.value < dt * 20) Fx.I.Sparks(Center + Random.insideUnitSphere * 0.3f, Vector3.up, 2);
                if (burnAcc >= BurnDps * 0.5f) { float b = burnAcc; burnAcc = 0; Damage(b, false, Center, Vector3.up); if (Dead) return; }
            }
            if (stun > 0) { stun -= dt; flinch = Mathf.Max(0, flinch - dt * 4); Animate(dt); Gravity(dt); return; }
            if (Blind > 0) Blind -= dt;
            if (LegT > 0) LegT -= dt;
            if (FriendT > 0) { FriendUpdate(dt); Gravity(dt); Animate(dt); return; }
            if (RivalGroup != 0 && State < 2) { RivalUpdate(dt); Gravity(dt); Animate(dt); return; }
            if (T == EType.Madman && State < 2 && dp < 40) Alert(pp); // безумец сам ищет драки

            // восприятие
            seeT -= dt;
            if (seeT <= 0)
            {
                seeT = 0.12f;
                Vector3 to = pp - transform.position; to.y = 0;
                float fd = Vector3.Dot(to.normalized, Fwd);
                sees = !pl.Dead && Blind <= 0 && pl.GhostT <= 0 && (!IsPatrol || State == 2 || (Wanted.I != null && Wanted.I.Level > 0)) && dp < D.range + (State == 2 ? 15 : 0) && (State == 2 || fd > 0.15f || dp < 2.5f) && Los(ee, pe);
            }
            if (sees)
            {
                last = pp; lost = 0;
                if (State < 2)
                {
                    float rate = (pl.Crouching ? 0.45f : 1.25f) * (1.7f - dp / D.range) * (D.mech ? 1.4f : 1) * (1 - 0.07f * (Story.I ? Story.I.Attr[4] : 0)) * (Story.I && Story.I.Perk[6] ? 0.6f : 1);
                    Detect += dt * rate; State = 1;
                    if (Detect >= 1) Alert(pp);
                }
            }
            else if (State < 2) { Detect = Mathf.Max(0, Detect - dt * 0.25f); if (Detect <= 0) State = 0; }
            else { lost += dt; if (lost > (T == EType.Elite ? 60 : T == EType.Cop ? 30 : 12) && !IsMolokh && T != EType.Madman) { State = 0; Detect = 0; } }

            if (State >= 1)
            {
                Vector3 tgt = State == 2 ? (sees ? pp : last) : pp;
                Vector3 to = tgt - transform.position; to.y = 0;
                float dl = to.magnitude;
                Vector3 dir = dl > 0.01f ? to / dl : Vector3.forward;
                float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                Yaw = Mathf.MoveTowardsAngle(Yaw, want, dt * (State == 2 ? 290 : 120));
                if (State == 2) Combat(dt, dir, dl, pe);
            }
            else Patrol(dt);
            Gravity(dt);
            aimBlend = Mathf.MoveTowards(aimBlend, State == 2 && T != EType.Brute && !Disarmed && !(T == EType.Madman && (Variant == 1 || Variant == 3)) ? 1 : 0, dt * 4);
            flinch = Mathf.Max(0, flinch - dt * 4);
            Animate(dt);
        }
        void Gravity(float dt) { if (cc && !moving && cc.enabled) cc.Move(Vector3.up * vy * dt); }
        static Vector3 pl0Pos() => Player.I.transform.position;

        // Коллектор (BOSS из C++): рывок на сближение, удар вплотную, очереди; на половине здоровья вызывает два дрона.
        void CollectorCombat(float dt, Vector3 dir, Vector3 side, float dl, Vector3 pe)
        {
            chargeCd -= dt;
            if (chargeT > 0) { chargeT -= dt; Move(dir, 11, dt); }
            else
            {
                if (chargeCd <= 0 && dl > 6 && sees) { chargeT = 1.1f; chargeCd = 7; Sfx.I.At(Sfx.I.dash, Center, 1, 0.6f); }
                if (dl > 12) Move(dir, D.speed, dt); else if (strafeDir != 0) Move(side * strafeDir, D.speed * 0.6f, dt);
            }
            if (!Phase2 && Hp < MaxHp * 0.5f)
            {
                Phase2 = true;
                Hud.I.Note("Коллектор: «Подключаю взыскание второй очереди»");
                foreach (var off in new[] { new Vector3(-6, 4, -2), new Vector3(6, 4, -2) })
                {
                    var d = Spawn(EType.Drone, transform.position + off, Group, transform.parent);
                    d.Alert(Player.I.transform.position);
                }
            }
            if (!sees) return;
            cd -= dt;
            if (cd > 0) return;
            if (dl < 3.5f) { Player.I.Hurt(30, transform.position); Player.I.Shake(0.3f); Sfx.I.At(Sfx.I.punch, Center, 1, 0.9f); cd = 1.0f; punchT = 0.35f; return; }
            Shoot(pe);
            cd = D.cd;
            if (++burst >= D.burst) { burst = 0; cd = 1.0f; }
        }

        // Молох: пулемётные очереди, таран с отбрасыванием, ракетный залп по меткам, ближний удар; вторая фаза злее.
        void MolokhCombat(float dt, Vector3 dir, float dl, Vector3 pe)
        {
            Vector3 side = new Vector3(dir.z, 0, -dir.x);
            chargeCd -= dt; wanderT -= dt; salvoT += dt;
            if (chargeT > 0)
            {
                chargeT -= dt; Move(dir, Phase2 ? 17 : 14, dt);
                if (dl < 3.0f)
                {
                    chargeT = 0;
                    var pl = Player.I;
                    pl.Hurt(Phase2 ? 55 : 42, transform.position);
                    pl.Knock(dir * 16 + Vector3.up * 7);
                    pl.Shake(0.6f);
                    Fx.I.Sparks(pl.transform.position + Vector3.up * 1.5f, -dir, 25);
                }
            }
            else
            {
                if (chargeCd <= 0 && dl > 7 && sees) { chargeT = 1.3f; chargeCd = Phase2 ? 6 : 9; }
                if (dl > 15) Move(dir, D.speed, dt); else if (dl < 6) Move(-dir, D.speed * 0.6f, dt); else if (strafeDir != 0) Move(side * strafeDir, D.speed * 0.55f, dt);
            }
            if (wanderT <= 0 && sees)
            {
                wanderT = Phase2 ? 6.5f : 9.5f; salvoT = 0;
                int n = Phase2 ? 7 : 5;
                Vector3 pp = Player.I.transform.position;
                for (int k = 0; k < n; k++) Fx.I.AddStrike(new Vector3(pp.x + Random.Range(-5f, 5f), 0.2f, pp.z + Random.Range(-5f, 5f)), 1.3f + k * 0.16f, false);
                Hud.I.Note("Молох: ракетный залп — уходи с красных меток!");
                Sfx.I.At(Sfx.I.alarm, transform.position, 0.6f, 1.6f, 10); Sfx.I.At(Sfx.I.shot[5], Center + Vector3.up * 2, 1, 0.7f, 10);
            }
            if (!sees) return;
            cd -= dt;
            if (cd > 0) return;
            if (dl < 3.5f) { Player.I.Hurt(38, transform.position); Player.I.Shake(0.3f); cd = 1.0f; return; }
            if (chargeT > 0) return;
            Shoot(pe);
            cd = D.cd;
            if (++burst >= D.burst) { burst = 0; cd = Phase2 ? 0.9f : 1.5f; }
        }
        Vector3 Fwd => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;

        void Combat(float dt, Vector3 dir, float dl, Vector3 pe)
        {
            Vector3 side = new Vector3(dir.z, 0, -dir.x);
            strafeT -= dt;
            if (strafeT <= 0) { strafeT = Random.Range(1f, 2.5f); strafeDir = Random.Range(-1, 2); }
            if (IsMolokh) { MolokhCombat(dt, dir, dl, pe); return; }
            if (T == EType.Collector) { CollectorCombat(dt, dir, side, dl, pe); return; }
            if (T == EType.Madman) { MadmanCombat(dt, dir, side, dl, pe); return; }
            if (T == EType.Elite) { EliteCombat(dt, dir, side, dl, pe); return; }
            if (Fly)
            {
                var p = transform.position;
                p.y += (home.y + Mathf.Sin(anim * 2) * 0.4f - p.y) * dt * 2;
                transform.position = p;
                if (dl > 14) Move(dir, D.speed, dt); else if (dl < 7) Move(-dir, D.speed * 0.7f, dt); else Move(side * strafeDir, D.speed * 0.5f, dt);
            }
            else if (T == EType.Brute) { if (dl > 1.6f) Move(dir, D.speed, dt); }
            else if (Disarmed) { DisarmedCombat(dt, dir, dl); return; }
            else if (UsesCover) { if (CoverMove(dt, dir, side, dl)) return; }
            else if (T != EType.Turret) BasicMove(dt, dir, side, dl);
            if (!sees) return;
            cd -= dt;
            if (cd > 0) return;
            if (T == EType.Brute)
            {
                if (dl < 2.3f * D.scale) { Player.I.Hurt(D.dmg, transform.position); cd = 1.0f; punchT = 0.35f; Sfx.I.At(Sfx.I.punch, Center, 0.8f, 1.3f); }
                return;
            }
            Shoot(pe);
            cd = D.cd;
            if (D.burst > 0 && ++burst >= D.burst) { burst = 0; cd = 1.3f; }
        }
        float punchT, stepT;

        // ---------- Перехватчик «Гелиоса» ----------
        // Летит за игроком (на машине или пешком), держится сзади-сверху в 10–25 м и бьёт очередями.
        // Сбитый — падает, искрит и взрывается при ударе о землю.
        Vector3 ivel; Transform ibar; Material iRed, iBlue; float iFlash;
        void BuildInterceptor(Transform root)
        {
            var hull = Mats.Plain(new Color32(20, 24, 40, 255), 0.8f, 0.6f); var dk = Mats.DarkMetal;
            var r = new GameObject("Interceptor").transform; r.SetParent(root, false);
            Body.Part(r, hull, new Vector3(0, 0.6f, 0), new Vector3(1.9f, 0.5f, 4.4f));
            Body.Part(r, hull, new Vector3(0, 0.95f, 1.75f), new Vector3(1.7f, 0.16f, 1.0f));
            Body.Part(r, Mats.Plain(new Color32(6, 10, 20, 255), 0.95f, 0.3f), new Vector3(0, 1.1f, -0.2f), new Vector3(1.55f, 0.42f, 2.0f));
            Body.Part(r, Mats.Plain(new Color32(220, 224, 230, 255), 0.7f, 0.3f), new Vector3(0, 0.62f, 0), new Vector3(1.94f, 0.12f, 3.0f)); // белая полоса «Гелиоса»
            for (int s = -1; s <= 1; s += 2) { Body.Part(r, dk, new Vector3(s * 1.15f, 0.45f, 0.4f), new Vector3(0.4f, 0.4f, 1.6f)); Body.Part(r, Mats.UnlitAdd(new Color32(120, 200, 255, 255), 10), new Vector3(s * 1.15f, 0.22f, 0.4f), new Vector3(0.3f, 0.04f, 1.4f)); }
            Body.Part(r, Mats.Neon(new Color32(255, 244, 214, 255), 50), new Vector3(0, 0.65f, 2.21f), new Vector3(1.4f, 0.1f, 0.03f));
            iRed = new Material(Mats.Neon(new Color32(255, 30, 30, 255), 40)); iBlue = new Material(Mats.Neon(new Color32(40, 90, 255, 255), 40));
            ibar = new GameObject("Lightbar").transform; ibar.SetParent(r, false);
            Body.Part(ibar, iRed, new Vector3(-0.35f, 1.36f, -0.3f), new Vector3(0.6f, 0.1f, 0.22f));
            Body.Part(ibar, iBlue, new Vector3(0.35f, 1.36f, -0.3f), new Vector3(0.6f, 0.1f, 0.22f));
            muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(r, false); muzzle.localPosition = new Vector3(0, 0.3f, 2.4f);
            Body.Part(r, dk, new Vector3(0, 0.3f, 2.1f), new Vector3(0.12f, 0.12f, 0.7f));
            var snd = Sfx.I.Loop(Sfx.I.hover, root, 0.7f, 8); snd.pitch = 1.3f;
        }
        void InterceptorUpdate(float dt)
        {
            var pl = Player.I; var car = Cars.I.Driving;
            Vector3 tp = car != null ? car.P : pl.transform.position, tv = car != null ? car.Vel : pl.Velocity;
            if (Dead)
            {
                ivel.y -= 22 * dt; transform.position += ivel * dt; transform.Rotate(30 * dt, 0, 60 * dt);
                if (Random.value < 0.5f) Fx.I.Sparks(transform.position + Vector3.up, Vector3.up, 3);
                if (transform.position.y < 0.6f && deadT >= 0) { deadT = -1; Fx.I.Explode(transform.position + Vector3.up * 0.5f, 5, 60, true, false); Fx.I.Wreck(transform.position + Vector3.up * 0.4f, 1); ivel = Vector3.zero; transform.position = new Vector3(transform.position.x, 0.3f, transform.position.z); }
                return;
            }
            iFlash += dt;
            bool redOn = (iFlash * 4) % 1 < 0.5f;
            iRed.SetVector("_EmissiveColor", (Vector4)(new Color(1f, 0.1f, 0.1f).linear * (redOn ? 40 : 2)));
            iBlue.SetVector("_EmissiveColor", (Vector4)(new Color(0.15f, 0.35f, 1f).linear * (redOn ? 2 : 40)));
            // точка преследования: сзади цели и выше
            Vector3 back = tv.sqrMagnitude > 4 ? -tv.normalized : (transform.position - tp).WithY(0).normalized;
            Vector3 want = tp + back * 14 + Vector3.up * (car != null && car.P.y > 3 ? 4 : 7);
            Vector3 to = want - transform.position;
            float top = Mathf.Max(D.speed, tv.magnitude * 1.15f);
            Vector3 dv = Vector3.ClampMagnitude(to * 1.6f, top);
            ivel = Vector3.MoveTowards(ivel, dv, dt * 30);
            Vector3 step = ivel * dt;
            if (Physics.SphereCast(transform.position + Vector3.up * 0.7f, 1.0f, step.normalized, out _, step.magnitude + 0.5f, WorldMask)) ivel = new Vector3(ivel.x * 0.3f, Mathf.Abs(ivel.magnitude) * 0.7f + 4, ivel.z * 0.3f); // обходит здания сверху
            transform.position += ivel * dt;
            if (transform.position.y < 2) transform.position = new Vector3(transform.position.x, 2, transform.position.z);
            Vector3 aim = tp + Vector3.up - transform.position;
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, dt * 160);
            float roll = Mathf.Clamp(-Vector3.Dot(ivel, transform.right) * 1.2f, -25, 25);
            transform.rotation = Quaternion.Euler(Mathf.Clamp(-ivel.y * 1.5f, -15, 15), Yaw, roll);
            // стрельба
            float dl = aim.magnitude;
            State = 2;
            cd -= dt;
            if (cd <= 0 && dl < D.range && !pl.Dead && Vector3.Dot(transform.forward, aim / dl) > 0.8f && Los(muzzle.position, tp + Vector3.up))
            {
                Shoot(car != null ? car.P + Vector3.up * 1.2f : pl.Eye - Vector3.up * 0.25f);
                cd = D.cd; if (++burst >= D.burst) { burst = 0; cd = 1.6f; }
            }
        }

        // ---------- Ранения по частям тела ----------
        public float LegT; public bool Disarmed;
        bool Organic => !D.mech && !IsMolokh;
        // Урон по ногам и рукам меньше, чем в корпус.
        public float PartMul(Vector3 hit)
        {
            if (!Organic) return 1;
            Vector3 l = transform.InverseTransformPoint(hit) / D.scale;
            if (l.y < 0.85f) return 0.75f;
            if (l.y > 0.9f && l.y < 1.5f && Mathf.Abs(l.x) > 0.24f) return 0.8f;
            return 1;
        }
        // Попадание в ногу — хромает; в руку с оружием — может его выронить и полезет врукопашную.
        public void Wound(Vector3 hit)
        {
            if (!Organic || Dead) return;
            Vector3 l = transform.InverseTransformPoint(hit) / D.scale;
            if (l.y < 0.85f) { LegT = 8; return; }
            bool armHit = l.y > 0.9f && l.y < 1.5f && l.x > 0.18f;
            if (armHit && !Disarmed && body != null && body.Gun != null && body.Gun.gameObject.activeSelf && T != EType.Elite && T != EType.Collector && T != EType.Madman && Random.value < 0.6f)
            {
                Disarmed = true;
                var g = body.Gun; g.SetParent(transform.parent, true);
                g.position = new Vector3(g.position.x, 0.06f, g.position.z); g.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 90);
                muzzle = null; aimBlend = 0;
                Hud.I?.Note(Name + " выронил оружие");
            }
        }
        void DisarmedCombat(float dt, Vector3 dir, float dl)
        {
            if (dl > 1.5f) Move(dir, D.speed * 1.1f, dt);
            if (!sees) return;
            cd -= dt;
            if (cd <= 0 && dl < 2.1f * D.scale) { Player.I.Hurt(7, transform.position); cd = 0.9f; punchT = 0.35f; Sfx.I.At(Sfx.I.punch, Center, 0.6f, 1.4f); }
        }
        void BasicMove(float dt, Vector3 dir, Vector3 side, float dl)
        {
            if (!sees && dl > 1.5f) Move(dir, D.speed, dt);
            else if (dl > 20) Move(dir, D.speed, dt);
            else if (dl < 6) Move(-dir, D.speed * 0.7f, dt);
            else if (strafeDir != 0) Move(side * strafeDir, D.speed * 0.6f, dt);
        }

        // ---------- Укрытия ----------
        // Стрелки ищут место, где с высоты присевшего человека их не видно, а рядом можно выглянуть:
        // встать над низким укрытием (машина, парапет) или шагнуть вбок из-за угла.
        bool UsesCover => !Disarmed && (T == EType.Thug || T == EType.Gunner || T == EType.Guard || T == EType.Elite);
        static int CoverMask => WorldMask | (1 << 10);
        Vector3 coverP, peekP; bool hasCover, peeking; float coverT, peekT, crouchW;
        public bool InCover => hasCover && !peeking;
        bool FindCover(Vector3 pe, out Vector3 cp, out Vector3 pp)
        {
            cp = pp = Vector3.zero;
            float best = 1e9f;
            Vector3 me = transform.position;
            for (int k = 0; k < 18; k++)
            {
                float a = k * 20 + Random.Range(-8f, 8f), r = Random.Range(1.5f, 9f);
                Vector3 p = me + Quaternion.Euler(0, a, 0) * Vector3.forward * r; p.y = me.y;
                if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.38f, CoverMask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Linecast(p + Vector3.up * 0.9f, pe, CoverMask, QueryTriggerInteraction.Ignore)) continue; // присевшего видно
                Vector3 peek;
                if (!Physics.Linecast(p + Vector3.up * 1.6f, pe, CoverMask, QueryTriggerInteraction.Ignore)) peek = p; // низкое укрытие: встать
                else
                {
                    Vector3 to = (pe - p).WithY(0).normalized, sd = new Vector3(to.z, 0, -to.x);
                    peek = Vector3.zero; bool ok = false;
                    foreach (float o in new[] { 0.9f, -0.9f, 1.4f, -1.4f })
                    {
                        Vector3 q = p + sd * o;
                        if (Physics.CheckCapsule(q + Vector3.up * 0.45f, q + Vector3.up * 1.5f, 0.35f, CoverMask, QueryTriggerInteraction.Ignore)) continue;
                        if (!Physics.Linecast(q + Vector3.up * 1.5f, pe, CoverMask, QueryTriggerInteraction.Ignore)) { peek = q; ok = true; break; }
                    }
                    if (!ok) continue;
                }
                float dp = Vector3.Distance(p, pe);
                float score = r * 1.5f + Mathf.Abs(dp - 16) * 0.5f;
                if (score < best) { best = score; cp = p; pp = peek; }
            }
            return best < 1e8f;
        }
        // Возвращает true, пока враг прячется или бежит в укрытие (не стреляет).
        bool CoverMove(float dt, Vector3 dir, Vector3 side, float dl)
        {
            Vector3 pe = Player.I.Eye;
            coverT -= dt;
            if (hasCover && !peeking && !Physics.Linecast(coverP + Vector3.up * 0.9f, pe, CoverMask, QueryTriggerInteraction.Ignore)) { hasCover = false; coverT = 0; } // зашли с фланга
            if (!hasCover && coverT <= 0 && dl < D.range + 10)
            {
                coverT = Random.Range(2.5f, 4.5f);
                hasCover = FindCover(pe, out coverP, out peekP);
                peeking = false; peekT = Random.Range(0.8f, 1.6f);
            }
            if (!hasCover) { crouchW = 0; BasicMove(dt, dir, side, dl); return false; }
            Vector3 target = peeking ? peekP : coverP;
            Vector3 to = (target - transform.position).WithY(0);
            if (to.magnitude > 0.35f) { crouchW = 0; Move(to.normalized, D.speed * (peeking ? 0.9f : 1.35f), dt); return !peeking; }
            peekT -= dt;
            if (peekT <= 0) { peeking = !peeking; peekT = peeking ? Random.Range(1.3f, 2.2f) : Random.Range(1.2f, 2.6f); }
            crouchW = peeking ? 0 : 1;
            return !peeking;
        }

        // Оперативник ОКВ: рывок на сближение, очереди, взлом деки игрока.
        void EliteCombat(float dt, Vector3 dir, Vector3 side, float dl, Vector3 pe)
        {
            chargeCd -= dt; wanderT -= dt;
            if (chargeT > 0) { chargeT -= dt; Move(dir, 14, dt); }
            else
            {
                if (chargeCd <= 0 && dl > 13 && sees) { chargeT = 0.55f; chargeCd = Random.Range(4f, 6f); Sfx.I.At(Sfx.I.dash, Center, 0.8f, 0.9f); }
                if (!sees && dl > 1.5f) Move(dir, D.speed, dt);
                else if (dl > 16) Move(dir, D.speed, dt);
                else if (dl < 5) Move(-dir, D.speed * 0.7f, dt);
                else if (strafeDir != 0) Move(side * strafeDir, D.speed * 0.7f, dt);
            }
            if (sees && wanderT <= 0 && Cars.I.Driving == null)
            {
                wanderT = Random.Range(9f, 13f);
                Hack.I?.Drain(3, 0.5f);
                Player.I.Hurt(10, transform.position);
                Sfx.I.Play(Sfx.I.hack, 0.6f, 0.6f);
                Hud.I.Note("ОКВ взламывает твою деку: −3 ОЗУ");
            }
            if (!sees) return;
            cd -= dt;
            if (cd > 0) return;
            Shoot(pe);
            cd = D.cd;
            if (++burst >= D.burst) { burst = 0; cd = 0.8f; }
        }

        // Кибербезумец (MADMAN): стрелок — кассета гранат; рывок — лезвия; взломщик — бьёт по имплантам; громила — удар о землю.
        void MadmanCombat(float dt, Vector3 dir, Vector3 side, float dl, Vector3 pe)
        {
            int v = Variant;
            chargeCd -= dt; wanderT -= dt;
            float spd = v == 1 ? 7.0f : v == 3 ? 3.2f : D.speed;
            if (chargeT > 0) { chargeT -= dt; Move(dir, v == 1 ? 22f : 12f, dt); }
            else
            {
                if ((v == 1 || v == 3) && chargeCd <= 0 && dl > 5 && sees)
                {
                    chargeT = v == 1 ? 0.45f : 0.9f; chargeCd = v == 1 ? Random.Range(2.2f, 3.5f) : 6;
                    Sfx.I.At(Sfx.I.dash, Center, 0.8f, v == 1 ? 1.4f : 0.6f);
                }
                if (v == 1 || v == 3) { if (dl > 1.8f) Move(dir, spd, dt); else if (strafeDir != 0) Move(side * strafeDir, spd * 0.5f, dt); }
                else if (v == 2) { if (dl > 26) Move(dir, spd, dt); else if (dl < 14) Move(-dir, spd, dt); else if (strafeDir != 0) Move(side * strafeDir, spd * 0.7f, dt); }
                else { if (dl > 18) Move(dir, spd, dt); else if (dl < 7) Move(-dir, spd * 0.7f, dt); else if (strafeDir != 0) Move(side * strafeDir, spd * 0.8f, dt); }
            }
            var pl = Player.I; Vector3 pp = pl.transform.position;
            if (wanderT <= 0 && sees)
            {
                if (v == 0) // кассета гранат по площади
                {
                    wanderT = 7;
                    for (int k = 0; k < 3; k++) Fx.I.AddStrike(new Vector3(pp.x + Random.Range(-3f, 3f), 0.2f, pp.z + Random.Range(-3f, 3f)), 1.2f + k * 0.2f, false);
                    Sfx.I.At(Sfx.I.dash, Center, 0.8f, 0.8f);
                }
                else if (v == 2) // взлом имплантов
                {
                    wanderT = 6;
                    if (Cars.I.Driving == null)
                    {
                        Hack.I?.Drain(3, 0.7f); pl.Hurt(12, transform.position);
                        Sfx.I.Play(Sfx.I.hack, 0.7f, 0.5f);
                        Hud.I.Note(Name + " взламывает твои импланты: −3 ОЗУ");
                    }
                }
                else if (v == 3) // удар о землю
                {
                    wanderT = 6.5f;
                    Sfx.I.At(Sfx.I.boom, transform.position, 1, 0.6f, 10); pl.Shake(0.4f); Fx.I.Sparks(transform.position + Vector3.up * 0.2f, Vector3.up, 40);
                    Exo.I?.LandingRing(transform.position);
                    if (dl < 8) { pl.Hurt(28, transform.position); pl.Knock(dir * 12 + Vector3.up * 6); }
                }
                else wanderT = 99;
            }
            if (!sees) return;
            cd -= dt;
            if (cd > 0) return;
            if (v == 1 || v == 3)
            {
                if (dl < 2.3f * D.scale) { pl.Hurt(v == 3 ? 38 : 22, transform.position); cd = v == 1 ? 0.55f : 1.0f; pl.Shake(0.3f); punchT = 0.35f; Sfx.I.At(Sfx.I.punch, Center, 0.8f, v == 1 ? 1.5f : 0.9f); }
                return;
            }
            Shoot(pe);
            cd = D.cd;
            if (++burst >= (v == 0 ? 9 : 3)) { burst = 0; cd = 1.3f; }
        }

        // Перехваченная «Перехватом» техника стреляет по своим.
        void FriendUpdate(float dt)
        {
            FriendT -= dt;
            if (Fly) { var p = transform.position; p.y += (home.y + Mathf.Sin(anim * 2) * 0.4f - p.y) * dt * 2; transform.position = p; }
            Enemy best = null; float bd = 40;
            foreach (var o in All)
                if (o != this && !o.Dead && o.FriendT <= 0) { float d = Vector3.Distance(o.transform.position, transform.position); if (d < bd && Los(Eye, o.Center)) { bd = d; best = o; } }
            if (best == null) return;
            Vector3 to = best.transform.position - transform.position;
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, dt * 290);
            cd -= dt;
            if (cd <= 0) { cd = 0.25f; ShootAt(best); }
        }
        void ShootAt(Enemy v)
        {
            Vector3 from = muzzle ? muzzle.position : Eye + Fwd * 0.5f;
            bool hit = Random.value < 0.7f;
            Vector3 to = hit ? v.Center : v.Center + Random.insideUnitSphere * 1.2f;
            Fx.I.Tracer(from, to, Mats.UnlitAdd(new Color32(70, 255, 140, 255), 6), 0.01f, 0.07f);
            Fx.I.MuzzleFlash(from);
            Sfx.I.GunAt(GunSnd, from, 0.55f, GunPitch, 6);
            recoilT = 0.08f;
            if (hit) v.Damage(D.dmg * 2.5f, false, to, (to - from).normalized, false);
        }

        void Shoot(Vector3 target)
        {
            var pl = Player.I;
            Vector3 from = muzzle ? muzzle.position : Eye + Fwd * 0.5f;
            float dist = Vector3.Distance(from, target);
            float sp = new Vector2(pl.Velocity.x, pl.Velocity.z).magnitude;
            float chance = D.acc * Mathf.Clamp(1.15f - dist / D.range, 0.15f, 1) * (sp > 6 ? 0.7f : 1) * (pl.Crouching ? 0.85f : 1);
            bool hit = Random.value < chance;
            Vector3 to = target;
            if (!hit)
            {
                Vector3 miss = target + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.6f, 1.0f), Random.Range(-1.2f, 1.2f));
                Vector3 d = (miss - from).normalized;
                if (Physics.Raycast(from, d, out var h, 120, WorldMask)) { to = h.point; Fx.I.Sparks(h.point, h.normal, 6); Fx.I.Mark(h.point, h.normal); }
                else to = from + d * 120;
            }
            Fx.I.Tracer(from, to, Mats.UnlitAdd(D.accent, 6), 0.01f, 0.07f);
            Fx.I.MuzzleFlash(from);
            Sfx.I.GunAt(GunSnd, from, IsMolokh ? 0.95f : 0.6f, GunPitch, IsMolokh ? 10 : 6);
            recoilT = 0.08f;
            if (hit) pl.Hurt(D.dmg, transform.position);
        }
        float recoilT;

        // Патруль «Гелиоса» и банды на войне.
        public bool IsPatrol; public Vector3[] Route; public int RouteI; public int RivalGroup;
        static float patrolAlarm = -99;
        void RivalUpdate(float dt)
        {
            Enemy best = null; float bd = 50;
            foreach (var o in All) if (!o.Dead && o.Group == RivalGroup) { float d = Vector3.Distance(o.transform.position, transform.position); if (d < bd) { bd = d; best = o; } }
            if (best == null) { RivalGroup = 0; return; }
            Vector3 to = (best.transform.position - transform.position).WithY(0); float dl = to.magnitude; Vector3 dir = to / Mathf.Max(0.01f, dl), side = new Vector3(dir.z, 0, -dir.x);
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, dt * 240);
            strafeT -= dt; if (strafeT <= 0) { strafeT = Random.Range(1f, 2.5f); strafeDir = Random.Range(-1, 2); }
            // банды держат позиции и перестреливаются; сближаются, только если противник вне досягаемости
            if (dl > 32) Move(dir, D.speed, dt); else if (dl < 9) Move(-dir, D.speed * 0.7f, dt); else if (strafeDir != 0) Move(side * strafeDir, D.speed * 0.35f, dt);
            aimBlend = Mathf.MoveTowards(aimBlend, 1, dt * 4);
            cd -= dt;
            if (cd <= 0 && Los(Eye, best.Center)) { cd = D.cd * 3 + Random.Range(0.2f, 0.8f); ShootAt(best); People.Panic(transform.position, 30); }
        }
        void Patrol(float dt)
        {
            if (T == EType.Turret) { Yaw += Mathf.Sin(anim * 0.6f) * dt * 45; return; }
            wanderT -= dt;
            if (Route != null) { goal = Route[RouteI]; if ((goal - transform.position).WithY(0).magnitude < 1.2f) RouteI = (RouteI + 1) % Route.Length; wanderT = 1; }
            else if (wanderT <= 0) { wanderT = Random.Range(3f, 7f); goal = home + new Vector3(Random.Range(-6f, 6f), 0, Random.Range(-6f, 6f)); }
            Vector3 to = goal - transform.position; to.y = 0;
            if (Fly)
            {
                var p = transform.position;
                p.y += (home.y + Mathf.Sin(anim * 2) * 0.4f - p.y) * dt * 2;
                transform.position = p;
            }
            if (to.magnitude > 0.6f && State == 0)
            {
                Vector3 dir = to.normalized;
                Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, dt * 140);
                Move(dir, D.speed * 0.4f, dt);
            }
        }

        // ---------- Анимация ----------
        void Animate(float dt)
        {
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            recoilT -= dt; punchT -= dt;
            if (State != 2 || Dead) crouchW = 0;
            if (body != null)
            {
                body.Crouch = Mathf.MoveTowards(body.Crouch, crouchW, dt * 4);
                body.Limping = LegT > 0;
                if (cc && !IsMolokh) { float h = 1.8f * D.scale * (1 - 0.38f * body.Crouch); cc.height = h; cc.center = new Vector3(0, h / 2, 0); }
            }
            if (body != null) body.Pose(anim, moving ? (State == 2 ? 1f : 0.5f) : 0, aimBlend, flinch, Mathf.Max(0, recoilT) * 12, Mathf.Max(0, punchT) / 0.35f, D.speed);
            if (mb != null && moving) { stepT -= dt; if (stepT <= 0) { stepT = chargeT > 0 ? 0.32f : 0.5f; Sfx.I.At(Sfx.I.stepHeavy, transform.position, 1.0f, 0.62f, 10); if ((Player.I.transform.position - transform.position).sqrMagnitude < 400) Player.I.Shake(0.08f); } }
            if (mb != null) mb.Pose(anim, moving, !Scripted && sees && State == 2 && chargeT <= 0, chargeT > 0, salvoT, ForcedArm[0], ForcedArm[1]);
            if (droneRoot)
            {
                droneRoot.localRotation = Quaternion.Euler(Mathf.Sin(anim * 1.7f) * 4 + (moving ? 10 : 0), 0, Mathf.Cos(anim * 1.3f) * 4);
                for (int i = 0; i < 4; i++) droneRoot.GetChild(i).localRotation = Quaternion.Euler(0, anim * 2400 + i * 45, 0);
            }
            if (turretHead) turretHead.localRotation = Quaternion.identity;
        }
        void DeadUpdate(float dt)
        {
            deadT += dt;
            if (IsMolokh) // корпус заваливается навзничь
            {
                float fu = Mathf.Min(1, deadT * 2.6f);
                mb.Root.localRotation = Quaternion.Euler(-86 * fu, 0, 0);
                mb.Root.localPosition = new Vector3(0, 0.3f * fu, 0);
                return;
            }
            if (Crushed)
            {
                float k = Mathf.Clamp01(deadT / 0.12f);
                var p = transform.position; p.y = Mathf.Lerp(p.y, Fly ? 0.05f : 0, k); transform.position = p;
                transform.localScale = new Vector3(1 + 0.4f * k, Mathf.Lerp(1, 0.08f, k), 1 + 0.4f * k);
                return;
            }
            if (Fly)
            {
                var p = transform.position;
                if (p.y > 0.3f) { vy -= 19 * dt; p.y = Mathf.Max(0.3f, p.y + vy * dt); transform.position = p; transform.Rotate(200 * dt, 0, 300 * dt); }
                return;
            }
            if (T == EType.Turret) { if (turretHead) turretHead.localRotation = Quaternion.Euler(Mathf.Min(35, deadT * 120), 0, 0); return; }
            // падение: тело заваливается в сторону удара, конечности обмякают
            float u = Mathf.Clamp01(deadT / 0.55f);
            u = u * u * (3 - 2 * u);
            Vector3 axis = Vector3.Cross(Vector3.up, fallDir.sqrMagnitude > 0.01f ? fallDir : -Fwd);
            transform.rotation = Quaternion.AngleAxis(84 * u, axis) * Quaternion.Euler(0, Yaw, 0);
            transform.position = deadPos + Vector3.up * 0.16f * D.scale * u; // спина лежит на асфальте, а не под ним
            if (body != null) body.Limp(u);
        }

        // ---------- Модели дрона и турели ----------
        Transform BuildDrone(Transform root)
        {
            var r = new GameObject("Drone").transform; r.SetParent(root, false);
            var dark = Mats.Plain(D.body, 0.55f, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90 + 45;
                Vector3 o = Quaternion.Euler(0, a, 0) * Vector3.forward * 0.55f;
                var rot = new GameObject("Rotor").transform; rot.SetParent(r, false); rot.localPosition = o + Vector3.up * 0.1f;
                Body.Part(rot, Mats.Rubber, Vector3.zero, new Vector3(0.5f, 0.012f, 0.05f));
                Body.Part(rot, Mats.Rubber, Vector3.zero, new Vector3(0.05f, 0.012f, 0.5f));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90 + 45;
                Vector3 o = Quaternion.Euler(0, a, 0) * Vector3.forward * 0.55f;
                var arm = Body.Part(r, dark, o * 0.5f, new Vector3(0.06f, 0.05f, 0.55f)); arm.localRotation = Quaternion.Euler(0, a, 0);
                Body.Part(r, Mats.Metal, o + Vector3.up * 0.05f, new Vector3(0.1f, 0.1f, 0.1f));
            }
            Body.Part(r, dark, Vector3.zero, new Vector3(0.42f, 0.16f, 0.5f));
            Body.Part(r, Mats.DarkMetal, new Vector3(0, -0.12f, 0.05f), new Vector3(0.18f, 0.12f, 0.22f));
            Body.Part(r, Mats.Neon(D.accent, 25), new Vector3(0, -0.12f, 0.17f), new Vector3(0.08f, 0.05f, 0.02f));
            muzzle = Body.Part(r, Mats.DarkMetal, new Vector3(0, -0.14f, 0.28f), new Vector3(0.04f, 0.04f, 0.16f));
            return r;
        }
        void BuildTurret(Transform root)
        {
            var dark = Mats.Plain(D.body, 0.5f, 0.8f);
            Body.Part(root, dark, new Vector3(0, 0.35f, 0), new Vector3(0.8f, 0.7f, 0.8f));
            Body.Part(root, Mats.DarkMetal, new Vector3(0, 0.78f, 0), new Vector3(0.5f, 0.16f, 0.5f));
            turretHead = new GameObject("Head").transform; turretHead.SetParent(root, false); turretHead.localPosition = new Vector3(0, 1.05f, 0);
            Body.Part(turretHead, dark, Vector3.zero, new Vector3(0.6f, 0.38f, 0.7f));
            Body.Part(turretHead, Mats.Neon(D.accent, 25), new Vector3(0, 0.05f, 0.36f), new Vector3(0.3f, 0.06f, 0.02f));
            Body.Part(turretHead, Mats.DarkMetal, new Vector3(-0.14f, -0.06f, 0.6f), new Vector3(0.07f, 0.07f, 0.55f));
            Body.Part(turretHead, Mats.DarkMetal, new Vector3(0.14f, -0.06f, 0.6f), new Vector3(0.07f, 0.07f, 0.55f));
            muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(turretHead, false); muzzle.localPosition = new Vector3(0, -0.06f, 0.9f);
        }

        void OnDestroy() { All.Remove(this); }
    }

    static class VecExt { public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; } }
}
