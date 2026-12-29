using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Signal
{
    // Точка входа: строит город, атмосферу, игрока и банды. Тест-режим: Signal.exe -test N -frames F
    // сохраняет снимок shot_N.png рядом с exe и закрывает игру.
    public class Boot : MonoBehaviour
    {
        Player player;
        Spawner spawner;
        Exo exo;
        Person civA, civB, civC; // тест 158
        Boss boss;
        Enemy mol;
        System.Func<bool> until; // досрочный снимок, когда условие выполнено
        Enemy Mol(float x, float z, float yaw)
        {
            mol = E(EType.Molokh, x, z, yaw);
            boss.Mol = mol; boss.Stage = 2;
            return mol;
        }
        void Wear() { exo.Owned = true; exo.Toggle(); }
        void Ring(EType t, int n, Vector3 c, float r)
        {
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; E(t, c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r, 0); }
        }
        int test = 0, frames = 240;
        Cars cars;
        Story story;
        Menu menu;
        Car myCar;
        Car CarAt(Vector3 p) { Car best = null; float bd = 1e9f; foreach (var c in cars.All) { float d = (c.P - p).sqrMagnitude; if (d < bd) { bd = d; best = c; } } return best; }
        // Громкость звука, который реально уходит в динамики (проверка звука в тест-режиме).
        static float Rms() { var d = new float[1024]; AudioListener.GetOutputData(d, 0); float s = 0; foreach (var v in d) s += v * v; return Mathf.Sqrt(s / d.Length); }

        void Awake()
        {
            Application.targetFrameRate = 144;
#if SIGNAL_RELEASE
            test = 0; // релизная сборка: тестовые сцены недоступны
#else
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-test") int.TryParse(args[i + 1], out test);
                if (args[i] == "-frames") int.TryParse(args[i + 1], out frames);
            }
#endif
            Mats.Init();
            var city = new GameObject("City");
            City.Build(city.transform);
            Physics.SyncTransforms();

            new GameObject("Sfx").AddComponent<Sfx>().Setup();
            new GameObject("Fx").AddComponent<Fx>().Setup();
            gameObject.AddComponent<Hud>();

            var pgo = new GameObject("Player");
            player = pgo.AddComponent<Player>();
            pgo.transform.position = new Vector3(300, 0.2f, 238);
            player.Setup();
            new GameObject("Hack").AddComponent<Hack>().Setup();

            var atm = new GameObject("Atmosphere").AddComponent<Atmos>();
            atm.Setup(player.Cam.transform);
            exo = new GameObject("Exo").AddComponent<Exo>();
            exo.Setup(player);
            player.Exo = exo;
            new GameObject("Cut").AddComponent<Cut>().Setup();
            boss = new GameObject("Boss").AddComponent<Boss>();
            boss.Setup();
            cars = new GameObject("Cars").AddComponent<Cars>();
            cars.Setup();

            spawner = new GameObject("Spawner").AddComponent<Spawner>();
            new GameObject("People").AddComponent<People>().Setup();
            story = new GameObject("Story").AddComponent<Story>();
            story.Setup(spawner);
            new GameObject("Wanted").AddComponent<Wanted>().Setup(spawner);
            new GameObject("Quests").AddComponent<Quests>().Setup(spawner);
            Interiors.Build(city.transform);
            new GameObject("Street").AddComponent<Street>().Setup(spawner);
            new GameObject("Act2").AddComponent<Act2>().Setup(spawner);
            new GameObject("Corp").AddComponent<Corp>().Setup(spawner);
            new GameObject("Home").AddComponent<Home>().Setup();
            new GameObject("Race").AddComponent<Race>().Setup();
            story.Recalc();
            menu = new GameObject("Menu").AddComponent<Menu>();
            menu.Setup();
            Cfg.Load(); Cfg.Apply(test == 0);
            if (test > 0) Save.Disabled = true;
            if (test == 0)
            {
                spawner.Setup();
                // после «Загрузить» или смерти с L — сразу в игру; иначе главное меню
                if (PlayerPrefs.GetInt("autoload", 0) == 1 && Save.Exists) { PlayerPrefs.SetInt("autoload", 0); Save.Read(); }
                else menu.ShowMain();
            }
            else if (test < 33) { if (test < 7) spawner.Setup(); story.Sandbox(); } // старые тесты — песочница

            if (test > 0) { player.Locked = false; Pose(test); StartCoroutine(Shot()); }
        }

        void Place(Vector3 p, float yaw, float pitch)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false; player.transform.position = p; cc.enabled = true;
            player.Yaw = yaw; player.Pitch = pitch;
        }
        Enemy E(EType t, float x, float z, float yaw, float y = 0)
        {
            var e = spawner.Sp(t, x, z, 50, y);
            e.Yaw = yaw;
            return e;
        }

        void Pose(int n)
        {
            switch (n)
            {
                case 1: Place(new Vector3(240, 0.2f, 190), 0, -2); break;          // вдоль улицы
                case 2: Place(new Vector3(303, 0.2f, 236), -30, 4); break;         // у клиники и бара
                case 3: Place(new Vector3(120, 130, 90), 40, 24); player.GetComponent<CharacterController>().enabled = false; break;
                case 4: Place(new Vector3(240, 0.2f, 190), 60, -6); break;         // выстрел в стену
                case 5: Place(new Vector3(270, 0.2f, 268), 180, -5); break;        // клиника изнутри
                case 6: Place(new Vector3(242, 0.2f, 300), 90, -8); break;         // перекрёсток, лужи
                case 7: // портрет: четыре типа врагов
                case 8: // бой: враги видят игрока и стреляют
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    E(EType.Thug, 297.6f, 243, 180); E(EType.Gunner, 299.6f, 244.5f, 175); E(EType.Brute, 302.4f, 243.5f, 190); E(EType.Guard, 296f, 246.5f, 165);
                    Enemy.Frozen = n == 7;
                    if (n == 8) foreach (var e in Enemy.All) e.Alert(player.transform.position);
                    break;
                case 9: // убийство: выстрел в голову, тело падает
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    E(EType.Gunner, 300.5f, 243, 180);
                    Enemy.Frozen = true;
                    player.Switch(3);
                    break;
                case 10: // дрон и турель
                    Place(new Vector3(300, 0.2f, 236), 0, -12);
                    E(EType.Drone, 302f, 245, 180, 4); E(EType.Turret, 297.5f, 244, 180);
                    foreach (var e in Enemy.All) e.Alert(player.transform.position);
                    break;
                case 11: // «Атлант» на ложементе в секретном складе
                    Place(new Vector3(27.5f, 0.2f, 30.5f), -105, -14);
                    break;
                case 12: // каркас надет, удар по врагу
                    Place(new Vector3(300, 0.2f, 236), 0, 4);
                    Wear();
                    E(EType.Brute, 300.3f, 240.2f, 180); E(EType.Thug, 297.5f, 246, 170); E(EType.Gunner, 303, 247, 190);
                    Enemy.Frozen = true;
                    break;
                case 13: // ударная волна
                    Place(new Vector3(300, 0.2f, 236), 0, 18);
                    Wear();
                    Ring(EType.Thug, 6, new Vector3(300, 0, 236), 6.5f);
                    break;
                case 14: // гравиполе по группе
                    Place(new Vector3(300, 0.2f, 228), 0, 10);
                    Wear();
                    E(EType.Thug, 299, 246, 180); E(EType.Gunner, 301.5f, 247.5f, 180); E(EType.Brute, 300, 248.5f, 180); E(EType.Thug, 302.6f, 245, 180);
                    Enemy.Frozen = true;
                    break;
                case 15: // полёт на антиграве над улицей
                    Place(new Vector3(300, 38, 170), 0, 28);
                    Wear(); exo.Flying = true; exo.FlyT = 9.4f;
                    break;
                case 16: // перегрузка
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    Wear(); exo.E = 0.01f;
                    break;
                case 18: // Молох: портрет
                    Place(new Vector3(300, 0.2f, 236), 0, -14);
                    Mol(300, 245.5f, 180); Enemy.Frozen = true; boss.Stage = 4;
                    break;
                case 19: // Молох стреляет из ствола в правой руке
                    Place(new Vector3(296, 0.2f, 228), 15, -8); player.God = true;
                    Mol(302, 246, 180); mol.Alert(player.transform.position);
                    break;
                case 20: // ракетный залп по меткам
                    Place(new Vector3(300, 0.2f, 230), 0, 30); player.God = true;
                    Mol(300, 252, 180); mol.Alert(player.transform.position); mol.ForceSalvo();
                    break;
                case 21: // сброс с транспорта
                    Place(new Vector3(300, 0.2f, 226), 0, -38); player.God = true;
                    boss.SkipIntro = true; boss.StartEvent(2.5f, new Vector3(300, 0, 244));
                    until = () => boss.Mol != null && boss.Mol.transform.position.y < 26;
                    break;
                case 22: // победа: голова отлетает
                    Place(new Vector3(297, 0.2f, 232), 12, -10); player.God = true;
                    Mol(300, 244, 180); Enemy.Frozen = true;
                    break;
                case 23: // забрать корпус
                    Place(new Vector3(300, 0.2f, 236), 0, -10); player.God = true;
                    Mol(300, 244, 180); Enemy.Frozen = true;
                    until = () => Cut.Playing && Cut.I.Index == 0 && Cut.I.T > 2.6f;
                    break;
                case 24: // корпус «Молох» на игроке: пулемёт и ракеты
                    Place(new Vector3(300, 0.2f, 226), 0, -2); player.God = true;
                    Wear(); exo.Owned2 = true; exo.SwitchFrame(); boss.Stage = 4;
                    E(EType.Thug, 298, 248, 180); E(EType.Gunner, 302, 250, 180); E(EType.Brute, 300, 252, 180);
                    break;
                case 25: // поражение: удар насквозь
                case 26: // поражение: кулак из груди
                    Place(new Vector3(300, 0.2f, 232), 0, 0);
                    Wear();
                    Mol(300, 250, 180);
                    break;
                case 27: // вступление Молоха
                    Place(new Vector3(300, 0.2f, 226), 0, -10); player.God = true;
                    boss.StartEvent(0.2f, new Vector3(300, 0, 244));
                    until = () => Cut.Playing && Cut.I.Index == 0 && Cut.I.T > 2.5f;
                    break;
                case 28: // летающий трафик над улицей
                    Place(new Vector3(300, 0.2f, 226), 8, -24);
                    break;
                case 29: // машина на земле, вид от третьего лица
                case 30: // машина в полёте
                    Place(new Vector3(303.2f, 0.2f, 240), 0, 0);
                    myCar = CarAt(new Vector3(303.2f, 0, 244));
                    player.EnterCar(myCar);
                    myCar.Yaw = 0;
                    if (n == 30) { myCar.P.y = 17; myCar.Vel = new Vector3(0, 3, 20); }
                    else myCar.Vel = new Vector3(0, 0, 15);
                    break;
                case 31: // гравиполе сминает машину
                    Place(new Vector3(301, 0.2f, 232), 0, 0);
                    Wear();
                    break;
                case 32: // звук: дождь, город, выстрелы, взрыв — уровень сигнала пишется в лог
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    break;
                case 159: case 160: // сквозное прохождение: «Сын улиц» с актом II и «Корпорат»
                    PlayTest.Done = false; frames = 999999; gameObject.AddComponent<PlayTest>().Begin(n == 160);
                    until = () => PlayTest.Done;
                    break;
                case 158: // «Корпорат»: Молох убивает прохожих пулемётом и ракетой; Вейс неуязвима
                    story.NewGame(false, true); Corp.I.TestStage(4);
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.HourSpeed = 0;
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    civA = People.I.Make("Прохожий", 0, new Color32(255, 140, 40, 255), new Color32(58, 60, 66, 255), new Color32(30, 30, 34, 255), new Vector3(300, 0, 246), 180, true);
                    civB = People.I.Make("Прохожий", 1, new Color32(40, 230, 255, 255), new Color32(92, 30, 36, 255), new Color32(30, 30, 34, 255), new Vector3(306, 0, 256), 180, true);
                    civC = People.I.Make("Торговец", 2, new Color32(255, 220, 60, 255), new Color32(86, 58, 40, 255), new Color32(30, 30, 34, 255), new Vector3(294, 0, 256), 180, false);
                    break;
                case 157: // звуки выстрелов: WAV каждого в Build/guns и сводка в лог; враг стреляет вблизи и издалека
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    Sfx.I.DumpGuns(System.IO.Path.Combine(Application.dataPath, "..", "guns"));
                    break;
                case 33: // вступление: кадр с улицей
                    story.NewGame(true);
                    until = () => Cut.Playing && Cut.I.Index == 2 && Cut.I.T > 3;
                    break;
                case 34: // разговор с Мартой
                    story.NewGame(false);
                    story.TestTalk(0);
                    until = () => story.InDialog && story.DlgT > 4;
                    break;
                case 35: // Артур в баре
                    story.NewGame(false); story.TestStage(1);
                    Place(new Vector3(336, 0.2f, 268.5f), 150, 0);
                    story.TestTalk(1);
                    until = () => story.InDialog && story.DlgT > 4;
                    break;
                case 36: // магазин Калибра
                    story.NewGame(false); story.TestStage(1); story.Money = 2000; story.Rep = 2;
                    Place(new Vector3(270, 0.2f, 314.5f), 0, 0);
                    story.TestShop(1);
                    break;
                case 37: // прохожие на тротуаре
                    story.NewGame(false); story.TestStage(1);
                    Place(new Vector3(247.6f, 0.4f, 186), 6, -2);
                    {
                        int k = 0;
                        foreach (var c in People.I.All)
                        {
                            if (!c.Civ || k >= 12) continue;
                            c.I = 4; c.J = 3; c.C = k % 2 == 0 ? 3 : 0;
                            c.transform.position = new Vector3(249.5f + Random.Range(-0.4f, 0.4f), 0.12f, 192 + k * 3.2f);
                            k++;
                        }
                    }
                    break;
                case 38: // задание и метка цели в игре
                    story.NewGame(false); story.TestStage(1);
                    Place(new Vector3(300, 0.2f, 262), 85, -4);
                    break;
                case 39: // бой с Коллектором
                    story.NewGame(false); player.Has[2] = true; player.Switch(2); story.TestStage(7); player.God = true;
                    Place(new Vector3(510, 0.2f, 500), 0, 2);
                    foreach (var e in Enemy.All) if (e.Group == 4) e.Alert(player.transform.position);
                    break;
                case 40: // концовка: облёт города
                    story.NewGame(false); story.TestEnding(1);
                    until = () => Cut.Playing && Cut.I.Index == 1 && Cut.I.T > 4;
                    break;
                case 41: // окно атрибутов
                    story.NewGame(false); story.TestStage(1); story.AttrPts = 3; story.Attr[0] = 2; story.Attr[3] = 4; story.Cw[2] = true; story.Cw[5] = true; story.CharOpen = true;
                    Place(new Vector3(300, 0.2f, 262), 85, -4);
                    break;
                case 42: // главное меню
                    spawner.Setup(); menu.ShowMain();
                    break;
                case 43: // пауза
                case 44: // настройки
                case 45: // карта
                case 128: // карта до разговора с Артуром: склада «Атланта» ещё нет
                case 46: // журнал
                    story.NewGame(false); story.TestStage(n == 128 ? 1 : 3); story.Gig[0] = 2; story.Secret = n == 128 ? 0 : 1;
                    Place(new Vector3(300, 0.2f, 262), 85, -4);
                    if (n == 43) menu.Pause();
                    if (n == 44) { menu.Pause(); menu.Open(Menu.Mode.Settings); }
                    if (n == 45 || n == 128) menu.Open(Menu.Mode.Map);
                    if (n == 46) menu.Open(Menu.Mode.Journal);
                    break;
                case 47: // запись и чтение сохранения
                    Save.Disabled = false; Save.Override = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "test_save.json");
                    story.NewGame(false); story.TestStage(4); story.Money = 1234; story.Attr[3] = 5; story.Cw[1] = true; story.Secret = 2;
                    player.Has[2] = true; player.Reserve[2] = 77; exo.Owned = true; exo.Owned2 = true; boss.Stage = 4;
                    Quests.I.Q[0] = 3; Quests.I.Q[2] = 3; Quests.I.Qn[4] = 4; Quests.I.Mad = 2; Hack.I.RamBonus = 2; player.Nades = 3;
                    Place(new Vector3(400, 0.2f, 300), 33, 0);
                    {
                        bool w = Save.Write();
                        story.Stage = 0; story.Money = 0; story.Attr[3] = 0; story.Cw[1] = false; player.Has[2] = false; player.Reserve[2] = 0; exo.Owned2 = false;
                        Quests.I.NewGame(); player.Nades = 0;
                        Place(new Vector3(264, 0.2f, 269), 0, 0);
                        bool r = Save.Read();
                        Debug.Log("SIGNAL SAVE write=" + w + " read=" + r + " stage=" + story.Stage + " money=" + story.Money + " int=" + story.Attr[3] + " dash=" + story.Cw[1] + " shotgun=" + player.Has[2] + " ammo=" + player.Reserve[2] + " molokh=" + exo.Owned2 + " pos=" + player.transform.position
                            + " q=" + string.Join(",", Quests.I.Q) + " contracts=" + Quests.I.Qn[4] + " mad=" + Quests.I.Mad + " ramBonus=" + Hack.I.RamBonus + " maxRam=" + Hack.I.MaxRam + " nades=" + player.Nades);
                    }
                    break;
                case 48: // побочные персонажи: Сава и жёлтая «Ласточка»
                    story.NewGame(false); story.TestStage(3);
                    Place(new Vector3(315.5f, 0.2f, 283), -8, -2);
                    break;
                case 49: // разговор с Вегой
                    story.NewGame(false); story.TestStage(3);
                    Place(new Vector3(336, 0.2f, 268.5f), 0, 0);
                    Quests.I.Talk(Quests.VEGA);
                    until = () => story.InDialog && story.DlgT > 4;
                    break;
                case 50: // кибербезумцы: четыре варианта
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    for (int v = 0; v < 4; v++) E(EType.Madman, 296.6f + v * 2.3f, 243.5f + (v % 2) * 1.2f, 180).SetVariant(v);
                    Enemy.Frozen = true;
                    break;
                case 51: // кибербезумец-стрелок: кассета гранат по меткам
                    Place(new Vector3(300, 0.2f, 230), 0, 22); player.God = true;
                    { var m = E(EType.Madman, 300, 250, 180); m.SetVariant(0); m.Alert(player.transform.position); }
                    until = () => Enemy.All[0].Hp > 0 && GameObject.Find("Strike") != null;
                    break;
                case 52: // сканер деки: цель, скрипты, ОЗУ
                case 53: // «Перехват»: дрон стреляет по своим
                    Place(new Vector3(300, 0.2f, 236), 0, -6); player.God = true;
                    E(EType.Drone, 300.5f, 246, 180, 3.5f); E(EType.Guard, 297.5f, 249, 180);
                    Hack.I.ForceScan = true; Hack.I.Recalc(); Hack.I.Ram = Hack.I.MaxRam;
                    if (n == 53) foreach (var e in Enemy.All) e.Alert(player.transform.position);
                    break;
                case 54: // розыск: патрульные дроны
                    Place(new Vector3(300, 0.2f, 236), 0, 10); player.God = true;
                    Wanted.I.Add(); Wanted.I.Add();
                    until = () => { int c = 0; foreach (var e in Enemy.All) if (e.T == EType.Cop && (e.transform.position - player.transform.position).magnitude < 22) c++; return c >= 2; };
                    break;
                case 55: // максимальный розыск: транспорт ОКВ высаживает отряд
                    Place(new Vector3(300, 0.2f, 226), 0, 8); player.God = true;
                    Wanted.I.ForceLand = new Vector3(300, 0, 246);
                    Wanted.I.Add(); Wanted.I.Add(); Wanted.I.Add();
                    until = () => Wanted.I.ShipPhase == 3 && Wanted.I.Squad == 2;
                    break;
                case 56: // ретранслятор «Гелиоса» с охраной (задание Шёпот)
                    story.NewGame(false); story.TestStage(3);
                    Quests.I.TestTake(Quests.WHISPER);
                    Place(new Vector3(66, 0.2f, 181), 20, 4);
                    Enemy.Frozen = true;
                    break;
                case 57: // журнал с побочными заданиями
                    story.NewGame(false); story.TestStage(4);
                    Quests.I.Q[0] = 3; Quests.I.Q[1] = 1; Quests.I.Q[3] = 1; Quests.I.Qn[4] = 2; Quests.I.Mad = 1;
                    Place(new Vector3(300, 0.2f, 262), 85, -4);
                    menu.Open(Menu.Mode.Journal);
                    break;
                case 58: // граната по группе
                    Place(new Vector3(300, 0.2f, 232), 0, 2); player.God = true;
                    E(EType.Thug, 299, 246, 180); E(EType.Gunner, 301.5f, 247, 180); E(EType.Thug, 300.5f, 248.5f, 180);
                    Enemy.Frozen = true;
                    until = () => Enemy.All.Exists(e => e.Dead);
                    break;
                case 59: // замах кулаком «Атланта»
                    goto case 12;
                case 60: // прицеливание из пистолета: мушка и целик
                    Place(new Vector3(300, 0.2f, 236), 0, -2);
                    E(EType.Thug, 300, 252, 180); Enemy.Frozen = true;
                    player.ForceAim = true;
                    break;
                case 61: // лица людей крупным планом
                    Place(new Vector3(300, 0.2f, 240.6f), 0, -6);
                    E(EType.Thug, 299.55f, 242.2f, 190); E(EType.Gunner, 300.5f, 242.3f, 170);
                    Enemy.Frozen = true;
                    break;
                case 62: // прохожие и сюжетные персонажи в полный рост
                    story.NewGame(false); story.TestStage(1);
                    Place(new Vector3(338, 0.2f, 270.5f), 180, 4);
                    break;
                case 63: // прохожий с зонтом крупно
                    Place(new Vector3(249.5f, 0.2f, 196), 0, 4);
                    foreach (var c in People.I.All) if (c.Civ && c.Umbrella) { c.I = 4; c.J = 3; c.C = 3; c.transform.position = new Vector3(249.5f, 0.12f, 200.5f); c.Yaw = 180; c.enabled = false; c.Body.Pose(0.4f, 0.5f, 0, 0, 0, 0, 3); c.Body.ShR.localRotation = Quaternion.Euler(-25, 0, 0); c.Body.ElR.localRotation = Quaternion.Euler(-100, 0, 0); c.transform.rotation = Quaternion.Euler(0, 200, 0); break; }
                    break;
                case 64: // укрытия: стрелки прячутся за машиной и углами и выглядывают
                    Place(new Vector3(300, 0.2f, 222), 0, -2); player.God = true;
                    E(EType.Gunner, 299, 250, 180); E(EType.Guard, 304, 252, 180); E(EType.Thug, 296, 254, 180); E(EType.Guard, 302, 257, 180);
                    foreach (var e in Enemy.All) e.Alert(player.transform.position);
                    break;
                case 65: // катана: блок
                case 66: // катана: удар
                    Place(new Vector3(300, 0.2f, 240), 0, -4); player.God = true;
                    player.Has[4] = true; player.Switch(4);
                    E(EType.Thug, 300.2f, 242.6f, 180); Enemy.Frozen = true;
                    if (n == 65) player.ForceAim = true;
                    break;
                case 67: // модификации: глушитель, оптика, магазин, бронебойные на ПП
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    player.Switch(1); player.Mods[1] = 15; player.ApplyMods();
                    break;
                case 68: // мастерская Калибра
                    story.NewGame(false); story.TestStage(3); story.Money = 3000; story.Rep = 2; player.Has[0] = true; player.Switch(0);
                    Place(new Vector3(270, 0.2f, 314.5f), 0, 0);
                    story.TestShop(2);
                    break;
                case 69: // ранения: выбитое оружие и хромота
                    Place(new Vector3(300, 0.2f, 238), 0, -4); player.God = true;
                    {
                        var a = E(EType.Gunner, 299, 244, 180); var b = E(EType.Guard, 302, 245, 180);
                        a.Wound(a.transform.position + a.transform.right * 0.3f + Vector3.up * 1.2f);
                        b.Wound(b.transform.position + Vector3.up * 0.4f);
                        Debug.Log("SIGNAL WOUND disarmed=" + a.Disarmed + " leg=" + b.LegT + " partLeg=" + b.PartMul(b.transform.position + Vector3.up * 0.4f) + " partArm=" + a.PartMul(a.transform.position + a.transform.right * 0.3f + Vector3.up * 1.2f));
                        a.Alert(player.transform.position); b.Alert(player.transform.position);
                    }
                    break;
                case 70: // выглянуть из-за угла
                    Place(new Vector3(291.5f, 0.2f, 228), 0, -2); player.God = true;
                    player.ForceAim = true; player.ForceLean = 1;
                    break;
                case 71: // бар изнутри: стойка, бутылки, посетители, автомат
                    Place(new Vector3(327, 0.2f, 272.5f), 180, 6);
                    break;
                case 72: // клиника: кресло, лампа, шкафы, монитор
                    Place(new Vector3(278, 0.2f, 271.5f), -125, 10);
                    break;
                case 73: // рынок: тенты, товар, продавцы
                    Place(new Vector3(263, 0.2f, 307), 15, 2);
                    break;
                case 74: // уличный музыкант
                    Place(new Vector3(305.6f, 0.2f, 284.2f), 80, 8);
                    break;
                case 75: // туман и пар из люков
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Fog, true);
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    break;
                case 76: // рассвет
                case 77: // день
                case 78: // закат
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(n == 77 ? Atmos.Weather.Clear : Atmos.Weather.Drizzle, true);
                    Atmos.I.Hour = n == 76 ? 6.4f : n == 77 ? 13 : 18.8f; Atmos.HourSpeed = 0;
                    Place(new Vector3(300, 0.2f, 230), 0, -8);
                    break;
                case 79: // перестрелка банд
                    Place(new Vector3(300, 0.2f, 236), 0, -2); player.God = true;
                    Street.I.TestWar(new Vector3(300, 0, 258));
                    break;
                case 80: // патруль «Гелиоса» проходит мимо и не трогает
                    Place(new Vector3(300, 0.2f, 236), 0, -2);
                    { var a = spawner.Sp(EType.Guard, 299, 244, Street.GPatrol); a.IsPatrol = true; a.Route = new[] { new Vector3(299, 0, 230), new Vector3(299, 0, 250) }; var b = spawner.Sp(EType.Guard, 300.5f, 245, Street.GPatrol); b.IsPatrol = true; b.Route = a.Route; }
                    break;
                case 81: // разговор: лицо, челюсть, голос
                    story.NewGame(false); story.TestStage(1);
                    Place(new Vector3(336.3f, 0.2f, 266.6f), 150, 0);
                    story.TestTalk(1);
                    until = () => story.InDialog && story.DlgT > 1.2f;
                    break;
                case 82: // квартира Эхо
                    story.NewGame(false); story.TestStage(6); boss.Stage = 4; exo.Owned = true; Quests.I.Mad = 3; player.Has[4] = true;
                    Home.I.Refresh(); player.Teleport(Home.I.Inside, 70); player.Pitch = 6;
                    break;
                case 83: // второй акт: Артур после концовки
                    story.NewGame(false); story.Stage = 9; Act2.I.TestStart(1, 1);
                    Place(new Vector3(336.3f, 0.2f, 266.6f), 150, 0);
                    Act2.I.Talk();
                    until = () => story.InDialog && story.DlgT > 4;
                    break;
                case 84: // мотоцикл в повороте
                    Place(new Vector3(297.2f, 0.2f, 238), 0, 0);
                    myCar = CarAt(new Vector3(297.2f, 0, 241)); player.EnterCar(myCar); myCar.Yaw = 0; myCar.Vel = new Vector3(0, 0, 20);
                    break;
                case 85: // погоня: перехватчик за машиной, стрельба из машины
                    Place(new Vector3(303.2f, 0.2f, 240), 0, 0); player.God = true;
                    myCar = CarAt(new Vector3(303.2f, 0, 244)); player.EnterCar(myCar); myCar.Yaw = 180;
                    Wanted.I.Add();
                    spawner.Sp(EType.Interceptor, 303, 225, Wanted.GCop, 12);
                    break;
                case 86: // гонка Савы: кольцо и таймер
                    Place(new Vector3(340, 0.2f, 292), 0, 0);
                    myCar = CarAt(new Vector3(340, 0, 299.4f)); player.EnterCar(myCar); myCar.Yaw = 0;
                    Race.I.TestStart(); myCar.Yaw = 90;
                    break;
                case 87: // окно навыков
                    story.NewGame(false); story.TestStage(3); story.PerkPts = 3; story.Perk[0] = true; story.Perk[3] = true; story.Perk[4] = true; story.Perk[9] = true; story.CharOpen = true;
                    Place(new Vector3(300, 0.2f, 262), 85, -4);
                    break;
                case 88: // сканер: семь скриптов
                    Place(new Vector3(300, 0.2f, 236), 0, -6); player.God = true;
                    E(EType.Guard, 300.2f, 248, 180); E(EType.Thug, 297.5f, 249, 180); E(EType.Thug, 302.5f, 250, 180);
                    Hack.I.ForceScan = true; Hack.I.Recalc(); Hack.I.Ram = Hack.I.MaxRam;
                    break;
                case 89: // терминал дома: улучшения «Атланта»
                    story.NewGame(false); story.TestStage(4); story.Money = 5000; exo.Owned = true; exo.Parts = 7;
                    player.Teleport(Home.I.Inside + new Vector3(-0.6f, 0, 1.8f), 0);
                    Home.I.Prompt(player.transform.position, out _, out var termAct); termAct?.Invoke();
                    until = () => story.InDialog && story.DlgT > 3;
                    break;
                case 90: // музыкант с гитарой лицом к игроку
                    Place(new Vector3(307.4f, 0.2f, 285.4f), 90, 6);
                    break;
                case 91: // мотоциклист сбоку
                    Place(new Vector3(297.2f, 0.2f, 238), 0, 0);
                    myCar = CarAt(new Vector3(297.2f, 0, 241)); player.EnterCar(myCar); myCar.Yaw = 90;
                    break;
                case 92: // оптика на ПП: сетка
                case 93: // коллиматор на пистолете
                    Place(new Vector3(300, 0.2f, 236), 0, -1);
                    E(EType.Gunner, 300.4f, 262, 180); Enemy.Frozen = true;
                    player.Switch(n == 92 ? 1 : 0); player.Mods[n == 92 ? 1 : 0] = Player.MOD_SCOPE; player.ApplyMods(); player.ForceAim = true;
                    break;
                case 94: case 95: case 96: case 97: case 98: // руки на каждом оружии
                case 99: case 100: // осмотр пистолета: первая и вторая сторона
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    player.Has[Player.KATANA] = true;
                    player.Switch(n >= 99 ? 0 : n - 94);
                    if (n >= 99) until = () => player.InspectT > 0 && player.InspectT < player.InspectLen - (n == 99 ? 1.4f : 2.55f);
                    break;
                case 107: case 108: case 109: case 110: // перезарядка руками: пистолет (магазин вынут), ПП (новый магазин), дробовик (патрон), винтовка (затвор)
                    {
                        Place(new Vector3(300, 0.2f, 236), 0, -4);
                        int w = n - 107; player.Switch(w); player.Mag[w] = 0;
                        float at = n == 107 ? 0.24f : n == 108 ? 0.6f : n == 109 ? 0.36f : 0.87f;
                        until = () => player.ReloadFrac >= at;
                    }
                    break;
                case 111: // бег: ствол опущен
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Switch(1); player.ForceSprint = true;
                    break;
                case 112: // стена перед носом: ствол к груди
                    {
                        Place(new Vector3(300, 0.2f, 236), 0, -4); player.Switch(3);
                        var bx = GameObject.CreatePrimitive(PrimitiveType.Cube); bx.transform.position = new Vector3(300, 1.5f, 236.95f); bx.transform.localScale = new Vector3(3, 3, 0.6f);
                    }
                    break;
                case 113: // оружие убрано
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Holster(true);
                    break;
                case 114: // тихое устранение
                    Place(new Vector3(300, 0.2f, 236), 0, 6);
                    E(EType.Thug, 300, 237.3f, 0); Enemy.Frozen = true;
                    until = () => player.TdT > 0 && player.TdT < 0.55f;
                    break;
                case 115: // подтягивание на уступ
                    {
                        Place(new Vector3(300, 0.2f, 236), 0, 10);
                        var bx = GameObject.CreatePrimitive(PrimitiveType.Cube); bx.transform.position = new Vector3(300, 0.65f, 237.2f); bx.transform.localScale = new Vector3(3, 1.3f, 1);
                        until = () => player.MantleT > 0 && player.MantleT < 0.45f;
                    }
                    break;
                case 116: // тело при взгляде вниз (днём, чтобы было видно)
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.HourSpeed = 0;
                    Place(new Vector3(300, 0.2f, 236), 0, 62);
                    break;
                case 117: // мокрые руки под ливнем
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.ForceWet = 1;
                    break;
                case 118: // окраска и брелок
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Paint[0] = 2; player.Charm[0] = 3; player.ApplyLooks();
                    break;
                case 119: // горящие обломки дрона
                    Place(new Vector3(300, 0.2f, 236), 0, 4);
                    E(EType.Drone, 300, 244, 180); Enemy.Frozen = true;
                    break;
                case 133: case 134: case 135: // «Корпорат»: другие планы катсцены сборки
                    story.NewGame(true, true); frames = 20000;
                    { int si = n == 133 ? 1 : n == 134 ? 4 : 6; until = () => Cut.Playing && Cut.I.Index == si && Cut.I.T > 3.5f; }
                    break;
                case 136: // «Корпорат»: Молох выходит из лаборатории через ворота (тест двигает его на восток)
                    story.NewGame(false, true); Place(new Vector3(24, 0.2f, 28), 90, 0);
                    break;
                case 137: // «Корпорат»: магазин имплантов у доктора Вейс
                    story.NewGame(false, true); story.Money = 2000; story.OpenShop(3);
                    break;
                case 138: // «Корпорат»: контракты совета у доктора Вейс
                    story.NewGame(false, true); Corp.I.TestStage(4); Place(Corp.P_WEISS + new Vector3(1.8f, 0.2f, 1.6f), 0, 0); player.LookAt(Corp.P_WEISS + Vector3.up * 1.6f);
                    until = () => { if (!story.InDialog && story.Prompt != null) story.TestPrompt(); if (story.InDialog && story.DlgI == 0 && story.DlgT > 2) story.Choose(0); return story.InDialog && story.DlgI == 1 && story.DlgT > 8; };
                    break;
                case 139: // «Корпорат»: журнал с контрактами и карта с меткой контракта
                case 140:
                    story.NewGame(false, true); Corp.I.TestStage(4); Corp.I.Ctr[0] = 1; Corp.I.Ctr[2] = 2;
                    menu.Open(n == 139 ? Menu.Mode.Journal : Menu.Mode.Map);
                    break;
                case 141: case 142: case 144: // день: туман в 9 утра, ясный полдень, морось в 15 ч — проверка яркости
                    Atmos.I.LockWeather = true; Atmos.HourSpeed = 0;
                    Atmos.I.SetWeather(n == 141 ? Atmos.Weather.Fog : n == 142 ? Atmos.Weather.Clear : Atmos.Weather.Drizzle, true); Atmos.I.Hour = n == 141 ? 8.85f : n == 142 ? 13 : 15;
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    break;
                case 145: // отладка: та же сцена полудня, но экспозиция на 4 ступени темнее — должна быть почти чёрной
                    Atmos.I.LockWeather = true; Atmos.HourSpeed = 0; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.I.exposureEV = 2.5f;
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    break;
                case 146: // «Атлант» на ложементе: катсцена, Эхо в кадре целиком
                    story.NewGame(false); story.TestStage(2); story.Secret = 1; Place(Exo.P_EXO + new Vector3(3, 0.2f, -1.5f), 270, 0); frames = 8000;
                    until = () => { if (!Cut.Playing && story.Prompt != null) story.TestPrompt(); return Cut.Playing && Cut.I.Index == 1 && Cut.I.T > 3; };
                    break;
                case 147: // «Атлант» надет на складе: Молох падает на дорогу у ворот (снимок с порога склада)
                    story.NewGame(false); story.TestStage(1); story.Secret = 2; Exo.I.Owned = true; Exo.I.HideCradle(); Exo.I.Toggle(); player.God = true;
                    Place(new Vector3(34, 0.2f, 28), 90, 8); frames = 6000; boss.SkipIntro = true;
                    until = () => boss.Mol != null && boss.Mol.transform.position.y < 1;
                    break;
                case 148: // катсцена смотрит на игрока: Эхо должен быть виден целиком (с торсом и головой), без оружия в воздухе
                    Place(new Vector3(300, 0.2f, 236), 0, 0); player.Switch(0);
                    { Vector3 pp = new Vector3(300, 0, 236); Cut.I.Play(new System.Collections.Generic.List<Cut.Shot> { new Cut.Shot(30, pp + new Vector3(1.6f, 1.6f, 2.6f), pp + Vector3.up * 1.0f, pp + new Vector3(1.6f, 1.6f, 2.6f), pp + Vector3.up * 1.0f, "", "") }, null); }
                    break;
                case 150: // порядок прохождения: без маяка «Атлант» не отзывается, заказы Артура — только после знакомства с ним
                    story.NewGame(false); story.TestStage(2); story.Secret = 0; Place(Exo.P_EXO + new Vector3(3, 0.2f, -1.5f), 270, 0); frames = 120;
                    break;
                case 151: case 152: case 161: // 161 — вспышка молнии; мокрый асфальт ночью (ливень) и он же сухой (ясно) — отражения неона
                    Atmos.I.LockWeather = true; Atmos.HourSpeed = 0; Atmos.I.Hour = 23;
                    Atmos.I.SetWeather(n != 152 ? Atmos.Weather.Downpour : Atmos.Weather.Clear, true);
                    Place(new Vector3(242, 0.2f, 300), 90, -8);
                    break;
                case 155: case 156: // ноги каркаса от первого лица на ходу: «Атлант» (155) и «Молох» (156), взгляд вниз, днём
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.HourSpeed = 0;
                    exo.Owned = true; exo.HideCradle(); exo.Toggle(); if (n == 156) { exo.Owned2 = true; exo.SwitchFrame(); }
                    Place(new Vector3(240, 0.2f, 205), 180, 72); // свободная улица без машин
                    testPad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>(); testPad.MakeCurrent(); Keys.UsingPad = true; player.Locked = true;
                    break;
                case 153: case 154: // тело от первого лица на ходу: взгляд вниз (153) и вперёд-вниз (154), днём
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.HourSpeed = 0;
                    Place(new Vector3(300, 0.2f, 240), 180, n == 153 ? 75 : 55); // лицом к солнцу, чтобы ноги не были в собственной тени
                    testPad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>(); testPad.MakeCurrent(); Keys.UsingPad = true; player.Locked = true;
                    break;
                case 143: // трафик: через ~50 с считаем стоящие машины (взаимная блокировка)
                    Place(new Vector3(300, 0.2f, 236), 0, 40); frames = 12000;
                    break;
                case 129: // «Корпорат»: катсцена сборки, голова почти села на корпус
                    story.NewGame(true, true); frames = 3000;
                    until = () => Cut.Playing && Cut.I.Index == 2 && Cut.I.T > 5.2f;
                    break;
                case 130: // «Корпорат»: Молох в лаборатории после сборки, напротив доктор Вейс
                    story.NewGame(false, true); player.LookAt(Corp.P_WEISS + Vector3.up * 1.6f);
                    break;
                case 131: // главное меню: выбор режима, выделен «Корпорат»
                    spawner.Setup(); menu.ShowMain(); menu.TestChoose(1);
                    break;
                case 132: // «Корпорат»: разговор с информатором Лисой; Артура в этом режиме нет
                    story.NewGame(false, true); Corp.I.TestStage(4); Place(Corp.P_LISA + new Vector3(0, 0.2f, 2.2f), 180, 0); player.LookAt(Corp.P_LISA + Vector3.up * 1.6f); Debug.Log("SIGNAL NPC arthur=" + People.I.Barge.gameObject.activeSelf + " marta=" + People.I.Marta.gameObject.activeSelf);
                    until = () => { if (!story.InDialog && story.Prompt != null) story.TestPrompt(); return story.InDialog && story.DlgT > 3; };
                    break;
                case 302: case 303: case 304: // кадр трейлера «Корпорат» без записи: бои 1, 2, 3 — «руки в разные стороны»
                    Place(new Vector3(300, 0.2f, 266.5f), 0, 0); frames = 99999;
                    { var tc = gameObject.AddComponent<TrailerCorp>(); tc.NoCapture = true; tc.Begin((t, x, z, y) => E(t, x, z, y), Path.Combine(Path.GetDirectoryName(Application.dataPath), "trailer_test")); float at = n == 302 ? 19.6f : n == 303 ? 32.2f : 42.8f; until = () => { if (tc.Clock <= at) return false; Debug.Log("SIGNAL SPLIT " + tc.Dbg); return true; }; }
                    break;
                case 301: // трейлер режима «Корпорат»: кадры в Build/trailer_corp (trailer.ps1 -Test 301)
                    Place(new Vector3(300, 0.2f, 266.5f), 0, 0); frames = 999999;
                    gameObject.AddComponent<TrailerCorp>().Begin((t, x, z, y) => E(t, x, z, y), Path.Combine(Path.GetDirectoryName(Application.dataPath), "trailer_corp"));
                    break;
                case 300: // трейлер: запись кадров в Build/trailer (см. trailer.ps1)
                    Place(new Vector3(20, 0.2f, 20), 45, 0); frames = 999999;
                    gameObject.AddComponent<Trailer>().Begin((t, x, z, y) => E(t, x, z, y), Path.Combine(Path.GetDirectoryName(Application.dataPath), "trailer"));
                    break;
                case 305: case 306: // релизный трейлер: геймплей под песню; 306 — черновик, каждый 15-й кадр
                    frames = 9999999;
                    gameObject.AddComponent<TrailerRelease>().Begin((t, x, z, yw, y) => E(t, x, z, yw, y), Path.Combine(Path.GetDirectoryName(Application.dataPath), n == 305 ? "trailer_release" : "trailer_draft"), n == 305 ? 1 : 15);
                    break;
                case 127: // осмотр выпирающей розовой панели у бара
                    Place(new Vector3(356, 0.2f, 246), 0, 0); player.LookAt(new Vector3(348, 13, 253.7f)); player.Cam.fieldOfView = 30;
                    break;
                case 121: // бег с катаной
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Has[Player.KATANA] = true; player.Switch(Player.KATANA); player.ForceSprint = true;
                    break;
                case 122: case 123: case 124: case 125: case 126: // виртуальный геймпад PlayStation (125 — обычный Gamepad: проверка стика, у HID-геймпадов стик тестовым событием не записать): 122 — DualShock 4 (подсказки), 123 — DualSense (ходьба и огонь), 124 — DualShock 3 (меню управления)
                    {
                        Place(new Vector3(300, 0.2f, 236), 0, -4); player.Switch(1);
                        UnityEngine.InputSystem.Gamepad pad = n == 122 ? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualSenseGamepadHID>()
                            : n == 123 ? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualShock4GamepadHID>()
                            : n >= 125 ? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>()
                            : (UnityEngine.InputSystem.Gamepad)UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualShock3GamepadHID>();
                        pad.MakeCurrent(); Keys.UsingPad = true; testPad = pad; testStart = player.transform.position; player.Locked = true;
                        if (n == 124) { Menu.I.Open(Menu.Mode.Settings); Menu.I.M = Menu.Mode.Controls; }
                        Debug.Log("SIGNAL PAD " + pad.GetType().Name + " style=" + Keys.Style + " A=" + Keys.PadA + " fire=" + Keys.NPad(Act.Fire) + " select=" + Keys.NPad(Act.Map));
                    }
                    break;
                case 120: // мастерская Калибра: окраски и брелоки
                    Place(new Vector3(300, 0.2f, 236), 0, 0); player.Switch(0); story.TestShop(2);
                    break;
                case 106: // катана, вторая сторона
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Has[Player.KATANA] = true; player.Switch(Player.KATANA);
                    until = () => player.InspectT > 0 && player.InspectT < player.InspectLen - 2.45f;
                    break;
                case 104: case 105: // осмотр ПП (ствол вверх) и катаны (клинок плашмя)
                    Place(new Vector3(300, 0.2f, 236), 0, -4); player.Has[Player.KATANA] = true; player.Switch(n == 104 ? 1 : Player.KATANA);
                    until = () => player.InspectT > 0 && player.InspectT < player.InspectLen - (n == 104 ? 1.8f : 0.95f);
                    break;
                case 101: // настройки → управление
                    Place(new Vector3(300, 0.2f, 236), 0, 0);
                    Menu.I.Open(Menu.Mode.Settings); Menu.I.M = Menu.Mode.Controls;
                    break;
                case 102: // пар из люка
                    {
                        Vector3 mh = Street.I.NearestManhole(new Vector3(300, 0, 240));
                        Place(mh + new Vector3(0, 0.2f, -5), 0, -8);
                    }
                    break;
                case 103: // дым после взрыва (днём)
                    Atmos.I.LockWeather = true; Atmos.I.SetWeather(Atmos.Weather.Clear, true); Atmos.I.Hour = 13; Atmos.HourSpeed = 0;
                    Place(new Vector3(300, 0.2f, 236), 0, -2);
                    break;
                case 17: // «Хронос» в бою
                    Place(new Vector3(300, 0.2f, 236), 0, -4);
                    E(EType.Thug, 297.6f, 243, 180); E(EType.Gunner, 299.6f, 244.5f, 175); E(EType.Guard, 302f, 246.5f, 165);
                    foreach (var e in Enemy.All) e.Alert(player.transform.position);
                    break;
            }
        }

        UnityEngine.InputSystem.Gamepad testPad; Vector3 testStart;
        IEnumerator Shot()
        {
            // замер производительности: без vsync и ограничения кадров, по второй половине прогона
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            float perfSum = 0, perfMax = 0; int perfN = 0;
            for (int i = 0; i < frames; i++)
            {
                if (i >= frames / 2) { float ms = Time.unscaledDeltaTime * 1000; perfSum += ms; perfMax = Mathf.Max(perfMax, ms); perfN++; }
                if (test == 4 && i == frames - 3) player.Fire();
                if (test == 150 && i == 60)
                {
                    string pr = story.Prompt; int gigs0 = 0; foreach (var m in story.Markers()) if (m.c.b > 0.95f && m.c.r < 0.35f) gigs0++;
                    story.TestPrompt();
                    bool beacon = false; foreach (var m in story.Markers()) if (m.name == "Маяк") beacon = true;
                    Debug.Log("SIGNAL SEQ prompt=" + pr + " secret=" + story.Secret + " cut=" + Cut.Playing + " beaconMarker=" + beacon + " gigMarkersStage1=" + gigs0);
                    story.Secret = 1;
                }
                if (test == 150 && i == 62) Debug.Log("SIGNAL SEQ after beacon prompt=" + story.Prompt);
                if ((test == 153 || test == 154) && i == frames - 1) { var fb = player.transform.Find("FpBody"); string s = "SIGNAL FPBODY vel=" + player.Velocity.magnitude.ToString("0.00") + " moved=" + (player.transform.position - new Vector3(300, 0, 236)).WithY(0).magnitude.ToString("0.0") + " hipL=" + fb.GetComponentsInChildren<Transform>()[0].name + " cam=" + player.Cam.transform.position.ToString("0.000") + " root=" + player.transform.position.ToString("0.000") + " fb=" + (fb ? fb.position.ToString("0.000") : "-"); if (fb) foreach (var mr in fb.GetComponentsInChildren<MeshRenderer>()) if (mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && mr.bounds.max.y > player.transform.position.y + 1.3f) s += " | " + mr.transform.parent.name + " y" + mr.bounds.min.y.ToString("0.00") + ".." + mr.bounds.max.y.ToString("0.00") + " z" + player.transform.InverseTransformPoint(mr.bounds.center).z.ToString("0.00"); Debug.Log(s); }
                if ((test == 155 || test == 156) && i == frames - 1)
                {
                    // сколько видимых в кадре деталей ног каркаса (не теневых) попадает в поле зрения камеры
                    var fe = player.transform.Find("FpExo"); int vis = 0, tot = 0; var cm = player.Cam.GetComponent<Camera>();
                    if (fe) foreach (var mr in fe.GetComponentsInChildren<MeshRenderer>())
                        if (mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) { tot++; var v = cm.WorldToViewportPoint(mr.bounds.center); if (v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) vis++; }
                    Debug.Log("SIGNAL FPEXO frame=" + exo.Frame + " active=" + (fe && fe.gameObject.activeSelf) + " legParts=" + tot + " inView=" + vis + " vel=" + player.Velocity.magnitude.ToString("0.00"));
                }
                if ((test == 99 || test == 100 || test == 104 || test == 105 || test == 106) && i == 120) player.Inspect();
                if (test >= 107 && test <= 110 && i == 120) player.Fire();
                if (test == 143 && i == frames - 1) { int st0 = 0, tr = 0; foreach (var c in Cars.I.All) if (c.Traffic && !c.Crushed) { tr++; if (c.Speed < 0.5f) st0++; } Debug.Log("SIGNAL CARS traffic=" + tr + " stopped=" + st0); }
                if (test == 161 && i >= frames - 6) Atmos.I.TestBolt();
                if ((test == 142 || test == 145) && i == frames - 1) Debug.Log("SIGNAL EXP ev=" + Atmos.I.ExposureNow + " dayK=" + Atmos.I.DayK);
                if (test == 136) { player.GetComponent<CharacterController>().Move(new Vector3(0.06f, -0.05f, 0)); if (i == frames - 1) Debug.Log("SIGNAL GATE x=" + player.transform.position.x.ToString("0.0") + " y=" + player.transform.position.y.ToString("0.0") + " z=" + player.transform.position.z.ToString("0.0")); }
                if (test == 126 && i == 120) { player.Switch(2); }
                if (test == 126 && i == 190) { player.Fire(); }
                if (test == 126 && i == 191) Debug.Log("SIGNAL RUMBLE shot lo=" + Rumble.OutLo.ToString("0.00") + " hi=" + Rumble.OutHi.ToString("0.00"));
                if (test == 126 && i == 205) Debug.Log("SIGNAL RUMBLE idle lo=" + Rumble.OutLo.ToString("0.00") + " hi=" + Rumble.OutHi.ToString("0.00"));
                if (test == 126 && i == 210) player.Hurt(30, player.transform.position + Vector3.forward);
                if (test == 126 && i == 211) Debug.Log("SIGNAL RUMBLE hurt lo=" + Rumble.OutLo.ToString("0.00") + " hi=" + Rumble.OutHi.ToString("0.00"));
                if (test == 126 && i == 230) { Keys.UsingPad = false; }
                if (test == 126 && i == 231) { player.Fire(); }
                if (test == 126 && i == 233) Debug.Log("SIGNAL RUMBLE keyboard lo=" + Rumble.OutLo.ToString("0.00") + " hi=" + Rumble.OutHi.ToString("0.00"));
                if ((test == 123 || test == 125 || (test >= 153 && test <= 156)) && i >= 60) using (UnityEngine.InputSystem.LowLevel.StateEvent.From(testPad, out var ev)) { testPad.leftStick.x.WriteValueIntoEvent(0f, ev); testPad.leftStick.y.WriteValueIntoEvent(1f, ev); testPad.rightTrigger.WriteValueIntoEvent(test >= 153 ? 0f : 1f, ev); UnityEngine.InputSystem.InputSystem.QueueEvent(ev); }
                if (test == 155 || test == 156) player.Pitch = 72; // взгляд держим вниз: событие «Гелиоса» в начале каркаса может сдвинуть камеру
                if ((test == 123 || test == 125) && i == frames - 1) Debug.Log("SIGNAL PADMOVE moved=" + (player.transform.position - testStart).magnitude.ToString("0.00") + " mag=" + player.Mag[1] + " using=" + Keys.UsingPad + " cur=" + Gamepad.current + " stick=" + testPad.leftStick.ReadValue() + " rt=" + testPad.rightTrigger.ReadValue() + " move=" + Keys.Move() + " locked=" + player.Locked + " hold=" + player.InputHold + " fireHeld=" + Keys.Held(Act.Fire) + " added=" + testPad.added + " enabled=" + testPad.enabled);
                if (test == 114 && i == 110) { var te = Enemy.All[Enemy.All.Count - 1]; player.Teleport(te.transform.position - te.transform.forward * 1.2f + Vector3.up * 0.2f, te.transform.eulerAngles.y); player.Pitch = 6; }
                if (test == 114 && i == 120) player.TryTakedown();
                if (test == 115 && i == 120) player.ForceMantle = true;
                if (test == 119 && i == 40) { var dr = Enemy.All[Enemy.All.Count - 1]; dr.Damage(99999, false, dr.Center, Vector3.forward); }
                if (test == 102 && i == frames - 1) { string s = ""; foreach (var ps in Street.I.steam) s += ps.particleCount + "@" + ps.transform.position.ToString("0") + (ps.isPlaying ? "P" : "-") + (ps.isEmitting ? "E" : "-") + (ps.emission.enabled ? "e" : "-") + ps.time.ToString("0.0") + "r" + ps.emission.rateOverTime.constant + "a" + ps.gameObject.activeInHierarchy + " "; Debug.Log("SIGNAL STEAM ts=" + Time.timeScale + " dt=" + Time.deltaTime + " paused0=" + Street.I.steam[0].isPaused + " stopped0=" + Street.I.steam[0].isStopped + " cull=" + Street.I.steam[0].main.cullingMode + " ring=" + Street.I.steam[0].main.ringBufferMode + " " + s); }
                if (test == 103 && i == frames - 1) { var sr = Fx.I.smoke.GetComponent<ParticleSystemRenderer>(); Debug.Log("SIGNAL SMOKE n=" + Fx.I.smoke.particleCount + " fire=" + Fx.I.fire.particleCount + " mat=" + sr.sharedMaterial.name + " sh=" + sr.sharedMaterial.shader.name + " tex=" + sr.sharedMaterial.GetTexture("_UnlitColorMap") + " col=" + sr.sharedMaterial.GetColor("_UnlitColor") + " en=" + sr.enabled + " ts=" + Fx.I.smoke.textureSheetAnimation.enabled); }
                if (test == 103 && i == frames - 30) Fx.I.Explode(player.transform.position + new Vector3(0, 0.3f, 9), 0.1f, 0, false, false);
                if (test == 9 && i == frames - 70)
                {
                    var e = Enemy.All[0];
                    player.LookAt(e.transform.position + Vector3.up * 1.62f);
                }
                if (test == 9 && i == frames - 68) { player.Fire(); player.Pitch += 6; }
                if (test == 3) player.transform.position = new Vector3(120, 130, 90);
                if ((test == 12 || test == 59) && i == 40) exo.Punch();
                if (test == 12 && exo.PunchPhase >= 0.23f) break;
                if (test == 59 && exo.PunchPhase >= 0.12f) break;
                if (test == 13 && i == frames - 9) exo.Blast(player.transform.position + Vector3.up, 12, 95);
                if (test == 14 && i == frames - 24) { player.LookAt(new Vector3(300f, 1.2f, 248.5f)); }
                if (test == 14 && i == frames - 22) exo.Crush();
                if (test == 17 && i == frames - 40) exo.ChronoT = 6;
                if ((test == 22 || test == 23) && i == 30) { mol.Damage(99999, false, mol.Center, Vector3.forward); }
                if (test == 23 && i == 50) boss.TakeBody();
                if (test == 24 && i > frames - 40 && i % 5 == 0) exo.FireMG();
                if (test == 24 && i == frames - 30) exo.FireRockets();
                if ((test == 25 || test == 26) && i == 20) boss.InterceptDeath();
                if (test == 25 && i == 24) Cut.I.Seek(1, 1.62f);
                if (test == 26 && i == 24) Cut.I.Seek(1, 1.5f);
                if (test == 26 && i == 40) Cut.I.Seek(2, 1.0f);
                if ((test == 25 && i == 30) || (test == 26 && i == 48) || (test == 22 && i == 58)) break;
                if (test == 53 && i == 20) { Hack.I.Cast(3); Hack.I.ForceScan = false; }
                if (test == 88 && i == 30) Hack.I.Cast(5);
                if (test == 58 && i == 30) Fx.I.Grenade(player.Eye + Vector3.forward * 0.6f, new Vector3(0, 4, 12));
                if (test == 66 && i == frames - 20) player.Fire();
                if (test == 66 && i == frames - 14) break;
                if (test == 64 && i == frames - 1) { int c = 0; foreach (var e in Enemy.All) if (e.InCover) c++; Debug.Log("SIGNAL COVER inCover=" + c + " of " + Enemy.All.Count); }
                if (test == 80 && i == frames - 1) { int st2 = 0; foreach (var e in Enemy.All) if (e.IsPatrol) st2 = Mathf.Max(st2, e.State); Debug.Log("SIGNAL PATROL maxState=" + st2 + " wanted=" + Wanted.I.Level); }
                if (test == 79 && i == frames - 1) { int dead = 0; foreach (var e in Enemy.All) if (e.Dead) dead++; Debug.Log("SIGNAL WAR dead=" + dead + " wanted=" + Wanted.I.Level + " money=" + story.Money); }
                if (test == 31 && i == frames - 30) player.LookAt(new Vector3(303.2f, 0.8f, 244));
                if (test == 31 && i == frames - 28) exo.Crush();
                if (test == 84) { myCar.Vel = new Vector3(Mathf.Sin(myCar.Yaw * Mathf.Deg2Rad), 0, Mathf.Cos(myCar.Yaw * Mathf.Deg2Rad)) * 14; myCar.Steer = 0.7f; myCar.Speed = 14; myCar.Yaw = 0; myCar.P = new Vector3(297.2f, 0, 241); }
                if (test == 85 && i > frames - 60 && i % 6 == 0) { player.Switch(1); player.Fire(); }
                if (test == 30 || test == 29) { myCar.Vel = new Vector3(0, test == 30 ? 0.5f : 0, 15 + (test == 30 ? 5 : 0)); }
                if (test == 158)
                {
                    if (i >= 60 && i < 100) { player.LookAt(civA.transform.position + Vector3.up * 1.2f); if (i % 4 == 0) exo.FireMG(); }
                    if (i == 120) { Fx.I.Explode(civB.transform.position + new Vector3(2, 0.3f, 0), 4.5f, 70, false, true); Fx.I.Explode(civC.transform.position + new Vector3(-2, 0.3f, 0), 4.5f, 70, false, true); Fx.I.Explode(Corp.P_WEISS + new Vector3(0, 0.3f, 1), 4.5f, 70, false, true); }
                    if (i == 130) player.LookAt(new Vector3(300, 0.5f, 256));
                    if (i == frames - 1) Debug.Log("SIGNAL CORPKILL corp=" + Corp.On + " frame=" + exo.Frame + " worn=" + exo.Worn + " mg=" + civA.Dead + " rocketB=" + civB.Dead + " rocketNpc=" + civC.Dead + " weiss=" + (People.I.Extra.Count > 0 && People.I.Extra[0].Dead) + " wanted=" + Wanted.I.Level + " rep=" + story.Rep);
                }
                if (test == 157)
                {
                    if (i == 150) Sfx.I.GunAt(Sfx.G.Carbine, player.Eye + player.transform.forward * 8, 0.6f, 1);
                    if (i == 162) Debug.Log("SIGNAL GUN near rms " + Rms().ToString("0.0000"));
                    if (i == 200) Sfx.I.GunAt(Sfx.G.Carbine, player.Eye + player.transform.forward * 90, 0.6f, 1);
                    if (i == 212) Debug.Log("SIGNAL GUN far rms " + Rms().ToString("0.0000"));
                    if (i == 100) player.Fire();
                    if (i == 112) Debug.Log("SIGNAL GUN player rms " + Rms().ToString("0.0000"));
                }
                if (test == 32)
                {
                    if (i == 60 || i == 200) { var rs = Sfx.I.rainSrc; Debug.Log("SIGNAL AUDIO ambient rms " + Rms().ToString("0.0000") + " playing=" + rs.isPlaying + " t=" + rs.time + " len=" + rs.clip.length + " vol=" + rs.volume + " pitch=" + rs.pitch + " vVirtual=" + rs.isVirtual + " samples=" + rs.clip.samples + " load=" + rs.clip.loadState); }
                    if (i == 80) player.Fire();
                    if (i == 81) Debug.Log("SIGNAL AUDIO shot rms " + Rms().ToString("0.0000"));
                    if (i == 120) Fx.I.Explode(player.transform.position + new Vector3(0, 0, 12), 0.1f, 0, false, false);
                    if (i == 122) Debug.Log("SIGNAL AUDIO boom rms " + Rms().ToString("0.0000"));
                }
                if (until != null && until()) break;
                yield return null;
            }
            if (perfN > 0) Debug.Log("SIGNAL PERF test=" + test + " avg=" + (perfSum / perfN).ToString("0.00") + "ms max=" + perfMax.ToString("0.0") + "ms n=" + perfN);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            string dir = Path.GetDirectoryName(Application.dataPath);
            File.WriteAllBytes(Path.Combine(dir, "shot_" + test + ".png"), tex.EncodeToPNG());
            Application.Quit();
        }
    }
}
