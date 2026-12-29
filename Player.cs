using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    public struct WDef { public string name; public float dmg, cd; public int mag; public float rel, spread; public int pellets; public bool auto; public float kick; }

    // Игрок от первого лица: движение, четыре ствола из C++ версии, прицеливание, здоровье, смерть.
    public partial class Player : MonoBehaviour
    {
        public static Player I;
        public static readonly WDef[] WD =
        {
            new WDef { name = "Пистолет «Оса»", dmg = 24, cd = 0.20f, mag = 12, rel = 1.1f, spread = 0.006f, pellets = 1, kick = 1.2f },
            new WDef { name = "ПП «Шквал»", dmg = 12, cd = 0.075f, mag = 30, rel = 1.5f, spread = 0.028f, pellets = 1, auto = true, kick = 0.7f },
            new WDef { name = "Дробовик «Довод»", dmg = 10, cd = 0.75f, mag = 6, rel = 1.9f, spread = 0.075f, pellets = 8, kick = 4.5f },
            new WDef { name = "Винтовка «Луч»", dmg = 85, cd = 0.95f, mag = 5, rel = 2.0f, spread = 0.001f, pellets = 1, kick = 5f },
            new WDef { name = "Катана «Игла»", dmg = 55, cd = 0.42f, mag = 0, rel = 0, spread = 0, pellets = 1, auto = true, kick = 0 },
        };
        public const int KATANA = 4;
        // Модификации стволов (мастерская Калибра): битовая маска на каждый ствол.
        public const int MOD_SIL = 1, MOD_SCOPE = 2, MOD_MAG = 4, MOD_AP = 8;
        public static readonly string[] MOD_NAME = { "Глушитель", "Оптика", "Расширенный магазин", "Бронебойные патроны" };
        public static readonly string[] MOD_DESC = { "тише выстрел, враги слышат за 12 м вместо 38", "сильнее приближение и меньше разброс в прицеле", "магазин в полтора раза больше", "+35% урона по технике и броне ОКВ" };
        public static readonly int[] MOD_PRICE = { 450, 600, 500, 700 };
        public readonly int[] Mods = new int[4];
        readonly GameObject[,] modVis = new GameObject[4, 4];
        readonly Vector3[] muzzle0 = new Vector3[4];
        public int MagCap(int w) => w >= KATANA ? 0 : (Mods[w] & MOD_MAG) != 0 ? WD[w].mag * 3 / 2 : WD[w].mag;
        public bool Has5 => Has[KATANA];
        public bool Blocking => Weapon == KATANA && Aiming;
        // Взгляд через прицел: оружие прячется, HUD рисует сетку или точку коллиматора.
        public bool Scoped => Weapon < KATANA && (Weapon == 3 || (Mods[Weapon] & MOD_SCOPE) != 0);
        public bool ScopeView => Scoped && aimT > 0.85f && !Dead && (Cars.I == null || Cars.I.Driving == null);
        float swingT, lean;
        public Camera Cam;
        CharacterController cc;
        public float Yaw, Pitch;
        Vector3 vel;
        public Vector3 Velocity => vel;
        float eyeH = 1.65f, bob, recoil, kick, flashT, fireCd, reloadT, swayX, swayY, landT, switchT, aimT, sinceHurt = 99, deadT;
        public int Weapon;
        public readonly int[] Mag = { 12, 30, 6, 5, 0 }, Reserve = { 48, 90, 18, 10, 0 };
        public float Hp = 100, MaxHp = 100;
        public int Stims = 2, Nades;
        public bool Locked = true, Dead, Crouching, Aiming;
        public float ReloadFrac => reloadT > 0 && WD[Weapon].rel > 0 ? 1 - reloadT / WD[Weapon].rel : 0;
        public Vector3 Eye => Cars.I != null && Cars.I.Driving != null ? Cars.I.Driving.P + Vector3.up * 1.2f : Cam.transform.position;
        bool wasGround = true;
        readonly Transform[] guns = new Transform[5];
        readonly Transform[] muzzles = new Transform[5];
        Transform holder, slide;
        Light muzzleLight;
        GameObject muzzleFlash;
        public static readonly Vector3 Respawn = new Vector3(270, 0.2f, 279);
        public Exo Exo;
        public readonly bool[] Has = { true, true, true, true, false };
        float dashCd, dashT; int jumps;
        public void Teleport(Vector3 p, float yaw) { cc.enabled = false; transform.position = p; cc.enabled = true; Yaw = yaw; Pitch = 0; vel = Vector3.zero; }
        // Оружие в руках видно, только если оно есть.
        public void ShowGun() { for (int i = 0; i < 5; i++) guns[i].gameObject.SetActive(i == Weapon && Has[i]); holder.gameObject.SetActive(Exo == null || !Exo.Worn); }
        public void ExitCar()
        {
            if (Cars.I.Driving == null) return;
            if (riderRoot) riderRoot.gameObject.SetActive(false);
            Vector3 o = Cars.I.Exit();
            cc.enabled = false; transform.position = o; cc.enabled = true;
            vel = Vector3.zero; Pitch = 0; camPos = Vector3.zero;
            Cam.transform.localPosition = new Vector3(0, eyeH, 0); Cam.fieldOfView = 72;
            ShowGun();
        }
        public Vector2 ViewBob, Sway;
        float shake;
        public void Shake(float s) { shake = Mathf.Max(shake, s); Rumble.Add(s * 1.2f, s * 0.8f, 0.12f + s * 0.5f); } // тряска камеры — и вибрация
        // Каркас надет: выше глаза, крупнее тело, оружие убрано.
        public void SetExo(bool on)
        {
            holder.gameObject.SetActive(!on);
            cc.height = on ? 3.4f : 1.8f; cc.radius = on ? 0.8f : 0.35f; cc.center = new Vector3(0, cc.height / 2, 0);
            reloadT = 0;
        }

        public void Setup()
        {
            I = this;
            gameObject.layer = 9;
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.4f; cc.slopeLimit = 50;

            var cgo = new GameObject("Camera");
            cgo.transform.SetParent(transform, false);
            cgo.transform.localPosition = new Vector3(0, eyeH, 0);
            Cam = cgo.AddComponent<Camera>();
            Cam.fieldOfView = 72; Cam.nearClipPlane = 0.03f; Cam.farClipPlane = 1500;
            cgo.tag = "MainCamera";
            var hd = cgo.AddComponent<HDAdditionalCameraData>();
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            cgo.AddComponent<AudioListener>();
            var rv = cgo.AddComponent<AudioReverbFilter>(); rv.reverbPreset = AudioReverbPreset.City;
            BuildGuns();
        }

        // ---------- Модели оружия ----------
        static Transform P(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz)
        {
            var t = Body.Part(p, m, new Vector3(x, y, z), new Vector3(sx, sy, sz));
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }
        void BuildGuns()
        {
            holder = new GameObject("Guns").transform;
            holder.SetParent(Cam.transform, false);
            var dk = Mats.DarkMetal; var mt = Mats.Metal; var rb = Mats.Rubber;
            var cyan = Mats.Neon(new Color32(40, 230, 255, 255), 30); var pink = Mats.Neon(new Color32(255, 45, 150, 255), 20);
            var yel = Mats.Neon(new Color32(255, 220, 60, 255), 25);
            for (int w = 0; w < 5; w++)
            {
                var g = new GameObject(WD[w].name).transform; g.SetParent(holder, false);
                guns[w] = g;
                float mz;
                switch (w)
                {
                    case 0: // пистолет
                        P(g, dk, 0, -0.005f, 0.02f, 0.045f, 0.05f, 0.2f);
                        slide = new GameObject("Slide").transform; slide.SetParent(g, false);
                        P(slide, mt, 0, 0.035f, 0.025f, 0.05f, 0.04f, 0.23f);
                        for (int i = 0; i < 6; i++) P(slide, dk, 0, 0.04f, -0.06f + i * 0.012f, 0.052f, 0.03f, 0.004f);
                        P(g, dk, 0, 0.03f, 0.15f, 0.022f, 0.022f, 0.04f);
                        P(g, rb, 0, -0.075f, -0.05f, 0.042f, 0.12f, 0.06f).localRotation = Quaternion.Euler(-14, 0, 0);
                        (magT[0] = P(g, Mats.Metal, 0, -0.086f, -0.048f, 0.034f, 0.11f, 0.046f)).localRotation = Quaternion.Euler(-14, 0, 0); // магазин в рукояти, снизу торчит пятка
                        P(g, cyan, 0.026f, 0, 0.04f, 0.003f, 0.008f, 0.12f);
                        // прицельные «три точки»: мушка-пенёк и целик с прорезью; верх мушки — на линии взгляда при прицеливании
                        {
                            var sightM = Mats.Plain(new Color32(14, 14, 16, 255), 0.35f, 0.6f);
                            var dotF = Mats.Neon(new Color32(255, 150, 60, 255), 9); // мушка — оранжевая, целик — зелёный: глаз сразу видит, где перед
                            var dotR = Mats.Neon(new Color32(120, 255, 150, 255), 3);
                            P(slide, sightM, 0, 0.0605f, 0.128f, 0.0055f, 0.011f, 0.014f);            // мушка
                            P(slide, sightM, 0, 0.0565f, 0.131f, 0.009f, 0.003f, 0.02f);              // её основание
                            Body.Part(slide, dotF, new Vector3(0, 0.0612f, 0.1205f), new Vector3(0.0042f, 0.0042f, 0.0012f), PrimitiveType.Sphere)
                                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                            P(slide, sightM, 0, 0.0565f, -0.086f, 0.038f, 0.004f, 0.016f);            // основание целика
                            for (int s = -1; s <= 1; s += 2)
                            {
                                P(slide, sightM, s * 0.0115f, 0.0605f, -0.086f, 0.012f, 0.009f, 0.016f); // щёчки целика, прорезь 1 см
                                Body.Part(slide, dotR, new Vector3(s * 0.0115f, 0.0605f, -0.0945f), new Vector3(0.003f, 0.003f, 0.001f), PrimitiveType.Sphere)
                                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                            }
                        }
                        mz = 0.2f; break;
                    case 1: // пистолет-пулемёт
                        P(g, dk, 0, 0, 0.02f, 0.055f, 0.08f, 0.3f);
                        P(g, mt, 0, 0.05f, 0.02f, 0.04f, 0.02f, 0.26f);
                        P(g, dk, 0, 0.012f, 0.22f, 0.03f, 0.03f, 0.12f);
                        (magT[1] = P(g, rb, 0, -0.1f, 0.06f, 0.035f, 0.16f, 0.05f)).localRotation = Quaternion.Euler(10, 0, 0); // магазин
                        P(g, rb, 0, -0.06f, 0.2f, 0.03f, 0.085f, 0.034f).localRotation = Quaternion.Euler(8, 0, 0); // передняя рукоятка под кожухом — левая рука держит её, а не магазин
                        P(g, rb, 0, -0.08f, -0.08f, 0.04f, 0.11f, 0.06f).localRotation = Quaternion.Euler(-14, 0, 0);
                        P(g, dk, 0, 0.0f, -0.2f, 0.03f, 0.05f, 0.14f);
                        P(g, yel, 0.029f, 0.01f, 0.05f, 0.003f, 0.01f, 0.16f);
                        mz = 0.3f; break;
                    case 2: // дробовик
                        P(g, dk, 0, 0.0f, 0.1f, 0.06f, 0.07f, 0.48f);
                        P(g, mt, 0, 0.035f, 0.18f, 0.035f, 0.035f, 0.5f);
                        forend = P(g, rb, 0, -0.035f, 0.2f, 0.06f, 0.05f, 0.18f); // цевьё
                        P(g, Mats.Plain(new Color32(70, 45, 30, 255), 0.4f, 0), 0, -0.04f, -0.2f, 0.05f, 0.1f, 0.24f); // приклад
                        P(g, rb, 0, -0.08f, -0.06f, 0.04f, 0.1f, 0.05f).localRotation = Quaternion.Euler(-14, 0, 0);
                        P(g, pink, 0.032f, 0.0f, 0.05f, 0.003f, 0.012f, 0.2f);
                        mz = 0.45f; break;
                    case KATANA: // катана: обмотанная рукоять, цуба, клинок с неоновой кромкой
                        {
                            var steel = Mats.Plain(new Color32(190, 196, 206, 255), 0.92f, 1f);
                            P(g, rb, 0, 0, 0, 0.032f, 0.032f, 0.26f);
                            for (int i = 0; i < 6; i++) P(g, Mats.Plain(new Color32(60, 20, 30, 255), 0.3f, 0), 0, 0, -0.1f + i * 0.04f, 0.036f, 0.036f, 0.012f).localRotation = Quaternion.Euler(0, 0, 45);
                            P(g, dk, 0, 0, 0.135f, 0.08f, 0.012f, 0.06f);   // цуба
                            P(g, mt, 0, 0, 0.15f, 0.03f, 0.04f, 0.03f);     // хабаки
                            P(g, steel, 0, 0.004f, 0.53f, 0.007f, 0.03f, 0.74f); // клинок
                            P(g, cyan, 0, -0.012f, 0.53f, 0.003f, 0.004f, 0.72f); // кромка
                            P(g, steel, 0, 0.0f, 0.92f, 0.007f, 0.022f, 0.06f).localRotation = Quaternion.Euler(30, 0, 0); // остриё
                        }
                        mz = 0.9f; break;
                    default: // винтовка с прицелом
                        P(g, dk, 0, 0.0f, 0.12f, 0.05f, 0.07f, 0.6f);
                        P(g, mt, 0, 0.012f, 0.5f, 0.025f, 0.025f, 0.3f);
                        P(g, dk, 0, 0.085f, 0.08f, 0.045f, 0.045f, 0.2f); // прицел
                        P(g, cyan, 0, 0.085f, 0.181f, 0.035f, 0.035f, 0.003f);
                        P(g, rb, 0, -0.08f, -0.02f, 0.04f, 0.11f, 0.05f).localRotation = Quaternion.Euler(-14, 0, 0);
                        P(g, dk, 0, -0.03f, -0.24f, 0.045f, 0.1f, 0.22f);
                        magT[3] = P(g, rb, 0, -0.07f, 0.12f, 0.035f, 0.1f, 0.05f); // магазин
                        mz = 0.66f; break;
                }
                muzzles[w] = new GameObject("Muzzle").transform; muzzles[w].SetParent(g, false);
                muzzles[w].localPosition = new Vector3(0, w == 2 ? 0.035f : 0.02f, mz);
                g.gameObject.SetActive(w == 0);
                if (w < 4)
                {
                    muzzle0[w] = muzzles[w].localPosition;
                    var mp = muzzles[w].localPosition;
                    // глушитель — на стволе, оптика — сверху, длинный магазин — снизу, бронебойные — красная метка
                    var sil = new GameObject("Silencer").transform; sil.SetParent(g, false);
                    P(sil, dk, mp.x, mp.y, mp.z + 0.09f, 0.04f, 0.04f, 0.18f); P(sil, mt, mp.x, mp.y, mp.z + 0.005f, 0.044f, 0.044f, 0.012f);
                    modVis[w, 0] = sil.gameObject;
                    var sc = new GameObject("Scope").transform; sc.SetParent(g, false);
                    if (w == 3) { P(sc, dk, 0, 0.085f, 0.08f, 0.06f, 0.06f, 0.28f); P(sc, cyan, 0, 0.085f, 0.221f, 0.05f, 0.05f, 0.003f); }
                    else { P(sc, dk, 0, w == 0 ? 0.085f : 0.09f, w == 0 ? 0.0f : 0.02f, 0.035f, 0.035f, 0.12f); P(sc, pink, 0, w == 0 ? 0.085f : 0.09f, w == 0 ? 0.061f : 0.081f, 0.026f, 0.026f, 0.003f); }
                    modVis[w, 1] = sc.gameObject;
                    var mg = new GameObject("ExtMag").transform; mg.SetParent(g, false);
                    P(mg, rb, 0, w == 0 ? -0.16f : -0.2f, w == 0 ? -0.06f : 0.06f, 0.034f, 0.12f, 0.05f);
                    modVis[w, 2] = mg.gameObject;
                    var ap = new GameObject("AP").transform; ap.SetParent(g, false);
                    P(ap, Mats.Neon(new Color32(255, 50, 40, 255), 4), 0.03f, -0.01f, 0.0f, 0.002f, 0.006f, 0.05f);
                    modVis[w, 3] = ap.gameObject;
                }
            }
            ApplyMods();
            muzzleFlash = P(holder, Mats.Flash, 0, 0, 0, 0.045f, 0.045f, 0.07f).gameObject;
            muzzleFlash.SetActive(false);
            muzzleLight = Atmos.MakeLight(holder, LightType.Point, new Color(1f, 0.7f, 0.4f), 500, 7);
            muzzleLight.enabled = false;
            muzzleLight.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0;
            BuildArms();
        }

        // ---------- Руки от первого лица ----------
        // Кисти прикреплены к оружию (обхват рукояти / цевья), предплечья каждый кадр тянутся от запястья
        // к локтю, который «висит» у края экрана в системе камеры, — так руки идут за отдачей, покачиванием и прицеливанием.
        struct Arm { public Transform wrist, skin, sleeve, cuff, hand; public Vector3 elbow, restP; public Quaternion restR; public bool left; }
        readonly List<Arm>[] arms = new List<Arm>[6]; // 0–4 оружие, 5 — пустые руки
        static readonly Vector3 HIP = new Vector3(0.17f, -0.15f, 0.52f);
        Material skinM, gloveM, sleeveM, cuffM;
        Transform Bit(Transform p, Material m, Vector3 pos, Vector3 s, PrimitiveType t = PrimitiveType.Cube, float rx = 0, float ry = 0, float rz = 0)
        {
            var x = Body.Part(p, m, pos, s, t);
            x.localRotation = Quaternion.Euler(rx, ry, rz);
            x.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return x;
        }
        void AddArm(Transform g, Transform wrist, Vector3 elbow, int w, Transform hand, bool left)
        {
            var a = new Arm { wrist = wrist, elbow = elbow, hand = hand, restP = hand.localPosition, restR = hand.localRotation, left = left };
            a.skin = Bit(g, skinM, Vector3.zero, Vector3.one, PrimitiveType.Cylinder);
            a.sleeve = Bit(g, sleeveM, Vector3.zero, Vector3.one, PrimitiveType.Cylinder);
            a.cuff = Bit(g, cuffM, Vector3.zero, Vector3.one, PrimitiveType.Cylinder);
            (arms[w] ??= new List<Arm>()).Add(a);
        }
        // Кулак вокруг рукояти. Система рукояти: y — вдоль рукояти, z — вперёд (к пальцам), x — наружу для правой руки.
        Transform Fist(Transform g, int w, Vector3 at, Vector3 rot, bool left, Vector3 elbow)
        {
            float s = left ? -1 : 1;
            var h = new GameObject(left ? "HandL" : "HandR").transform; h.SetParent(g, false);
            h.localPosition = at; h.localRotation = Quaternion.Euler(rot);
            Bit(h, gloveM, new Vector3(s * 0.028f, -0.004f, -0.008f), new Vector3(0.03f, 0.1f, 0.085f), PrimitiveType.Sphere);     // тыльная сторона кисти (беспалая перчатка), скруглённая
            Bit(h, gloveM, new Vector3(s * 0.02f, -0.004f, 0.022f), new Vector3(0.026f, 0.042f, 0.026f), PrimitiveType.Capsule);   // костяшки
            Bit(h, cuffM, new Vector3(s * 0.0425f, 0.012f, -0.008f), new Vector3(0.002f, 0.004f, 0.05f));                         // неоновая строчка
            Bit(h, gloveM, new Vector3(s * 0.012f, -0.034f, -0.036f), new Vector3(0.05f, 0.042f, 0.042f), PrimitiveType.Sphere); // основание ладони
            for (int i = 0; i < 4; i++)
            {
                float y = 0.031f - i * 0.0195f, len = i == 3 ? 0.042f : 0.052f;
                var fing = Bit(h, skinM, new Vector3(s * 0.006f, y, 0.034f), new Vector3(0.0185f, len * 0.5f, 0.0185f), PrimitiveType.Capsule, 0, 0, 90); // фаланги поперёк рукояти
                if (!left && i == 0 && w < 5) trig[w] = fing; // указательный — на спуске
                Bit(h, skinM, new Vector3(-s * 0.021f, y, 0.022f), new Vector3(0.017f, 0.012f, 0.017f), PrimitiveType.Capsule, 90, 0, 0);     // загнутые кончики
            }
            Bit(h, skinM, new Vector3(-s * 0.027f, 0.04f, -0.004f), new Vector3(0.02f, 0.03f, 0.02f), PrimitiveType.Capsule, 78, 0, 0);       // большой палец
            var wr = new GameObject("Wrist").transform; wr.SetParent(h, false); wr.localPosition = new Vector3(s * 0.02f, -0.04f, -0.062f);
            AddArm(g, wr, elbow, w, h, left);
            return h;
        }
        // Ладонь снизу под цевьём: пальцы обхватывают дальний бок, большой палец — ближний.
        void Cradle(Transform g, int w, Vector3 at, Vector3 elbow)
        {
            var h = new GameObject("HandL").transform; h.SetParent(g, false); h.localPosition = at;
            Bit(h, gloveM, new Vector3(0, -0.04f, -0.004f), new Vector3(0.075f, 0.03f, 0.095f), PrimitiveType.Sphere); // ладонь, скруглённая
            Bit(h, cuffM, new Vector3(0, -0.0515f, -0.004f), new Vector3(0.05f, 0.002f, 0.004f));
            for (int i = 0; i < 4; i++)
                Bit(h, skinM, new Vector3(0.038f, -0.016f, 0.03f - i * 0.0195f), new Vector3(0.0185f, 0.024f, 0.0185f), PrimitiveType.Capsule, 0, 0, -12);
            Bit(h, skinM, new Vector3(-0.037f, -0.02f, 0.006f), new Vector3(0.02f, 0.032f, 0.02f), PrimitiveType.Capsule, 80, 0, 0);
            var wr = new GameObject("Wrist").transform; wr.SetParent(h, false); wr.localPosition = new Vector3(-0.012f, -0.062f, -0.06f);
            AddArm(g, wr, elbow, w, h, true);
        }
        void BuildArms()
        {
            // свои копии материалов: под дождём руки и рукава намокают, прохожих это не касается
            skinM = new Material(Mats.Human(new Color32(196, 148, 118, 255), Mats.SKIN));
            gloveM = new Material(Mats.Human(new Color32(26, 27, 32, 255), Mats.SYNTH));
            sleeveM = new Material(Mats.Human(new Color32(30, 30, 38, 255), Mats.LEATHER));
            cuffM = Mats.Neon(new Color32(40, 230, 255, 255), 2);
            Vector3 eR = new Vector3(0.25f, -0.4f, 0.16f), eL = new Vector3(-0.12f, -0.42f, 0.26f);
            // пистолет: хват двумя руками, левая обхватывает правую снизу
            Fist(guns[0], 0, new Vector3(0, -0.075f, -0.045f), new Vector3(-14, 0, 0), false, eR);
            Fist(guns[0], 0, new Vector3(-0.012f, -0.1f, -0.004f), new Vector3(-14, 0, 0), true, new Vector3(-0.05f, -0.45f, 0.2f));
            // пистолет-пулемёт: рукоять и передняя рукоятка (впереди магазина)
            Fist(guns[1], 1, new Vector3(0, -0.08f, -0.08f), new Vector3(-14, 0, 0), false, eR);
            Fist(guns[1], 1, new Vector3(0, -0.065f, 0.2f), new Vector3(8, 0, 0), true, eL);
            // дробовик: рукоять и цевьё
            Fist(guns[2], 2, new Vector3(0, -0.08f, -0.06f), new Vector3(-14, 0, 0), false, eR);
            Cradle(guns[2], 2, new Vector3(0, -0.035f, 0.21f), eL);
            // винтовка: рукоять и цевьё впереди магазина
            Fist(guns[3], 3, new Vector3(0, -0.08f, -0.02f), new Vector3(-14, 0, 0), false, eR);
            Cradle(guns[3], 3, new Vector3(0, -0.035f, 0.3f), eL);
            // катана: обе кисти на рукояти, левая у цубы, правая ниже — у навершия
            Fist(guns[KATANA], KATANA, new Vector3(0, 0, -0.055f), new Vector3(90, 0, 0), false, new Vector3(0.24f, -0.42f, 0.1f));
            Fist(guns[KATANA], KATANA, new Vector3(0, 0, 0.075f), new Vector3(90, 0, 0), true, new Vector3(0.02f, -0.46f, 0.12f));
            BuildExtras();
        }
        void ArmsUpdate()
        {
            var list = arms[ArmSet]; if (list == null) return;
            Vector3 off = ((armBase ?? holder.localPosition) - HIP) * 0.6f; // во время броска катаны локти остаются там, где были
            foreach (var a in list)
            {
                Vector3 w = a.wrist.position, e = Cam.transform.TransformPoint(a.elbow + off);
                Vector3 d = e - w; float L = d.magnitude; if (L < 0.01f) continue;
                Vector3 n = d / L; Quaternion q = Quaternion.FromToRotation(Vector3.up, n);
                // запястье (кожа), манжета куртки и рукав до локтя и дальше за край экрана
                a.skin.SetPositionAndRotation(w + n * 0.035f, q); a.skin.localScale = new Vector3(0.048f, 0.04f, 0.044f);
                a.cuff.SetPositionAndRotation(w + n * 0.075f, q); a.cuff.localScale = new Vector3(0.087f, 0.0025f, 0.087f);
                float sl = L + 0.2f;
                a.sleeve.SetPositionAndRotation(w + n * (0.07f + sl * 0.5f), q); a.sleeve.localScale = new Vector3(0.084f, sl * 0.5f, 0.084f);
            }
        }

        // ---------- Осмотр оружия ----------
        // Три постановки: пистолет (боком, проверка патронника, другим боком), длинные стволы (тяжелее: бок, ствол вверх
        // и шлепок по магазину, другой бок), катана (подбросить одной рукой с оборотом в воздухе и поймать — см. KatanaToss).
        float inspT, pressCheck;
        static readonly float[][] IT = {
            new[] { 0f, 0.38f, 0.95f, 1.2f, 1.58f, 1.85f, 2.25f, 2.85f, 3.25f, 3.6f },
            new[] { 0f, 0.5f, 1.25f, 1.6f, 2.0f, 2.3f, 2.5f, 3.2f, 3.7f, 4.2f },
            new[] { 0f, 0.35f, 0.55f, 0.65f, 1.35f, 1.45f, 1.9f, 2.2f, 2.7f, 3.0f } };
        static readonly Vector3[][] IP = {
            new[] { Vector3.zero, new Vector3(-0.1f, 0.05f, -0.07f), new Vector3(-0.106f, 0.056f, -0.075f), new Vector3(-0.085f, 0.045f, -0.06f), new Vector3(-0.085f, 0.045f, -0.06f),
                    new Vector3(-0.1f, 0.05f, -0.065f), new Vector3(-0.12f, 0.06f, -0.07f), new Vector3(-0.122f, 0.058f, -0.072f), new Vector3(-0.02f, 0.008f, -0.01f), Vector3.zero },
            new[] { Vector3.zero, new Vector3(-0.12f, 0.04f, -0.04f), new Vector3(-0.125f, 0.046f, -0.05f), new Vector3(-0.1f, 0.07f, -0.03f), new Vector3(-0.1f, 0.062f, -0.035f),
                    new Vector3(-0.1f, 0.042f, -0.035f), new Vector3(-0.1f, 0.06f, -0.035f), new Vector3(-0.13f, 0.05f, -0.05f), new Vector3(-0.02f, 0.005f, -0.01f), Vector3.zero },
            new[] { Vector3.zero, new Vector3(-0.04f, -0.02f, 0.02f), new Vector3(-0.04f, -0.07f, 0.02f), new Vector3(-0.04f, 0.01f, 0.02f), new Vector3(-0.04f, 0f, 0.02f), new Vector3(-0.04f, -0.06f, 0.02f), new Vector3(-0.06f, 0.01f, 0.04f), new Vector3(-0.04f, 0f, 0.02f), new Vector3(-0.01f, 0f, 0f), Vector3.zero } };
        static readonly Vector3[][] IR = {
            new[] { Vector3.zero, new Vector3(-6, -38, 28), new Vector3(-4, -44, 33), new Vector3(-3, -18, 8), new Vector3(-3, -18, 8),
                    new Vector3(-6, 10, -20), new Vector3(-8, 40, -58), new Vector3(-6, 44, -62), new Vector3(3, -4, 6), Vector3.zero },
            new[] { Vector3.zero, new Vector3(-4, -30, 30), new Vector3(-3, -34, 36), new Vector3(-22, -8, -6), new Vector3(-20, -6, -4),
                    new Vector3(-13, -6, -4), new Vector3(-20, -6, -4), new Vector3(-6, 30, -40), new Vector3(3, -3, 5), Vector3.zero },
            new[] { Vector3.zero, new Vector3(10, -10, 15), new Vector3(16, -10, 15), new Vector3(4, -10, 15), new Vector3(6, -10, 15), new Vector3(16, -10, 15), new Vector3(22, -24, 48), new Vector3(10, -10, 15), new Vector3(2, -2, 3), Vector3.zero } };
        // события: x — время, y — звук (0 — щелчок механизма, 1 — удар ладонью, 2 — звон клинка), z — громкость
        static readonly Vector3[][] IEV = {
            new[] { new Vector3(0.3f, 0, 0.18f), new Vector3(1.24f, 0, 0.3f), new Vector3(1.6f, 0, 0.35f), new Vector3(2.2f, 0, 0.15f) },
            new[] { new Vector3(0.4f, 0, 0.2f), new Vector3(2.3f, 1, 0.35f), new Vector3(2.32f, 0, 0.3f), new Vector3(3.1f, 0, 0.15f) },
            new[] { new Vector3(0.6f, 2, 0.3f), new Vector3(1.36f, 1, 0.35f), new Vector3(1.85f, 2, 0.2f), new Vector3(2.62f, 0, 0.2f) } };
        int InspKind => Weapon == KATANA ? 2 : Weapon == 0 ? 0 : 1;
        public float InspectLen => IT[InspKind][IT[InspKind].Length - 1];
        // Сплайн Катмулла–Рома по ключам; первый и последний отрезки сглажены по времени, чтобы начало и конец были без рывка.
        static void InspPose(int k, float t, out Vector3 p, out Vector3 r)
        {
            var T = IT[k]; int n = T.Length, i = 0;
            while (i < n - 2 && t > T[i + 1]) i++;
            float s = Mathf.Clamp01((t - T[i]) / (T[i + 1] - T[i]));
            if (i == 0 || i == n - 2) s = Mathf.SmoothStep(0, 1, s);
            int a = Mathf.Max(0, i - 1), d = Mathf.Min(n - 1, i + 2);
            p = CR(IP[k][a], IP[k][i], IP[k][i + 1], IP[k][d], s);
            r = CR(IR[k][a], IR[k][i], IR[k][i + 1], IR[k][d], s);
        }
        static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float s)
        {
            float s2 = s * s, s3 = s2 * s;
            return 0.5f * (2 * p1 + (p2 - p0) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s2 + (3 * p1 - p0 - 3 * p2 + p3) * s3);
        }
        public void Inspect() { if (reloadT <= 0 && switchT <= 0 && !Aiming && inspT <= 0) inspT = InspectLen; }
        public float InspectT => inspT;

        // Видимость насадок и вынос дульного среза под глушитель.
        public void ApplyMods()
        {
            for (int w = 0; w < 4; w++)
            {
                for (int m = 0; m < 4; m++) modVis[w, m].SetActive((Mods[w] & (1 << m)) != 0);
                muzzles[w].localPosition = muzzle0[w] + ((Mods[w] & MOD_SIL) != 0 ? new Vector3(0, 0, 0.18f) : Vector3.zero);
            }
        }

        // ---------- Катана: рубящий удар по дуге перед игроком ----------
        void Slash()
        {
            if (fireCd > 0 || switchT > 0 || Blocking) return;
            fireCd = WD[KATANA].cd; swingT = 0.28f; inspT = 0;
            Sfx.I.Play(Sfx.I.dash, 0.6f, 1.5f);
            var st = Story.I;
            Vector3 eye = Eye, f = Cam.transform.forward;
            bool hit = false;
            foreach (var e in Enemy.All)
            {
                if (e.Dead || e.FriendT > 0) continue;
                Vector3 d = e.Center - eye; float l = d.magnitude;
                if (l < 3.3f + e.D.scale * 0.4f && Vector3.Dot(d / l, f) > 0.5f)
                {
                    float dmg = WD[KATANA].dmg * (1 + 0.12f * (st ? st.Attr[0] : 0)) * (e.State < 2 ? 2f : 1) * (st && st.Perk[11] ? 1.4f : 1);
                    e.Damage(dmg, false, e.Center, f);
                    if (!e.Dead) e.Wound(e.Center + Vector3.down * 0.5f * e.D.scale);
                    Fx.I.Sparks(e.Center, -f, 10);
                    hit = true;
                }
            }
            foreach (var c in People.I.All)
                if (c.Civ && !c.Dead && Vector3.Distance(c.transform.position + Vector3.up, eye + f * 1.5f) < 1.8f) c.Kill(f, c.transform.position + Vector3.up);
            if (hit) { Sfx.I.Play(Sfx.I.punch, 0.6f, 1.6f); Shake(0.1f); Rumble.Add(0.5f, 0.6f, 0.14f); } else Rumble.Add(0.05f, 0.25f, 0.08f); // взмах — лёгкий, попадание — тяжёлый
            Enemy.Noise(transform.position, 10);
        }

        // ---------- Стрельба ----------
        public void Fire()
        {
            if (Holstered) { Holster(false); return; }
            if (tdT > 0 || mantleT > 0 || wallK > 0.85f) return;
            if (Weapon == KATANA) { if (Has[KATANA] && !Dead) Slash(); return; }
            var w = WD[Weapon];
            if (fireCd > 0 || reloadT > 0 || switchT > 0 || Dead || !Has[Weapon]) return;
            if (Mag[Weapon] <= 0) { StartReload(); return; }
            Mag[Weapon]--; fireCd = w.cd; inspT = 0;
            bool sil = (Mods[Weapon] & MOD_SIL) != 0, ap = (Mods[Weapon] & MOD_AP) != 0;
            // с глушителем — отдельный звук (хлопок и лязг затвора), высота по калибру
            if (sil) Sfx.I.Gun2D(Sfx.G.Suppressed, 0.6f, (Weapon == 1 ? 1.12f : Weapon == 2 ? 0.78f : Weapon == 3 ? 0.86f : 1) * Random.Range(0.97f, 1.03f));
            else Sfx.I.Gun2D((Sfx.G)Weapon, 0.75f, Random.Range(0.97f, 1.03f));
            var stp = Story.I; float steady = stp && stp.Perk[0] ? 0.75f : 1;
            recoil += w.kick * steady; kick = 1; flashT = sil ? 0.0f : 0.05f;
            // отдача в руки: дробовик и винтовка бьют низким мотором, пистолет и ПП — короткая дрожь
            float rs = sil ? 0.6f : 1; switch (Weapon) { case 0: Rumble.Add(0.15f * rs, 0.55f * rs, 0.09f); break; case 1: Rumble.Add(0.12f * rs, 0.4f * rs, 0.06f); break; case 2: Rumble.Add(0.8f * rs, 0.9f * rs, 0.2f); break; default: Rumble.Add(0.6f * rs, 0.85f * rs, 0.16f); break; }
            Yaw += Random.Range(-1f, 1f) * w.kick * 0.15f;
            float sp = steady * w.spread * (Aiming ? ((Mods[Weapon] & MOD_SCOPE) != 0 ? 0.2f : 0.4f) : 1) * (Crouching ? 0.8f : 1);
            Vector3 from = TpMuzzle ? TpMuzzle.position : muzzles[Weapon].position;
            var tracerM = Weapon == 3 ? Mats.UnlitAdd(new Color32(40, 230, 255, 255), 8) : Mats.Tracer;
            for (int k = 0; k < w.pellets; k++)
            {
                Vector3 d = (Cam.transform.forward + Cam.transform.right * Random.Range(-1f, 1f) * sp + Cam.transform.up * Random.Range(-1f, 1f) * sp).normalized;
                Vector3 end = Eye + d * 200;
                if (Physics.Raycast(Eye, d, out var hit, 200, ~(1 << 9), QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var e = hit.collider.GetComponentInParent<Enemy>();
                    if (e != null && e.FriendT > 0) { }
                    else if (e != null)
                    {
                        bool head = e.IsHead(hit.point);
                        var st = Story.I;
                        float dmg = w.dmg * (1 + 0.06f * (st ? st.Attr[1] : 0)) * (e.State < 2 ? 1.8f : 1);
                        if (ap && (e.D.mech || e.T == EType.Elite || e.T == EType.Collector || e.IsMolokh)) dmg *= 1.35f;
                        dmg *= head ? 1 : e.PartMul(hit.point);
                        if (head) dmg *= 2 * (st && st.Perk[2] ? 1.25f : 1) * (st && st.Cw[5] ? 1.5f : 1) * (1 + 0.08f * (st ? st.Attr[4] : 0));
                        e.Damage(dmg, head, hit.point, d);
                        if (!head && !e.Dead) e.Wound(hit.point);
                    }
                    else if (hit.collider.GetComponentInParent<Person>() is Person who) { if (People.I.Killable(who)) who.Kill(d, hit.point); }
                    else { Fx.I.Sparks(hit.point, hit.normal, w.pellets > 1 ? 5 : 16); Fx.I.Mark(hit.point, hit.normal); }
                }
                Fx.I.Tracer(from, end, tracerM, Weapon == 3 ? 0.02f : 0.012f, Weapon == 3 ? 0.12f : 0.06f);
            }
            Enemy.Noise(transform.position, sil ? 12 : 38);
        }
        void StartReload()
        {
            if (Weapon >= KATANA || Holstered || reloadT > 0 || Mag[Weapon] >= MagCap(Weapon) || Reserve[Weapon] <= 0) return;
            reloadT = WD[Weapon].rel * (1 - 0.05f * (Story.I ? Story.I.Attr[1] : 0)) * (Story.I && Story.I.Perk[1] ? 0.7f : 1);
            Sfx.I.Play(Sfx.I.reload, 0.6f, 1.2f / WD[Weapon].rel);
            inspT = 0;
        }
        public void Switch(int w)
        {
            if (w < 0 || w > 4 || !Has[w]) return;
            if (Holstered) { Holstered = false; if (w == Weapon) return; }
            if (w == Weapon && guns[w].gameObject.activeSelf) return;
            guns[Weapon].gameObject.SetActive(false);
            Weapon = w; reloadT = 0; switchT = 0.3f; fireCd = 0.25f; inspT = 0;
            Sfx.I?.Play(Sfx.I.ui, 0.5f, 0.8f);
            guns[Weapon].gameObject.SetActive(true);
        }

        // ---------- Здоровье ----------
        public void Hurt(float d, Vector3 from)
        {
            if (Dead) return;
            if (Cut.Playing || God) return;
            d *= Cfg.DiffMul[Cfg.Diff];
            if (Exo != null && Exo.Worn) d *= Exo.Frame == 1 ? 0.22f : 0.3f - 0.05f * Exo.Upg[0]; // броня каркаса (с улучшениями)
            if (Story.I) d *= (Story.I.Cw[3] ? 0.7f : 1) * (1 - 0.04f * Story.I.Attr[2]); // «Панцирь» и ТЕХНИКА
            if (Story.I && Story.I.Cw[6] && UnityEngine.Random.value < 0.2f) { Fx.I.Sparks(transform.position + Vector3.up * (Exo != null && Exo.Worn ? 2.4f : 1.2f), (from - transform.position).normalized, 12); return; } // «Отражатель»
            // блок катаной: удар спереди почти полностью гасится, пули высекают искры из клинка
            if (Blocking && Vector3.Dot((from - transform.position).WithY(0).normalized, transform.forward) > 0.3f)
            {
                d *= 0.12f; Fx.I.Sparks(guns[KATANA].position + Cam.transform.forward * 0.4f, -Cam.transform.forward, 14); Sfx.I.Play(Sfx.I.punch, 0.35f, 2.4f); kick = 0.6f; Rumble.Add(0.3f, 0.8f, 0.1f);
            }
            if (Story.I && Story.I.Perk[11] && Hp < MaxHp * 0.3f) d *= 0.75f; // «Берсерк»
            Hp -= d; sinceHurt = 0;
            Sfx.I.Play(Sfx.I.hurt, 0.7f, Random.Range(0.9f, 1.1f));
            Rumble.Add(Mathf.Clamp01(0.35f + d / 40), Mathf.Clamp01(0.2f + d / 60), 0.2f + Mathf.Min(0.3f, d / 100));
            Hud.I.Hurt(from, d);
            Atmos.I.Hurt(d);
            if (Hp <= 0)
            {
                Hp = 0;
                if (Boss.I != null && Boss.I.InterceptDeath()) return; // смерть от Молоха — сначала сцена
                Die();
            }
        }
        public bool God, ForceAim; public float ForceLean;
        public bool ForceJump; public Transform TpMuzzle; // прыжок и ствол героя в кадре со стороны (съёмка трейлера)
        public Vector2 ForceMove; public bool ForceRun; public float ForceUp; // съёмка трейлера: движение без клавиш (пешком и за рулём)
        public float GhostT; // «Призрак»: враги не видят
        // После диалога/магазина клик по ответу не должен стать выстрелом: ждём, пока кнопки мыши отпустят.
        bool waitRelease; int talkFrame = -10;
        public bool InputHold => waitRelease || Time.frameCount - talkFrame <= 2; // тестовые снимки
        float stepAcc, camOrbit, camPitch = 8;
        Vector3 camPos;
        // Камера за машиной: мышь поворачивает её вокруг, при упоре в стену подъезжает ближе.
        // Эхо на мотоцикле: сидит, держит руль, наклоняется вместе с ним (в машине водителя не видно за стёклами).
        Body rider; Transform riderRoot; float riderT;
        void RiderUpdate(Car c, float dt)
        {
            bool on = c != null && c.Bike;
            if (!on) { if (riderRoot) riderRoot.gameObject.SetActive(false); return; }
            if (rider == null)
            {
                riderRoot = new GameObject("Rider").transform;
                var rs = Random.state; if (Rt.Fixed > 0) Random.InitState(TrailerRelease.HERO); // в трейлере Эхо на мотоцикле и пешком — одно лицо
                rider = Body.Make(riderRoot, Body.CivShort, 1, new Color32(40, 230, 255, 255), new Color32(28, 28, 34, 255), new Color32(30, 36, 52, 255), false);
                Random.state = rs;
            }
            if (riderRoot.parent != c.Tilt) { riderRoot.SetParent(c.Tilt, false); riderRoot.gameObject.layer = 10; }
            riderRoot.gameObject.SetActive(true);
            riderRoot.localPosition = new Vector3(0, 0, -0.42f); riderRoot.localRotation = Quaternion.identity;
            riderT += dt;
            var b = rider;
            b.Pose(riderT, 0, 0, 0, 0, 0, 3);
            b.Pelvis.localPosition = new Vector3(0, 1.0f, 0);
            b.HipL.localRotation = Quaternion.Euler(-72, 0, -10); b.HipR.localRotation = Quaternion.Euler(-72, 0, 10);
            b.KnL.localRotation = Quaternion.Euler(100, 0, 0); b.KnR.localRotation = Quaternion.Euler(100, 0, 0);
            b.Torso.localRotation = Quaternion.Euler(32 + Mathf.Clamp(c.Speed, 0, 40) * 0.25f, 0, 0);
            b.Head.localRotation = Quaternion.Euler(-34, c.Steer * 12, 0);
            b.ShL.localRotation = Quaternion.Euler(-62, 0, -14); b.ShR.localRotation = Quaternion.Euler(-62, 0, 14);
            b.ElL.localRotation = Quaternion.Euler(-28, 0, 0); b.ElR.localRotation = Quaternion.Euler(-28, 0, 0);
        }
        void DriveUpdate(float dt, Keyboard kb, Mouse ms)
        {
            var cars = Cars.I; var c = cars.Driving;
            RiderUpdate(c, dt);
            holder.gameObject.SetActive(false);
            if (fpRoot) fpRoot.gameObject.SetActive(false);
            ExoBody(0, 0, false);
            transform.position = c.P;
            Cursor.lockState = Locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !Locked;
            if (ms != null && Locked)
            {
                Vector2 d = ms.delta.ReadValue() * 0.08f;
                camOrbit += d.x; camPitch = Mathf.Clamp(camPitch - d.y, -10, 50);
            }
            camOrbit = Mathf.Lerp(camOrbit, 0, dt * 0.8f);
            float yaw = c.Yaw + camOrbit;
            Quaternion rot = Quaternion.Euler(camPitch, yaw, 0);
            Vector3 focus = c.P + Vector3.up * 1.3f;
            float dist = 7.5f + Mathf.Abs(c.Speed) * 0.06f;
            Vector3 want = focus - rot * Vector3.forward * dist;
            if (Physics.Linecast(focus, want, out var h, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) want = h.point + (focus - want).normalized * 0.4f;
            camPos = Vector3.Lerp(camPos == Vector3.zero ? want : camPos, want, Mathf.Min(1, dt * 8));
            Cam.transform.position = camPos;
            Cam.transform.rotation = Quaternion.LookRotation(focus + rot * Vector3.forward * 4 - camPos);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, 68 + Mathf.Abs(c.Speed) * 0.4f, dt * 3);
            Yaw = yaw;
            // стрельба из машины: ствол в руке, прицел — по камере
            if (Locked && ms != null && Weapon != KATANA && Has[Weapon])
            {
                if (!Keys.UsingPad && (WD[Weapon].auto ? Keys.Held(Act.Fire) : Keys.Down(Act.Fire))) Fire(); // на геймпаде курки заняты газом и тормозом
                if (kb != null && Keys.Down(Act.Reload)) StartReload();
            }
            fireCd -= dt; flashT -= dt;
            if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) { int n = Mathf.Min(MagCap(Weapon) - Mag[Weapon], Reserve[Weapon]); Mag[Weapon] += n; Reserve[Weapon] -= n; } }
            if (Locked && kb != null && Keys.Down(Act.Use) && cars.CanExit && riderRoot) riderRoot.gameObject.SetActive(false);
            if (Locked && kb != null && Keys.Down(Act.Use) && cars.CanExit)
            {
                Vector3 o = cars.Exit();
                cc.enabled = false; transform.position = o; cc.enabled = true;
                vel = Vector3.zero; Pitch = 0; camPos = Vector3.zero;
                Cam.transform.localPosition = new Vector3(0, eyeH, 0); Cam.fieldOfView = 72;
                holder.gameObject.SetActive(Exo == null || !Exo.Worn);
                Sfx.I.Play(Sfx.I.ui, 0.6f, 0.6f);
            }
        }
        public void EnterCar(Car c)
        {
            cc.enabled = false; camPos = Vector3.zero; camOrbit = 0;
            Cars.I.Enter(c);
        }
        public void Die() { Hp = 0; Dead = true; deadT = 0; Locked = false; Rumble.Add(1, 1, 0.7f); }
        public void Knock(Vector3 v) { vel = v; }
        public void Revive()
        {
            Dead = false; Hp = MaxHp; Locked = true;
            cc.enabled = false; transform.position = Corp.On ? Corp.SPAWN : Respawn; cc.enabled = true; // Молоха собирают заново в лаборатории
            Yaw = 0; Pitch = 0; vel = Vector3.zero;
            for (int w = 0; w < 4; w++) Reserve[w] = Mathf.Max(Reserve[w], MagCap(w) * 2);
            foreach (var e in Enemy.All) if (!e.Dead) { e.State = 0; e.Detect = 0; }
            Wanted.I?.Clear();
        }

        void Update()
        {
            float dt = Mathf.Min(Rt.Dt, 0.05f); // «Хронос» замедляет мир, но не игрока
            var kb = Keyboard.current; var ms = Mouse.current;
            Vector2 move = Vector2.zero;
            bool sprint = false, jump = false, up = false, down = false;
            bool ex = Exo != null && Exo.Worn;
            if (Cut.Playing) { CutBody(dt, ex); return; }
            if (Menu.Blocking) return;
            var story = Story.I;
            if (story != null && (story.InDialog || story.InShop) && !Dead)
            {
                // разговор: камера поворачивается к собеседнику, курсор свободен
                waitRelease = true; talkFrame = Time.frameCount;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                if (story.InDialog)
                {
                    Vector3 d = story.DlgLook - Eye;
                    Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * 5);
                    Pitch = Mathf.Lerp(Pitch, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, dt * 5);
                }
                transform.rotation = Quaternion.Euler(0, Yaw, 0);
                Cam.transform.localRotation = Quaternion.Euler(Pitch, 0, 0);
                return;
            }
            if (Cars.I != null && Cars.I.Driving != null && !Dead) { DriveUpdate(dt, kb, ms); return; }
            FindTakedown(ex);
            if (!Dead && Locked && TakedownTarget != null && Keys.Down(Act.Use) && (story == null || story.Prompt == null)) StartTakedown();
            if (!Dead && Locked && tdT <= 0 && kb != null && Keys.Down(Act.Use) && Cars.I != null && (story == null || story.Prompt == null) && (Boss.I == null || !Boss.I.NearBody))
            {
                var near = Cars.I.Near(transform.position);
                if (near != null) { if (ex) Hud.I.Note("В каркасе в машину не влезть — сними его (V)"); else { EnterCar(near); return; } }
            }
            Crouching = false; Aiming = false;
            if (waitRelease && !Keys.Held(Act.Fire) && !Keys.Held(Act.Aim) && (ms == null || !ms.leftButton.isPressed)) waitRelease = false;
            if (Dead)
            {
                deadT += dt;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                eyeH = Mathf.Lerp(eyeH, 0.25f, dt * 3);
                Cam.transform.localPosition = new Vector3(0, eyeH, 0);
                Cam.transform.localRotation = Quaternion.Euler(Pitch, 0, Mathf.Min(70, deadT * 90));
                holder.localPosition = Vector3.Lerp(holder.localPosition, new Vector3(0, -0.6f, 0), dt * 3);
                if (kb != null && Keys.Down(Act.Use) && deadT > 1) Revive();
                if (kb != null && kb.lKey.wasPressedThisFrame && deadT > 1 && Save.Exists) { PlayerPrefs.SetInt("autoload", 1); PlayerPrefs.Save(); UnityEngine.SceneManagement.SceneManager.LoadScene(0); }
                return;
            }
            if (kb != null)
            {
                if (Locked)
                {
                    move = tdT > 0 ? Vector2.zero : Keys.Move();
                    sprint = Keys.Held(Act.Sprint);
                    jump = Keys.Down(Act.Jump);
                    // присесть: удерживать или нажать (настройка); прыжок, бег и каркас снимают «залипшее» приседание
                    if (Cfg.CrouchToggle) { if (Keys.Down(Act.Crouch)) crouchLatch = !crouchLatch; if (ex || jump || (sprint && move.y > 0.3f)) crouchLatch = false; Crouching = !ex && crouchLatch; }
                    else Crouching = !ex && Keys.Held(Act.Crouch);
                    up = Keys.Held(Act.Jump); down = Keys.Held(Act.Crouch);
                    if (!ex && !InputHold && Keys.Down(Act.Grenade) && Nades > 0) { Nades--; Fx.I.Grenade(Eye + Cam.transform.forward * 0.6f, Cam.transform.forward * 17 + Vector3.up * 3); Sfx.I.Play(Sfx.I.dash, 0.5f, 0.8f); Rumble.Add(0.1f, 0.3f, 0.08f); }
                    if (!ex && !InputHold && (Hack.I == null || !Hack.I.Scanning))
                    {
                        if (Keys.Down(Act.Reload)) StartReload();
                        if (Keys.Down(Act.W1)) Switch(0);
                        if (Keys.Down(Act.W2)) Switch(1);
                        if (Keys.Down(Act.W3)) Switch(2);
                        if (Keys.Down(Act.W4)) Switch(3);
                        if (Keys.Down(Act.W5)) Switch(4);
                        if (Keys.Down(Act.Inspect)) Inspect();
                        if (Keys.Down(Act.Holster)) Holster(!Holstered);
                    }
                    if (Keys.Down(Act.Stim) && Stims > 0 && Hp < MaxHp) { Stims--; Hp = Mathf.Min(MaxHp, Hp + MaxHp * 0.5f); Sfx.I.Play(Sfx.I.pickup, 0.6f, 0.8f); }
                    // «Импульс»: рывок в сторону движения
                    if (Keys.Down(Act.Dash) && !ex && !Keys.Held(Act.Aim) && story != null && story.Cw[1] && dashCd <= 0)
                    {
                        Vector3 dir = Quaternion.Euler(0, Yaw, 0) * (move.sqrMagnitude > 0.01f ? new Vector3(move.x, 0, move.y).normalized : Vector3.forward);
                        vel.x = dir.x * 24; vel.z = dir.z * 24; dashT = 0.16f; dashCd = 1.6f;
                        Sfx.I.Play(Sfx.I.dash, 0.6f);
                    }
                }
            }
            if (ForceMove != Vector2.zero) { move = ForceMove; sprint = ForceRun; }
            if (ForceJump) { jump = true; ForceJump = false; }
            Cursor.lockState = Locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !Locked;
            if (Locked)
            {
                float sens = (aimT > 0.5f ? 0.05f : 0.08f) * Cfg.Sens;
                Vector2 d = ms != null ? ms.delta.ReadValue() * sens : Vector2.zero;
                Vector2 pad = Keys.PadLook; // правый стик: градусы в секунду, в прицеле медленнее
                if (pad != Vector2.zero) d += new Vector2(pad.x * 170, pad.y * 115) * dt * Cfg.Sens * (aimT > 0.5f ? 0.5f : 1) * (pad.magnitude > 0.95f ? 1.35f : 1);
                if (Cfg.InvertY) d.y = -d.y;
                Yaw += d.x; Pitch = Mathf.Clamp(Pitch - d.y, -88, 88);
                swayX = Mathf.Lerp(swayX, -d.x * 0.0015f, dt * 10); swayY = Mathf.Lerp(swayY, -d.y * 0.0015f, dt * 10);
                if (!ex)
                {
                    float wh = ms != null ? ms.scroll.ReadValue().y : 0;
                    if (wh != 0) for (int k = 1; k < 5; k++) { int nw = (Weapon + (wh > 0 ? 5 - k : k)) % 5; if (Has[nw]) { Switch(nw); break; } }
                    // прицел: удерживать или нажать (настройка)
                    bool aimIn = Keys.Held(Act.Aim);
                    if (Cfg.AimToggle) { if (Keys.Down(Act.Aim)) aimLatch = !aimLatch; if (reloadT > 0 || Holstered || sprintK > 0.5f) aimLatch = false; aimIn = aimLatch; }
                    Aiming = aimIn && reloadT <= 0 && !InputHold && !Holstered && tdT <= 0 && mantleT <= 0;
                    if (!InputHold && (WD[Weapon].auto ? Keys.Held(Act.Fire) : Keys.Down(Act.Fire))) Fire();
                }
            }

            if (ForceAim) Aiming = true;
            // движение
            bool ground = cc.isGrounded;
            if (ground && !wasGround && vel.y < -6)
            {
                landT = Mathf.Min(1, -vel.y / 14);
                Sfx.I.Play(ex ? Sfx.I.stepHeavy : Sfx.I.step, ex ? 0.9f : 0.5f, 0.7f);
                if (ex) { Exo.Landed(vel.y); Shake(Mathf.Min(0.5f, -vel.y * 0.03f)); } // сокрушение при приземлении
                else if (vel.y < -14) Hurt((-vel.y - 14) * 7, transform.position);
                else Rumble.Add(landT * 0.5f, landT * 0.2f, 0.12f); // жёсткое приземление
            }
            wasGround = ground;
            float speed = ex ? (sprint ? 10.5f : 6.8f) : Crouching ? 2.2f : Aiming ? 3.0f : sprint && move.y > 0 ? 7.2f : 4.4f;
            if (Story.I != null && Story.I.Cw[8]) speed *= 1.25f; // «Форсаж»
            Vector3 f = Quaternion.Euler(0, Yaw, 0) * Vector3.forward, r = Quaternion.Euler(0, Yaw, 0) * Vector3.right;
            Vector3 want = f * move.y + r * move.x;
            if (want.sqrMagnitude > 1) want.Normalize();
            if (ex && Exo.Flying)
            {
                // антиграв: летим туда, куда смотрим; пробел — вверх, Ctrl — вниз
                float fsp = sprint ? 19f : 13f;
                Vector3 fl = Cam.transform.forward * (move.y * fsp) + r * (move.x * fsp) + Vector3.up * ((up ? 1 : 0) - (down ? 1 : 0)) * 9;
                if (transform.position.y > 150 && fl.y > 0) fl.y = 0;
                vel = Vector3.Lerp(vel, fl, Mathf.Min(1, dt * 5));
            }
            else
            {
                want *= speed;
                float acc = ground ? 12 : 2.5f;
                if (dashT <= 0) { vel.x = Mathf.Lerp(vel.x, want.x, dt * acc); vel.z = Mathf.Lerp(vel.z, want.z, dt * acc); }
                if (ground) { jumps = 0; if (vel.y < 0) vel.y = -2; if (jump && !Crouching) { vel.y = ex ? 13.5f : 5.6f; jumps = 1; } }
                else if (jump && (!ex || Corp.On) && jumps < 2 && story != null && story.Cw[0]) { vel.y = ex ? 11f : 6.2f; jumps = 2; Sfx.I.Play(Sfx.I.dash, 0.4f, 1.3f); } // «Кузнечик»
                vel.y -= (ex ? 20 : 19) * dt;
            }
            if (tdT > 0) { vel.x = 0; vel.z = 0; }
            if (!ex) MantleCheck(dt, f, move, jump, ground);
            if (cc.enabled) cc.Move(vel * dt);

            // восстановление здоровья через 5 с без урона
            sinceHurt += dt;
            bool adr = story != null && story.Perk[10];
            if (sinceHurt > (adr ? 2.5f : 5) && Hp < MaxHp) Hp = Mathf.Min(MaxHp, Hp + 6 * dt * (story != null && story.Cw[4] ? 2 : 1) * (adr ? 2 : 1));
            GhostT -= dt;
            dashCd -= dt; if (dashT > 0) dashT -= dt;
            // подбор патронов
            var picks = Fx.I.Picks;
            for (int i = picks.Count - 1; i >= 0; i--)
                if ((picks[i].go.transform.position - transform.position).sqrMagnitude < 1.8f * 1.8f)
                {
                    int w = picks[i].weapon - 1; if (w < 0 || w > 3) w = Weapon < 4 ? Weapon : 0;
                    if (picks[i].weapon == 9) { Nades++; Hud.I.Note("Граната"); }
                    else { Reserve[w] += MagCap(w); Hud.I.Note("+" + MagCap(w) + " патронов: " + WD[w].name); }
                    Sfx.I.Play(Sfx.I.pickup, 0.5f); Reach();
                    Destroy(picks[i].go); picks.RemoveAt(i);
                }

            // камера
            float hs = new Vector2(vel.x, vel.z).magnitude;
            if (ground) bob += hs * dt * 1.25f;
            // шаги: в каркасе — тяжёлые, с дрожью камеры
            if (ground && !(ex && Exo.Flying)) stepAcc += hs * dt;
            if (stepAcc > (ex ? 3.4f : 2.3f))
            {
                stepAcc = 0;
                if (ex) { Sfx.I.Play(Sfx.I.stepHeavy, 0.55f, Random.Range(0.8f, 0.95f)); Shake(0.12f); }
                else if (!Crouching) Sfx.I.Play(Sfx.I.step, 0.3f, Random.Range(0.85f, 1.15f));
            }
            eyeH = Mathf.Lerp(eyeH, ex ? 3.0f : Crouching ? 1.05f : 1.65f, dt * 12);
            landT = Mathf.Max(0, landT - dt * 3);
            float bobK = Aiming ? 0.3f : ex ? 1.6f : 1;
            if (ex) bob -= hs * dt * 0.45f; // тяжёлый шаг каркаса — реже и глубже
            float by = (Mathf.Abs(Mathf.Sin(bob * Mathf.PI)) * 0.035f * Mathf.Min(1, hs / 4) - landT * 0.18f) * bobK;
            float bx = Mathf.Cos(bob * Mathf.PI) * 0.02f * Mathf.Min(1, hs / 4) * bobK;
            ViewBob = new Vector2(bx, by); Sway = new Vector2(swayX, swayY);
            shake = Mathf.Max(0, shake - dt);
            Vector3 sh = shake > 0 ? Random.insideUnitSphere * shake * 1.5f : Vector3.zero;
            // выглянуть из-за угла: Q/E с зажатой ПКМ; у стены наклон упирается в неё
            float leanWant = 0;
            if (!ex && Locked && Aiming) leanWant = (Keys.Held(Act.LeanR) ? 1 : 0) - (Keys.Held(Act.LeanL) ? 1 : 0);
            if (ForceLean != 0) leanWant = ForceLean;
            if (leanWant != 0)
            {
                Vector3 side = transform.right * leanWant, head = transform.position + Vector3.up * eyeH;
                float room = Physics.SphereCast(head, 0.18f, side, out var lh, 0.5f, Enemy.WorldMask, QueryTriggerInteraction.Ignore) ? Mathf.Clamp01((lh.distance - 0.05f) / 0.42f) : 1;
                leanWant *= room;
            }
            lean = Mathf.MoveTowards(lean, leanWant, dt * 5);
            // взгляд вниз — голова наклоняется на шее: глаза уходят вперёд и чуть вниз, и под ними видны свои ноги
            float nod = Mathf.SmoothStep(0, 1, (Pitch - 15) / 60f); // в каркасе тоже: иначе таз каркаса заслоняет его ноги
            Cam.transform.localPosition = new Vector3(bx + lean * 0.42f, eyeH + by - Mathf.Abs(lean) * 0.06f - nod * 0.08f, nod * 0.2f);
            recoil = Mathf.Lerp(recoil, 0, dt * 9);
            Cam.transform.localRotation = Quaternion.Euler(Pitch - recoil + sh.x, sh.y, bx * 6 + sh.z - lean * 14);
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            aimT = Mathf.MoveTowards(aimT, Aiming ? 1 : 0, dt * 6);
            bool scoped = Weapon < 4 && (Mods[Weapon] & MOD_SCOPE) != 0;
            Cam.fieldOfView = Mathf.Lerp(Cfg.Fov, Weapon == KATANA ? Cfg.Fov : Weapon == 3 ? (scoped ? 16 : 28) : Cfg.Fov * (scoped ? 0.5f : 0.76f), aimT * aimT);

            // оружие: покачивание, отдача, перезарядка, смена
            fireCd -= dt; kick = Mathf.Max(0, kick - dt * 9); switchT -= dt;
            if (reloadT > 0)
            {
                reloadT -= dt;
                if (reloadT <= 0) { int n = Mathf.Min(MagCap(Weapon) - Mag[Weapon], Reserve[Weapon]); Mag[Weapon] += n; Reserve[Weapon] -= n; }
            }
            float rl = reloadT > 0 && WD[Weapon].rel > 0 ? Mathf.Sin(Mathf.Clamp01(1 - reloadT / WD[Weapon].rel) * Mathf.PI) : 0;
            float sw = Mathf.Max(0, switchT) / 0.3f;
            Vector3 hip = HIP, ads = Weapon == KATANA ? new Vector3(0.16f, -0.14f, 0.4f) : new Vector3(0, Weapon == 3 || scoped ? (Weapon == 0 || Weapon == 3 ? -0.085f : -0.09f) : -0.062f, Weapon == 0 ? 0.44f : 0.3f);
            Vector3 basePos = Vector3.Lerp(hip, ads, aimT);
            float swayK = 1 - aimT * 0.8f;
            holder.localPosition = basePos + new Vector3((swayX + bx * 0.3f) * swayK, (swayY - by * 0.25f) * swayK + rl * 0.03f - sw * 0.25f, -kick * (Weapon >= 2 ? 0.09f : 0.05f) - rl * 0.05f) + new Vector3(-0.07f * rl, 0, 0); // при перезарядке оружие приподнято и повёрнуто окном магазина к глазам
            holder.localRotation = Quaternion.Euler(-kick * (Weapon >= 2 ? 14 : 9) - rl * 6 + sw * 30, -rl * 18, rl * -38);
            if (Weapon == KATANA)
            {
                // катана: в стойке клинок вверх-вперёд; блок — поперёк экрана; удар — дуга справа налево вниз
                swingT -= dt;
                float s = swingT > 0 ? 1 - swingT / 0.28f : 0, arc = Mathf.Sin(s * Mathf.PI);
                Quaternion idle = Quaternion.Euler(-58, -12, -10), block = Quaternion.Euler(-12, -78, -8); // клинок вверх-вперёд; в блоке — поперёк экрана
                Quaternion q = Quaternion.Slerp(idle, block, aimT);
                if (swingT > 0) q = Quaternion.Euler(Mathf.Lerp(-75, 25, s), Mathf.Lerp(15, -75, s), Mathf.Lerp(-10, 20, s));
                holder.localRotation = q;
                holder.localPosition += new Vector3(-arc * 0.25f, -arc * 0.05f, arc * 0.1f);
            }
            // осмотр: ключевые позы по времени, сплайн Катмулла–Рома между ними, лёгкая дрожь рук и механика (затвор, магазин, клинок)
            if (Aiming) inspT = 0;
            if (inspT > 0)
            {
                int k = InspKind;
                float len = IT[k][IT[k].Length - 1], t0 = len - inspT;
                inspT -= dt;
                float t = Mathf.Min(len, len - inspT);
                InspPose(k, t, out var ip, out var ir);
                float env = Mathf.Clamp01(Mathf.Min(t, len - t) / 0.4f);
                float tr = Time.time * 1.7f;
                ir += new Vector3(Mathf.PerlinNoise(tr, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tr) - 0.5f, Mathf.PerlinNoise(tr, 2.1f) - 0.5f) * 1.6f * env; // руки не держат идеально неподвижно
                ip.y += Mathf.Sin(Time.time * 1.9f) * 0.0015f * env; // дыхание
                holder.localRotation = Quaternion.Euler(ir) * holder.localRotation;
                holder.localPosition += ip;
                // звуки механики в моменты событий
                foreach (var ev in IEV[k]) if (t0 < ev.x && t >= ev.x) Sfx.I.Play(ev.y < 0.5f ? Sfx.I.reload : ev.y < 1.5f ? Sfx.I.punch : Sfx.I.dash, ev.z, ev.y < 0.5f ? 1.9f : ev.y < 1.5f ? 2.6f : 2.2f);
                // пистолет: частичная проверка патронника — затвор отводится на 2 см и возвращается
                if (k == 0 && slide) pressCheck = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 1.22f) / 0.12f)) * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 1.56f) / 0.08f)));
            }
            else pressCheck = 0;
            if (slide) slide.localPosition = new Vector3(0, 0, -kick * 0.035f - pressCheck * 0.022f);
            HandsUpdate(dt, hs, sprint && move.y > 0.3f, ground);
            bool showGun = !ScopeView && !ex;
            if (holder.gameObject.activeSelf != showGun) holder.gameObject.SetActive(showGun);
            flashT -= dt;
            muzzleFlash.SetActive(flashT > 0);
            muzzleLight.enabled = flashT > 0;
            if (flashT > 0) { muzzleFlash.transform.position = muzzles[Weapon].position; muzzleLight.transform.position = muzzles[Weapon].position; }
            ArmsUpdate();
        }

        // Для тестовых снимков: направить взгляд на точку.
        public void LookAt(Vector3 p)
        {
            Vector3 d = p - Eye;
            Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }
    }
}
