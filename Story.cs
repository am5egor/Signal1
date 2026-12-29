using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace Signal
{
    // Сюжет «Остаточного сигнала» (перенос story.h): этапы, диалоги, магазины, катсцены, заказы,
    // секретное задание «Атлант», Коллектор и три концовки. Плюс деньги, опыт, уровни, атрибуты, импланты.
    public class Story : MonoBehaviour
    {
        public static Story I;
        public static readonly Vector3 P_WAKE = new Vector3(264, 0, 269), P_DOC = new Vector3(267, 0, 263), P_FIXER = new Vector3(338, 0, 265), P_VENDOR = new Vector3(270, 0, 317.4f),
            P_CRATE = new Vector3(78, 0, 438), P_SUBTERM = new Vector3(510, 0, 73.5f), P_HTERM = new Vector3(510, 0, 527), P_BOSS = new Vector3(510, 0, 518),
            P_GIG1 = new Vector3(90, 0, 158), P_GIG2 = new Vector3(450, 0, 334), P_GIG3 = new Vector3(150, 0, 506), P_DELIVER = new Vector3(330, 0, 297),
            P_BEACON = new Vector3(276, 0, 351.4f), P_HDOOR = new Vector3(510, 0, 486);

        // ---------- Состояние ----------
        public int Stage, Secret, Money, Rep, Lvl = 1, Xp, AttrPts, Kills;
        public int Ending = -1;
        // Ветки навыков: 4 ветки по 3 навыка, очко навыка за каждый уровень. Навык ветки открывается после предыдущего.
        public readonly bool[] Perk = new bool[12]; public int PerkPts;
        public static readonly string[] BRANCH = { "СТРЕЛОК", "ВЗЛОМЩИК", "ТЕНЬ", "ЖЕЛЕЗО" };
        public static readonly string[] PERK_NAME = { "Твёрдая рука", "Быстрые руки", "Снайпер", "Разгон ОЗУ", "Экономия", "Вирус", "Мягкий шаг", "Тихие руки", "Призрак", "Толстая кожа", "Адреналин", "Берсерк" };
        public static readonly string[] PERK_DESC = { "−25% разброса и отдачи", "перезарядка на 30% быстрее", "урон в голову ×1,25", "+3 ОЗУ", "скрипты дешевле на 1 ОЗУ", "«Перегрев» перекидывается на соседей", "тебя замечают на 40% медленнее", "тихое устранение и подозревающих, опыт ×2", "после устранения 3 с тебя не видят", "+25 здоровья", "восстановление через 2,5 с и вдвое быстрее", "катана +40%; при здоровье < 30% урон −25%" };
        public bool P(int k) => Perk[k];
        public void BuyPerk(int k)
        {
            if (Perk[k] || PerkPts <= 0 || (k % 3 > 0 && !Perk[k - 1])) { Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            Perk[k] = true; PerkPts--; Recalc(); Sfx.I.Play(Sfx.I.pickup, 0.6f, 1.1f); Note("Навык: " + PERK_NAME[k]);
        } // выбор в архиве: 0 своё, 1 чужое, 2 остаточный сигнал
        public readonly int[] Gig = new int[3], Attr = new int[5];
        public readonly bool[] Cw = new bool[10];
        public static readonly string[] ATTR_NAME = { "ТЕЛО", "РЕФЛЕКСЫ", "ТЕХНИКА", "ИНТЕЛЛЕКТ", "ХЛАДНОКРОВИЕ" };
        public static readonly string[] ATTR_DESC = { "+10 здоровья", "урон оружия и скорость перезарядки", "защита от урона, больше денег с врагов", "+1 ОЗУ, сила скриптов, варианты в разговорах", "скрытность, урон в голову" };
        public static readonly string[] CW_NAME = { "«Кузнечик»", "«Импульс»", "«Хронос»", "«Панцирь»", "Регенератор «Гидра»", "«Око»", "«Отражатель»", "«Вампир»", "«Форсаж»", "«Нейроускоритель»" };
        public static readonly string[] CW_DESC = { "Усиленные сухожилия: двойной прыжок", "Рывок в сторону движения (Q)", "Сильное замедление времени на 6 с (Z)", "Подкожная броня: −30% урона", "Здоровье восстанавливается вдвое быстрее", "Оптика: +50% урона в голову", "Подкожное поле: каждое пятое попадание не причиняет вреда", "Нанофильтр крови: +10 здоровья за каждого убитого врага", "Миостимуляторы ног: бег и шаг на 25% быстрее", "Разгон деки: ОЗУ для взлома восстанавливается вдвое быстрее" };
        static readonly int[] CW_PRICE = { 900, 800, 1800, 1200, 1400, 1000, 1300, 1200, 900, 1000 };
        static readonly string[] GIG_NAME = { "Логово «Ржавых»", "Хирург", "Угнанный фургон" };
        static readonly string[] GIG_DESC = { "Зачисти точку банды в северо-западном секторе.", "Устрани мясника по кличке Хирург на востоке.", "Забери фургон со стоянки на юго-западе и пригони к бару." };
        static readonly Vector3[] GIG_POS = { P_GIG1, P_GIG2, P_GIG3 };
        static readonly int[] GIG_PAY = { 500, 700, 600 };
        public static readonly int[] WEAPON_PRICE = { 0, 900, 1500, 2400 }, WEAPON_REP = { 0, 1, 2, 3 }, AMMO_PRICE = { 40, 60, 70, 90 };

        Spawner sp; Player pl;

        public void Setup(Spawner spawner) { I = this; sp = spawner; pl = Player.I; }

        public int MaxHp => 100 + 10 * Attr[0] + 5 * (Lvl - 1) + (Perk[9] ? 25 : 0);
        public void Recalc() { pl.MaxHp = MaxHp; Hack.I?.Recalc(); }
        public void XpGain(int n)
        {
            Xp += n;
            while (Xp >= 100 * Lvl) { Xp -= 100 * Lvl; Lvl++; AttrPts++; PerkPts++; Recalc(); pl.Hp = pl.MaxHp; Note("НОВЫЙ УРОВЕНЬ " + Lvl + ": очко атрибута и очко навыка (P)"); Sfx.I.Play(Sfx.I.pickup, 0.7f, 0.7f); }
        }
        public static void Note(string s) => Hud.I.Note(s);

        // ---------- Новая игра и песочница для тестов ----------
        public void NewGame(bool intro, bool corp = false)
        {
            Corp.On = corp;
            Stage = 0; Secret = 0; Money = 0; Rep = 0; Lvl = 1; Xp = 0; PerkPts = 0; for (int i = 0; i < 12; i++) Perk[i] = false;
            if (corp) { Secret = 2; Exo.I.HideCradle(); } // за Молоха: «Атлант» уже украден, охраны «Гелиоса» на складе нет — склад теперь лаборатория
            Quests.I?.NewGame(); Ending = -1; if (Act2.I) Act2.I.Act = 0;
            for (int i = 0; i < 5; i++) pl.Has[i] = false;
            for (int i = 0; i < 4; i++) pl.Mods[i] = 0;
            for (int i = 0; i < 5; i++) { pl.Paint[i] = 0; pl.Charm[i] = 0; }
            pl.ApplyMods(); pl.ApplyLooks();
            pl.Weapon = 0; pl.ShowGun();
            Recalc(); pl.Hp = pl.MaxHp;
            pl.Teleport(P_WAKE + Vector3.up * 0.2f, Mathf.Atan2(P_DOC.x - P_WAKE.x, P_DOC.z - P_WAKE.z) * Mathf.Rad2Deg);
            WorldSpawns();
            if (corp) { Corp.I.Begin(intro); return; }
            Action begin = () => { Note("ЗАДАНИЕ: " + Objective); };
            if (intro) CutIntro(begin); else begin();
        }
        public void Sandbox()
        {
            Stage = 9; Secret = 2; Money = 5000;
            for (int i = 0; i < 5; i++) pl.Has[i] = true;
            Cw[2] = true;
            Recalc();
        }

        // ---------- Задание и метки ----------
        public string Objective
        {
            get
            {
                if (Corp.On && Corp.I != null) return Corp.I.Objective;
                switch (Stage)
                {
                    case 0: return "Поговори с Мартой";
                    case 1: return "Найди фиксера Артура в баре «Последний такт» (через дорогу на восток)";
                    case 2: return "Забери контейнер с имплантами со склада «Ржавых»";
                    case 3: return "Вернись к Артуру";
                    case 4: return "Взломай ретранслятор на подстанции «Гелиос»";
                    case 5: return "Отнеси ключ Марте";
                    case 6: return "Проникни в архив «Гелиос Кредит»";
                    case 7: return "Уничтожь Коллектора";
                    case 8: return "Подключись к терминалу архива";
                    default: return Act2.I != null && Act2.I.Objective != null ? Act2.I.Objective : "Свободная игра: Меридиан твой";
                }
            }
        }
        public Vector3? ObjectivePos
        {
            get
            {
                if (Corp.On && Corp.I != null) return Corp.I.Pos;
                switch (Stage)
                {
                    case 0: case 5: return P_DOC;
                    case 1: case 3: return P_FIXER;
                    case 2: return P_CRATE;
                    case 4: return P_SUBTERM;
                    case 6: return P_HDOOR;
                    case 7: foreach (var e in Enemy.All) if (e.T == EType.Collector && !e.Dead) return e.transform.position; return P_BOSS;
                    case 8: return P_HTERM;
                    default: return Act2.I != null ? Act2.I.Pos : null;
                }
            }
        }
        // Главы: сюжет идёт строго по порядку, побочные истории открываются вместе с главой (Quests.OPEN).
        static readonly string[] CHAPTER = { "Глава 1. Пробуждение", "Глава 2. Долг Марте", "Глава 3. Ключ", "Глава 4. Архив" };
        public static int ChapterOf(int stage) => stage < 2 ? 0 : stage < 4 ? 1 : stage < 6 ? 2 : 3;
        public static string ChapterName(int stage, int act) => stage < 9 ? CHAPTER[ChapterOf(stage)] : act < 7 ? "Акт II. Пепел архива" : "Эпилог";
        public struct Marker { public Vector3 p; public Color c; public string name; }
        public List<Marker> Markers()
        {
            var m = new List<Marker>();
            if (Home.I != null && Home.I.IsInside) return m; // дома метки не мешают
            var o = ObjectivePos;
            if (o.HasValue) m.Add(new Marker { p = o.Value, c = new Color(1f, 0.85f, 0.25f), name = "ЗАДАНИЕ" });
            for (int i = 0; i < 3; i++) if (Gig[i] != 2 && Stage >= 2) m.Add(new Marker { p = GIG_POS[i], c = new Color(0.3f, 0.9f, 1f), name = GIG_NAME[i] }); // заказы даёт Артур — после знакомства с ним
            if (Gig[2] == 1 && vanCar != null && Cars.I.Driving != vanCar && Flat(vanCar.P, P_GIG3) > 12) m.Add(new Marker { p = vanCar.P, c = new Color(0.3f, 1f, 0.55f), name = "Фургон" }); // фургон отогнали и бросили
            if (Gig[2] == 1) m.Add(new Marker { p = P_DELIVER, c = new Color(0.3f, 1f, 0.55f), name = "Доставка" });
            if (Secret == 0 && beaconHint) m.Add(new Marker { p = P_BEACON, c = new Color(1f, 0.6f, 0.15f), name = "Маяк" }); // после осмотра запертого каркаса
            if (Stage >= 2) m.Add(new Marker { p = Exo.P_EXO, c = new Color(1f, 0.6f, 0.15f), name = "Склад «Атланта»" }); // склад «Гелиос-Арм» — после первого разговора с Артуром
            Quests.I?.Markers(m);
            if (Corp.On) Corp.I?.Markers(m); // контракты совета
            if (Race.I != null && Race.I.Target.HasValue) m.Add(new Marker { p = Race.I.Target.Value, c = new Color(1f, 0.85f, 0.25f), name = "Кольцо" });
            if (Stage >= 1 && Home.I != null && !Home.I.IsInside) m.Add(new Marker { p = Home.DOOR, c = new Color(0.4f, 1f, 0.6f), name = "Дом" });
            return m;
        }

        void SetStage(int s)
        {
            bool chapter = ChapterOf(s) != ChapterOf(Stage);
            Stage = s;
            SpawnStage();
            if (chapter)
            {
                Note(ChapterName(s, 0).ToUpperInvariant());
                string who = Quests.I != null ? Quests.I.OpensAt(s) : "";
                if (who != "") Note("Новые истории в городе: " + who + " (метки на карте)");
            }
            Note("ЗАДАНИЕ: " + Objective);
            Sfx.I.Play(Sfx.I.pickup, 0.6f, 0.6f);
            Save.Write(); // автосохранение на каждом этапе
        }
        public void AfterLoad() { if (Corp.On) Corp.I.AfterLoad(); WorldSpawns(); Quests.I?.AfterLoad(); Act2.I?.AfterLoad(); Note("ЗАДАНИЕ: " + Objective); }
        static bool AliveIn(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return true; return false; }
        // Цели заказов появляются вместе с самими заказами — после первого разговора с Артуром, а не со старта.
        bool gigsUp;
        void SpawnGigs()
        {
            if (gigsUp || Corp.On || Stage < 2) return;
            gigsUp = true;
            for (int i = 0; i < 3; i++) if (Gig[i] != 2) SpawnGig(i);
        }
        public void SpawnGig(int i)
        {
            if (i == 0) { sp.Sp(EType.Thug, 82, 152, 10); sp.Sp(EType.Thug, 98, 156, 10); sp.Sp(EType.Thug, 90, 163, 10); sp.Sp(EType.Gunner, 100, 150, 10); sp.Sp(EType.Brute, 86, 158, 10); }
            if (i == 1) { var h = sp.Sp(EType.Brute, 450, 334, 11); h.Name = "Хирург"; h.Hp = h.MaxHp = h.MaxHp * 2.4f; sp.Sp(EType.Thug, 442, 330, 11); sp.Sp(EType.Thug, 458, 330, 11); sp.Sp(EType.Gunner, 450, 326, 11); }
            if (i == 2) { sp.Sp(EType.Thug, 144, 506, 12); sp.Sp(EType.Thug, 157, 508, 12); sp.Sp(EType.Gunner, 150, 514, 12); }
        }
        void SpawnStage()
        {
            SpawnGigs();
            if (Stage == 2 && !AliveIn(1))
            {
                sp.Sp(EType.Thug, 100, 440, 1); sp.Sp(EType.Thug, 104, 458, 1); sp.Sp(EType.Thug, 84, 461, 1); sp.Sp(EType.Gunner, 100, 452, 1);
                sp.Sp(EType.Thug, 85, 441, 1); sp.Sp(EType.Brute, 86, 447.5f, 1);
            }
            if (Stage == 4 && !AliveIn(2))
            {
                sp.Sp(EType.Turret, 502, 104, 2); sp.Sp(EType.Turret, 518, 104, 2);
                sp.Sp(EType.Guard, 504, 87, 2); sp.Sp(EType.Guard, 516, 87, 2); sp.Sp(EType.Guard, 510, 76, 2);
                sp.Sp(EType.Drone, 505, 100, 2, 4); sp.Sp(EType.Drone, 516, 75, 2, 4);
            }
            if (Stage == 6 && !AliveIn(3))
            {
                sp.Sp(EType.Guard, 504, 486.5f, 3); sp.Sp(EType.Guard, 516, 486.5f, 3); sp.Sp(EType.Drone, 500, 478, 3, 4); sp.Sp(EType.Drone, 520, 478, 3, 4);
                sp.Sp(EType.Guard, 500, 496, 3); sp.Sp(EType.Guard, 520, 496, 3);
            }
            if (Stage == 7 && !AliveIn(4))
            {
                var b = sp.Sp(EType.Collector, P_BOSS.x, P_BOSS.z, 4); b.Yaw = 180;
                sp.Sp(EType.Guard, 498, 523, 4); sp.Sp(EType.Guard, 522, 523, 4);
            }
        }
        Car vanCar;
        bool beaconHint;
        // Охрана секретного склада — при старте мира.
        void WorldSpawns()
        {
            if (Secret != 2)
            {
                sp.Sp(EType.Guard, 40, 22, 20); sp.Sp(EType.Guard, 40, 36, 20); sp.Sp(EType.Guard, 35, 29, 20); sp.Sp(EType.Gunner, 45, 29, 20);
                sp.Sp(EType.Drone, 30, 45, 20, 4); sp.Sp(EType.Drone, 44, 14, 20, 4);
                var g = sp.Sp(EType.Brute, 24, 28, 20); g.Name = "Страж склада"; g.Hp = g.MaxHp = g.MaxHp * 2.6f;
            }
            foreach (var c in Cars.I.All) if (c.Van) vanCar = c;
            SpawnStage();
        }

        // ---------- Диалоги ----------
        public class Choice { public string text; public int next; public Action fx; public Func<bool> cond; public Choice(string t, int n, Action f = null, Func<bool> c = null) { text = t; next = n; fx = f; cond = c; } }
        public class Node { public string who, text; public List<Choice> ch; public Node(string w, string t, params Choice[] c) { who = w; text = t; ch = new List<Choice>(c); } }
        public List<Node> Dlg; public int DlgI; public float DlgT; public Vector3 DlgLook; public Person DlgWho;
        public bool InDialog => Dlg != null;
        public List<Choice> Visible { get { var r = new List<Choice>(); foreach (var c in Dlg[DlgI].ch) if (c.cond == null || c.cond()) r.Add(c); return r; } }
        public void Talk(List<Node> nodes, Vector3 look, Person who = null)
        {
            Dlg = nodes; DlgI = 0; DlgT = 0; DlgLook = look; DlgWho = who;
            if (who) who.Talking = true;
            Sfx.I.Play(Sfx.I.ui, 0.5f);
        }
        public void Choose(int k)
        {
            var vis = Visible;
            if (k < 0 || k >= vis.Count) return;
            if (DlgT * 60 < Dlg[DlgI].text.Length) { DlgT = 999; return; } // сначала дописать реплику
            var c = vis[k];
            Sfx.I.Play(Sfx.I.ui, 0.5f, 1.2f);
            if (c.next < 0) EndDialog(); else { DlgI = c.next; DlgT = 0; }
            c.fx?.Invoke();
        }
        void EndDialog() { if (DlgWho) DlgWho.Talking = false; Dlg = null; DlgWho = null; }

        // ---------- Магазины ----------
        public class Item { public string name, desc; public int price, rep; public Func<bool> owned; public Action buy; }
        public string ShopTitle; public List<Item> Shop; public int ShopSel, PadSel;
        public bool InShop => Shop != null;
        public void OpenShop(int who)
        {
            Shop = new List<Item>(); ShopSel = 0;
            if (who == 0 || who == 3) // 0 — клиника Марты, 3 — лаборатория Вейс («Корпорат»)
            {
                ShopTitle = "КЛИНИКА МАРТЫ — ИМПЛАНТЫ";
                ShopTitle = who == 3 ? "ЛАБОРАТОРИЯ ДОКТОРА ВЕЙС — ИМПЛАНТЫ" : ShopTitle;
                for (int i = 0; i < CW_NAME.Length; i++) { int k = i; Shop.Add(new Item { name = CW_NAME[k], desc = CW_DESC[k], price = CW_PRICE[k], owned = () => Cw[k], buy = () => { Cw[k] = true; Recalc(); } }); }
                Shop.Add(new Item { name = "Стимулятор", desc = "Восстанавливает половину здоровья (X)", price = 80, buy = () => pl.Stims++ });
            }
            else if (who == 2)
            {
                int w = pl.Weapon;
                if (!pl.Has[w] || pl.Holstered) { Shop = null; Note("Калибр: «Возьми в руки ствол — его и доработаю»"); return; }
                ShopTitle = "МАСТЕРСКАЯ — " + Player.WD[w].name;
                if (w < Player.KATANA)
                    for (int m = 0; m < 4; m++) { int b = 1 << m, mm = m; Shop.Add(new Item { name = Player.MOD_NAME[mm], desc = Player.MOD_DESC[mm], price = Player.MOD_PRICE[mm] + 100 * w, rep = mm == 3 ? 2 : 0, owned = () => (pl.Mods[w] & b) != 0, buy = () => { pl.Mods[w] |= b; pl.ApplyMods(); } }); }
                // внешний вид: окраска металла и брелок на цепочке (заменяют текущие)
                for (int k = 0; k < Player.PAINT_NAME.Length; k++) { int kk = k; Shop.Add(new Item { name = Player.PAINT_NAME[kk], desc = kk == 0 ? "Вернуть заводской воронёный металл" : "Перекрасить металлические детали", price = kk == 0 ? 0 : 300, owned = () => pl.Paint[w] == kk, buy = () => { pl.Paint[w] = kk; pl.ApplyLooks(); } }); }
                for (int k = 0; k < Player.CHARM_NAME.Length; k++) { int kk = k; Shop.Add(new Item { name = Player.CHARM_NAME[kk], desc = kk == 0 ? "Снять брелок" : "Висит на цепочке и качается при каждом движении", price = kk == 0 ? 0 : 150, owned = () => pl.Charm[w] == kk, buy = () => { pl.Charm[w] = kk; pl.ApplyLooks(); } }); }
            }
            else
            {
                ShopTitle = "КАЛИБР — ОРУЖИЕ";
                for (int i = 1; i < 4; i++) { int k = i; var w = Player.WD[k]; Shop.Add(new Item { name = w.name, desc = "Урон " + (int)w.dmg + (w.pellets > 1 ? "×8" : "") + ", магазин " + w.mag, price = WEAPON_PRICE[k], rep = WEAPON_REP[k], owned = () => pl.Has[k], buy = () => { pl.Has[k] = true; pl.Reserve[k] += w.mag * 2; pl.Mag[k] = w.mag; pl.Switch(k); } }); }
                Shop.Add(new Item { name = Player.WD[4].name, desc = "Урон 55, вдвое против не ждущих удара; ПКМ — блок пуль спереди", price = 1200, owned = () => pl.Has[4], buy = () => { pl.Has[4] = true; pl.Switch(4); } });
                Shop.Add(new Item { name = "Граната", desc = "Взрыв по площади через 1,7 с (G)", price = 120, buy = () => pl.Nades++ });
                for (int i = 0; i < 4; i++) { int k = i; var w = Player.WD[k]; Shop.Add(new Item { name = "Патроны: " + w.name, desc = "+" + w.mag * 2 + " патронов", price = AMMO_PRICE[k], buy = () => pl.Reserve[k] += w.mag * 2 }); }
            }
        }
        public void Buy(int i)
        {
            if (i < 0 || i >= Shop.Count) return;
            var it = Shop[i];
            if (it.owned != null && it.owned()) { Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            if (Rep < it.rep) { Note("Нужна репутация " + it.rep); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            if (Money < it.price) { Note("Не хватает денег"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            Money -= it.price; it.buy(); Sfx.I.Play(Sfx.I.pickup, 0.6f);
            Note("Куплено: " + it.name);
        }
        public void CloseShop() { Shop = null; }

        // ---------- Разговоры сюжета ----------
        void TalkDoc()
        {
            var look = P_DOC + Vector3.up * 1.7f; var who = People.I.Marta;
            if (Stage == 0)
                Talk(new List<Node> {
                    new Node("Марта", "Не дёргайся. Швы свежие. Трое суток без сознания — для того, у кого выдрали память, это ещё быстро.", new Choice("Где я?", 1), new Choice("Что со мной сделали?", 2)),
                    new Node("Марта", "Нижний ярус Меридиана. Моя клиника, без вывески и без лицензии. Я Марта, для своих — Зуб. Тебя притащили курьеры: разъём вывернут наизнанку, пульс как у утопленника.", new Choice("Что со мной сделали?", 2)),
                    new Node("Марта", "«Гелиос Кредит» взыскал залог. У тебя был кредит под залог памяти. Платёж просрочен — залог изъят. Имя, лицо в зеркале, все, кого ты знал. Остался только остаточный сигнал. Эхо. Так и буду тебя звать.", new Choice("Я хочу её вернуть.", 3), new Choice("Сколько с меня за операцию?", 3)),
                    new Node("Марта", "Все хотят. Архив «Гелиоса» — башня на юго-востоке, в одиночку туда не входят. А сначала расплатись со мной: две тысячи за операцию. Денег у тебя нет, так что отработаешь.", new Choice("Как?", 4)),
                    new Node("Марта", "Через дорогу на восток бар «Последний такт». Там сидит фиксер, Артур. Скажешь — от Зуба. И возьми «Осу» со стола: в этом городе безоружных хоронят в кредит.",
                        new Choice("[Взять пистолет] Спасибо, Марта.", -1, () => { pl.Has[0] = true; pl.Switch(0); pl.ShowGun(); SetStage(1); Note("Получено: Пистолет «Оса»"); })),
                }, look, who);
            else if (Stage == 5)
                Talk(new List<Node> {
                    new Node("Марта", "Покажи разъём… Да, ключ на месте. И кое-что ещё: вместе с ключом к тебе просочился фрагмент. Ты что-то видел?", new Choice("Крышу. Дождь. Кто-то держал меня за руку.", 1), new Choice("Ничего. Шум.", 1)),
                    new Node("Марта", "Это остаточный сигнал. Память тянется обратно к носителю. Я ставлю тебе декодер — терминал архива тебя пропустит. Но там Коллектор. Главный взыскатель «Гелиоса». Он не человек уже лет двадцать.", new Choice("Как его убить?", 2), new Choice("Пора заканчивать.", 3)),
                    new Node("Марта", "Броня у него тяжёлая, но голова — голова. Когда уходит в рывок — уходи вбок. И загляни в мой каталог: за контейнер мы в расчёте, а за ключ архива я ещё и доплачу.", new Choice("Пора заканчивать.", 3)),
                    new Node("Марта", "Тогда иди. И, Эхо… когда доберёшься до терминала — подумай, что именно ты хочешь вернуть.",
                        new Choice("[Уйти]", -1, () => { Money += 1000; pl.Stims += 2; Rep++; XpGain(200); Note("Получено: 1000 кр, 2 стимулятора"); SetStage(6); })),
                }, look, who);
            else
                Talk(new List<Node> {
                    new Node("Марта", Stage >= 9 ? "Смотри-ка, живой. Город до сих пор гудит. Чем помочь?" : "Чем помочь, Эхо?",
                        new Choice("Покажи импланты.", -1, () => OpenShop(0)),
                        new Choice("Подлатай меня. (50 кр)", 1, () => { if (Money >= 50 && pl.Hp < pl.MaxHp) { Money -= 50; pl.Hp = pl.MaxHp; Sfx.I.Play(Sfx.I.pickup, 0.6f); } }),
                        new Choice("Пока.", -1)),
                    new Node("Марта", "Готово. Постарайся хотя бы до вечера не ловить пули.", new Choice("Покажи импланты.", -1, () => OpenShop(0)), new Choice("Пока.", -1)),
                }, look, who);
        }
        void TalkFixer()
        {
            var look = P_FIXER + Vector3.up * 1.8f; var who = People.I.Barge;
            if (Stage < 1)
                Talk(new List<Node> { new Node("Артур", "Эхо?.. Ты же еле стоишь. Вернись к Марте, она через дорогу. Пусть сначала скажет, что ты жилец, — тогда поговорим.", new Choice("[Уйти]", -1)) }, look, who);
            else if (Stage == 1)
                Talk(new List<Node> {
                    new Node("Артур", "Эхо?.. Живой. Марта передала, что тебя притащили, — я не поверил. Ты меня не узнаёшь, да? Артур. Двенадцать лет мы вдвоём держали этот ярус.", new Choice("Прости. Я не помню.", 1), new Choice("[ИНТЕЛЛЕКТ 4] Ты знал, что со мной сделают?", 1, () => XpGain(40), () => Attr[3] >= 4)),
                    new Node("Артур", "Через меня проходят списки взысканий «Гелиоса». Твоё имя там было. Я видел, как его вычеркнули, и ничего не сделал. Больше так не будет. Но сперва — Марта.", new Choice("Что нужно сделать?", 2)),
                    new Node("Артур", "Банда «Ржавые» увела у Марты контейнер с имплантами. Склад на юго-западе, у городской стены. Забери его — и твой долг Марте закрыт. Как — решай сам: ты всегда был тише меня. И ещё: склад «Гелиос-Арм» в северо-западном углу. Отмечу тебе на карте. Там спит то, что нам с тобой ещё пригодится.", new Choice("Тихо — это как?", 3), new Choice("Берусь.", -1, () => SetStage(2))),
                    new Node("Артур", "Присядь (Ctrl) — тебя хуже видно. Зайди со спины и жми F. Когда-то ты сам меня этому учил. Память забрали, а рефлексы остались.", new Choice("Берусь.", -1, () => SetStage(2))),
                }, look, who);
            else if (Stage == 3)
                Talk(new List<Node> {
                    new Node("Артур", "Контейнер у меня, Марта довольна. Держи долю. И вот — ПП «Шквал». Твой. Ты оставил его у меня в ту ночь, когда пошёл в «Гелиос» за кредитом.", new Choice("Теперь расскажи про «Гелиос».", 1)),
                    new Node("Артур", "Твоя память не стёрта. Залог хранят в архиве семь лет — вдруг должник найдёт деньги. Но архив закрыт ключом, а ключ каждую ночь уходит через ретранслятор на северо-восточной подстанции.", new Choice("Значит, мне нужен ретранслятор.", 3), new Choice("Зачем тебе мне помогать?", 2)),
                    new Node("Артур", "Ты мой друг, даже если не помнишь. И в том архиве не только твой залог. Там полгорода. Мой сын тоже. Ник смотрит на меня как на чужого, Эхо.", new Choice("Где подстанция?", 3)),
                    new Node("Артур", "Северо-восток. Турели, дроны, охрана. Взломай терминал: ключ запишется на твою деку. Потом иди к Марте.",
                        new Choice("Выдвигаюсь.", -1, () => {
                            Money += 800; pl.Has[1] = true; pl.Reserve[1] += 60; Rep++; XpGain(200);
                            Note("Получено: 800 кр, ПП «Шквал»");
                            CutReveal(() => SetStage(4));
                        })),
                }, look, who);
            else
            {
                string gl = "";
                for (int i = 0; i < 3; i++) gl += GIG_NAME[i] + (Gig[i] == 2 ? " — выполнено. " : " — " + GIG_DESC[i] + " Плата " + GIG_PAY[i] + " кр. ");
                Talk(new List<Node> {
                    new Node("Артур", Stage >= 9 ? "Эхо. После той ночи с тебя в этом баре денег не берут. Но работа всё ещё есть." : "Работа есть всегда. Вопрос — доживёшь ли до оплаты.",
                        new Choice("Какие заказы в городе?", 1), new Choice("Слухи есть?", 2), new Choice("Что слышно после архива?", -1, () => Act2.I.Talk(), () => Act2.I != null && Act2.I.HasTalk), new Choice("Пока.", -1)),
                    new Node("Артур", gl + "Все точки отмечены у тебя на экране.", new Choice("Понятно.", -1)),
                    new Node("Артур", Exo.I.Owned ? "Слухи теперь про тебя. Говорят, по ярусу ходит трёхметровая железная тень. Не знаешь, кто бы это мог быть?"
                        : "Один есть. За рынком, с южной стороны, по ночам мигает старый армейский маяк. Никто не знает, кому он шлёт сигнал. Умные обходят стороной.", new Choice("Понятно.", -1)),
                }, look, who);
            }
        }
        void TalkVendor()
        {
            if (Stage < 1) { Talk(new List<Node> { new Node("Калибр", "Больничная рубаха и пустые руки. Приходи, когда Марта тебя выпишет.", new Choice("[Уйти]", -1)) }, P_VENDOR + Vector3.up * 1.7f, People.I.Caliber); return; }
            Talk(new List<Node> {
                new Node("Калибр", "Калибр. Продаю аргументы. Чем выше твоя репутация на улицах, тем весомее аргументы.", new Choice("Покажи товар.", -1, () => OpenShop(1)), new Choice("Доработай ствол, что у меня в руках.", -1, () => OpenShop(2)), new Choice("Пока.", -1)),
            }, P_VENDOR + Vector3.up * 1.7f, People.I.Caliber);
        }
        void FinalChoice()
        {
            Talk(new List<Node> {
                new Node("АРХИВ", "ДЕКОДЕР ПРИНЯТ. ЗАЛОГ № 7731: ПАМЯТЬ, ПОЛНАЯ. СТАТУС: ИЗЪЯТ. КАНАЛ ВЫДАЧИ: ОДИН. ВЫБЕРИТЕ ОПЕРАЦИЮ.",
                    new Choice("Вернуть свой залог.", -1, () => CutEnding(0)),
                    new Choice("Стереть реестр долгов и вернуть память всему городу. Свою — потерять навсегда.", -1, () => CutEnding(1)),
                    new Choice("[ИНТЕЛЛЕКТ 6] Расщепить канал: вернуть всё всем.", -1, () => CutEnding(2), () => Attr[3] >= 6)),
            }, P_HTERM + new Vector3(0, 1.2f, 1));
        }
        void TalkBeacon()
        {
            Talk(new List<Node> {
                new Node("МАЯК", "…ПРОЕКТ «АТЛАНТ». ЕДИНИЦА 04. БОЕВОЙ ЭКЗОКАРКАС. КОНСЕРВАЦИЯ: СКЛАД «ГЕЛИОС-АРМ», СЕВЕРО-ЗАПАДНЫЙ УГОЛ ЯРУСА. ОХРАНА АКТИВНА…", new Choice("[Слушать дальше]", 1)),
                new Node("МАЯК", "…ПИЛОТ СПИСАН ПО ДОЛГАМ. ПРОТОКОЛ ПРИВЯЗКИ СВОБОДЕН. ЕСЛИ ТЫ ЭТО СЛЫШИШЬ — ЗАБЕРИ ЕГО РАНЬШЕ, ЧЕМ ОНИ ВСПОМНЯТ, ЧТО ОН У НИХ ЕСТЬ.",
                    new Choice("[Записать координаты]", -1, () => { Secret = 1; Note("СЕКРЕТНОЕ ЗАДАНИЕ: найди экзокаркас «Атлант» на складе в северо-западном углу города"); Sfx.I.Play(Sfx.I.hack, 0.7f, 0.7f); })),
            }, P_BEACON + new Vector3(0, 1.2f, -1));
        }

        // ---------- Катсцены ----------
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        public void CutIntro(Action done)
        {
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(5.5f, "", "Меридиан. Город, построенный в долг."),
                new Cut.Shot(8, V(300, 150, -60), V(300, 40, 300), V(300, 105, 80), V(300, 30, 330), "", "Здесь в кредит берут всё: жильё, воздух, новые глаза. А когда платить нечем — закладывают себя.", Cut.FX_FADEIN),
                new Cut.Shot(7, V(232, 7, 300), V(330, 9, 300), V(285, 3.5f, 300), V(360, 12, 300), "", "«Гелиос Кредит» принимает в залог самое надёжное. Память."),
                new Cut.Shot(7, V(430, 25, 430), V(510, 80, 510), V(452, 70, 452), V(510, 120, 510), "", "Просрочил платёж — залог изымают. Быстро. Без наркоза."),
                Cut.Shot.Black(6, "ГЕЛИОС КРЕДИТ", "ВЗЫСКАНИЕ № 7731. ЗАЛОГ: ПАМЯТЬ, ПОЛНАЯ. СТАТУС: ИЗЪЯТ. ДОЛЖНИК БОЛЕЕ НЕ ЯВЛЯЕТСЯ ДЕРЖАТЕЛЕМ СВОЕГО ИМЕНИ.", Cut.FX_GLITCH),
                Cut.Shot.Black(5.5f, "", "ОСТАТОЧНЫЙ СИГНАЛ", Cut.FX_TITLE),
                new Cut.Shot(7, V(264, 1.1f, 263.5f), V(264.3f, 4.4f, 263.6f), V(264, 1.15f, 263.5f), V(267, 1.75f, 263), "Марта", "Дыши. Медленно. Ты в безопасности. Ну… почти.", Cut.FX_FADEIN),
            }, done);
        }
        void CutReveal(Action done)
        {
            Cut.I.Play(new List<Cut.Shot> {
                new Cut.Shot(8, V(330, 3, 284), V(510, 90, 510), V(330, 46, 284), V(510, 110, 510), "Артур", "Вон она. Башня «Гелиоса». Сто шестьдесят метров чужих воспоминаний — и твои где-то на сорок третьем этаже.", Cut.FX_FADEIN),
                new Cut.Shot(7, V(476, 26, 134), V(510, 2, 90), V(498, 16, 122), V(510, 2, 88), "Артур", "А это ретранслятор. Турели, дроны, охрана. Тихо войти не выйдет — но ты попробуй."),
            }, done);
        }
        void CutMemory(Action done)
        {
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(6, "ФРАГМЕНТ ПАМЯТИ", "…крыша. Дождь. Чья-то тёплая ладонь в твоей. «Обещай, что это не продашь. Что угодно, только не это»…", Cut.FX_GLITCH),
                Cut.Shot.Black(4.5f, "ДЕКА", "ФРАГМЕНТ ПОВРЕЖДЁН. КЛЮЧ АРХИВА ЗАПИСАН. ВНИМАНИЕ: ВТОРЖЕНИЕ ОБНАРУЖЕНО.", Cut.FX_GLITCH),
            }, done);
        }
        void CutBoss(Action done)
        {
            Cut.I.Play(new List<Cut.Shot> {
                new Cut.Shot(6, V(510, 1.8f, 493), V(510, 3, 518), V(510, 2.4f, 507), V(510, 3.2f, 518), "Коллектор", "Должник семь-семь-три-один. Вы явились лично. Это упрощает взыскание.", Cut.FX_FADEIN),
                new Cut.Shot(6, V(506.5f, 3.4f, 512.5f), V(510, 2.6f, 518), V(508, 2.2f, 514), V(510, 2.9f, 518), "Коллектор", "У вас не осталось ничего, кроме тела. Что ж. Тело тоже подлежит описи."),
            }, done);
        }
        void CutEnding(int e)
        {
            string[] l1 = { "ЗАЛОГ № 7731 ВОЗВРАЩЁН ДЕРЖАТЕЛЮ. КАНАЛ ЗАКРЫТ.", "РЕЕСТР ДОЛГОВ СТЁРТ. ЗАЛОГОВ ВОЗВРАЩЕНО: 2 114 608. КАНАЛ ВЫГОРЕЛ.", "КАНАЛ РАСЩЕПЛЁН. ОШИБКА. ОШИБКА. ВСЕ ЗАЛОГИ ВОЗВРАЩЕНЫ. ВСЕ." };
            string[] l2 = { "Память вернулась вся сразу — как вода в пробитый трюм. Имя. Крыша. Дождь. Ладонь.",
                            "В эту ночь полгорода проснулось и вспомнило себя. Сын Артура впервые за пять лет сказал ему «папа».",
                            "Хватило ума обмануть машину, придуманную, чтобы обманывать людей. Память вернулась всем. И тебе." };
            string[] l3 = { "Город внизу остался прежним: должники, проценты, башня. Но теперь ты помнишь, зачем сюда шёл. И кого здесь оставил.",
                            "Твой залог сгорел вместе с каналом. Ты так и останешься Эхом — сигналом без источника. Но этот сигнал теперь слышит весь Меридиан.",
                            "Башня «Гелиоса» погасла к утру. Говорят, впервые за сорок лет над Меридианом было видно звёзды." };
            string[] l4 = { "КОНЦОВКА: «СВОЁ»", "КОНЦОВКА: «ЧУЖОЕ»", "КОНЦОВКА: «ОСТАТОЧНЫЙ СИГНАЛ»" };
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(6, "АРХИВ", l1[e], Cut.FX_GLITCH),
                new Cut.Shot(9, V(505, 168, 505), V(300, 20, 300), V(470, 175, 470), V(300, 30, 300), "", l2[e], Cut.FX_FADEIN),
                new Cut.Shot(9, V(300, 3, 284), V(300, 12, 400), V(300, 22, 250), V(300, 30, 400), "", l3[e]),
                Cut.Shot.Black(5.5f, "", l4[e]),
                Cut.Shot.Black(4, "", "ОСТАТОЧНЫЙ СИГНАЛ", Cut.FX_TITLE),
                Cut.Shot.Black(5, "В РОЛЯХ", "Эхо — ты · Марта «Зуб» · Артур · Калибр · Коллектор · Молох · и два миллиона должников Меридиана"),
                Cut.Shot.Black(4, "", "Город твой. Свободная игра."),
            }, () => { Stage = 9; Ending = e; XpGain(500); Rep += 2; Note("ЗАДАНИЕ: " + Objective); Save.Write(); });
        }
        void TakeExo()
        {
            Cut.I.Play(new List<Cut.Shot> {
                new Cut.Shot(7, V(27.5f, 6.8f, 22.5f), V(17.4f, 2.0f, 28), V(26, 7.1f, 34), V(17.4f, 2.2f, 28), "ДЕКА", "ОБНАРУЖЕН БОЕВОЙ ЭКЗОКАРКАС «АТЛАНТ», ЕДИНИЦА 04. ВЛАДЕЛЕЦ: СПИСАН. ПРОТОКОЛ ПРИВЯЗКИ: СВОБОДЕН.", Cut.FX_FADEIN),
                new Cut.Shot(6, V(23.5f, 3.2f, 30.5f), V(17.0f, 3.2f, 28), V(21.2f, 3.6f, 29), V(17.0f, 3.3f, 28), "", "Четыре метра стали, сорок лет на консервации. Пустое кресло пилота между двумя кулаками размером с дверь."),
                Cut.Shot.Black(6, "НЕЙРОСОПРЯЖЕНИЕ", "34%… 71%… 100%. ПОЗВОНОЧНИК ПРИНЯЛ ЧУЖОЕ ЖЕЛЕЗО КАК СВОЁ. ВЕС ТЕЛА: 412 КГ. СТРАХ: НЕ ОБНАРУЖЕН.", Cut.FX_GLITCH),
                Cut.Shot.Black(5, "", "ПОЛУЧЕНО: ЭКЗОКАРКАС «АТЛАНТ»"),
            }, () => {
                Secret = 2; Rep++; XpGain(400);
                Exo.I.GiveFromCradle();
                Note("СЕКРЕТНОЕ ЗАДАНИЕ ВЫПОЛНЕНО: экзокаркас «Атлант» твой. V — надеть или снять");
                Save.Write();
            });
        }

        // ---------- Подсказка «F — …» ----------
        public string Prompt; Action promptAct;
        public void TestPrompt() { promptAct?.Invoke(); }
        void ComputePrompt()
        {
            Prompt = null; promptAct = null;
            var p = pl.transform.position;
            if (Cars.I.Driving != null || pl.Dead || Cut.Playing || InDialog || InShop) return;
            if (Corp.On) { Corp.I.Prompt(p, out var cp, out var ca); Prompt = cp; promptAct = ca; return; } // Молох говорит только по делу
            var n = People.I.NearNpc(p);
            if (n != null)
            {
                Prompt = "F — говорить: " + n.Name;
                int side = Quests.I != null ? Array.IndexOf(Quests.I.Npc, n) : -1;
                promptAct = side >= 0 ? () => Quests.I.Talk(side) : n == People.I.Marta ? TalkDoc : n == People.I.Barge ? (Action)TalkFixer : TalkVendor;
                return;
            }
            if (Quests.I != null && Quests.I.Prompt(p, out var qp, out var qa)) { Prompt = qp; promptAct = qa; return; }
            if (Home.I != null && Home.I.Prompt(p, out var hp, out var ha)) { Prompt = hp; promptAct = ha; return; }
            if (Stage == 2 && Flat(p, P_CRATE) < 3.2f) { Prompt = "F — забрать контейнер с имплантами"; promptAct = () => { XpGain(150); SetStage(3); }; return; }
            if (Stage == 4 && Flat(p, P_SUBTERM) < 3.2f)
            {
                Prompt = "F — взломать ретранслятор";
                promptAct = () => { Sfx.I.Play(Sfx.I.hack, 0.8f); CutMemory(() => { XpGain(250); var a = sp.Sp(EType.Drone, 500, 96, 2, 4); a.Alert(p); var b = sp.Sp(EType.Drone, 520, 96, 2, 4); b.Alert(p); Sfx.I.Play(Sfx.I.alarm, 0.6f); SetStage(5); }); };
                return;
            }
            if (Secret == 0 && Stage >= 2 && Flat(p, P_BEACON) < 2.8f) { Prompt = "F — странный сигнал"; promptAct = TalkBeacon; return; }
            if (Secret == 1 && Stage >= 2 && Flat(p, Exo.P_EXO) < 3.8f) { Prompt = "F — подключиться к экзокаркасу"; promptAct = TakeExo; return; }
            if (Secret == 0 && Flat(p, Exo.P_EXO) < 3.8f) // без протокола привязки с маяка каркас не отзывается
            {
                Prompt = "F — осмотреть экзокаркас";
                promptAct = () => { Sfx.I.Play(Sfx.I.deny, 0.5f); beaconHint = Stage >= 2; Note("Каркас заблокирован: нужен протокол привязки. " + (Stage >= 2 ? "Ищи источник сигнала — старый армейский маяк за рынком, с южной стороны" : Stage == 1 ? "Сначала найди Артура" : "Сначала поговори с Мартой")); };
                return;
            }
            if (Stage == 8 && Flat(p, P_HTERM) < 3.5f) { Prompt = "F — подключиться к архиву"; promptAct = FinalChoice; return; }
            // тихое устранение со спины
            if (Exo.I == null || !Exo.I.Worn)
                foreach (var e in Enemy.All)
                {
                    if (e.Dead || e.D.mech || e.IsMolokh || e.T == EType.Collector || e.T == EType.Madman || e.T == EType.Elite || e.State == 2 || (e.State == 1 && !Perk[7]) || Flat(e.transform.position, p) > 2.4f) continue;
                    var to = (p - e.transform.position).WithY(0).normalized;
                    if (Vector3.Dot(to, Quaternion.Euler(0, e.Yaw, 0) * Vector3.forward) < -0.15f)
                    {
                        var t = e;
                        Prompt = "F — нейтрализовать";
                        promptAct = () => { t.Damage(99999, false, t.Center, (t.transform.position - pl.transform.position).normalized); Note("Тихо устранён"); XpGain(Perk[7] ? 30 : 15); if (Perk[8]) pl.GhostT = 3; Sfx.I.Play(Sfx.I.hurt, 0.4f, 1.4f); };
                        return;
                    }
                }
        }
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public void CivKilled()
        {
            if (Corp.On) { Note("Сопутствующий ущерб"); return; } // Молох и есть «Гелиос»: розыска и штрафа к репутации нет
            Rep = Mathf.Max(0, Rep - 1); Note("Убит прохожий. Репутация −1"); Wanted.I?.Add();
        }
        public void EnemyKilled(Enemy e)
        {
            if (!e.KilledByPlayer) return; // убит в перестрелке банд — не наша заслуга
            Kills++;
            if (Cw[7]) pl.Hp = Mathf.Min(pl.MaxHp, pl.Hp + 10); // «Вампир»
            int parts = e.IsMolokh ? 5 : e.T == EType.Collector ? 3 : e.T == EType.Madman ? 2 : e.T == EType.Elite || e.T == EType.Interceptor ? 1 : 0;
            if (parts > 0 && Exo.I != null) { Exo.I.Parts += parts; Note("+" + parts + " детали для «Атланта» (всего " + Exo.I.Parts + ")"); }
            if (e.IsMolokh) { Money += 3000; Rep += 2; XpGain(700); return; }
            if (e.T == EType.Cop) return;
            int xp = e.T == EType.Madman ? 300 : e.T == EType.Elite ? 150 : e.T == EType.Collector ? 600 : e.T == EType.Brute ? 55 : e.T == EType.Guard ? 45 : e.D.mech ? 35 : 30;
            XpGain(xp);
            int cash = (int)(Random.Range(20, 60) * (1 + 0.1f * Attr[2]) * (e.T == EType.Collector ? 20 : 1));
            Money += cash;
            Hud.I.Cash(cash);
        }
        void GigDone(int i)
        {
            Gig[i] = 2; Money += GIG_PAY[i]; Rep++; XpGain(150);
            Note("ЗАКАЗ ВЫПОЛНЕН: " + GIG_NAME[i] + " (+" + GIG_PAY[i] + " кр, репутация +1)");
            Sfx.I.Play(Sfx.I.pickup, 0.8f, 0.6f);
            Save.Write();
        }

        void Update()
        {
            if (pl == null || Menu.Blocking) return;
            var kb = Keyboard.current;
            // диалог: 1–4 или клик по ответу
            if (InDialog)
            {
                DlgT += Time.unscaledDeltaTime;
                // голос: слог каждые ~0,11 с, пока печатается реплика
                voiceT -= Time.unscaledDeltaTime;
                if (SpeakingNow && voiceT <= 0) { voiceT = Random.Range(0.09f, 0.14f); Sfx.I.Speak(Dlg[DlgI].who); }
                if (kb != null)
                {
                    for (int k = 0; k < 4; k++) if (kb[(Key)((int)Key.Digit1 + k)].wasPressedThisFrame) Choose(k);
                    // геймпад: крестовина — выбор ответа, A — ответить (или дочитать реплику)
                    var gp = Gamepad.current;
                    if (gp != null && Visible.Count > 0)
                    {
                        if (gp.dpad.up.wasPressedThisFrame) PadSel = (PadSel + Visible.Count - 1) % Visible.Count;
                        if (gp.dpad.down.wasPressedThisFrame) PadSel = (PadSel + 1) % Visible.Count;
                        PadSel = Mathf.Clamp(PadSel, 0, Visible.Count - 1);
                        if (gp.buttonSouth.wasPressedThisFrame) { if (DlgT * 60 < Dlg[DlgI].text.Length) DlgT = 999; else { int c = PadSel; PadSel = 0; Choose(c); } }
                    }
                    if ((kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) && DlgT * 60 < Dlg[DlgI].text.Length) DlgT = 999;
                }
                return;
            }
            if (InShop)
            {
                if (kb != null)
                {
                    if (kb.escapeKey.wasPressedThisFrame || Keys.Down(Act.Use)) CloseShop();
                    else
                    {
                        float whl = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0; var gpd = Gamepad.current;
                        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || whl > 0 || (gpd != null && gpd.dpad.up.wasPressedThisFrame)) ShopSel = (ShopSel + Shop.Count - 1) % Shop.Count;
                        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || whl < 0 || (gpd != null && gpd.dpad.down.wasPressedThisFrame)) ShopSel = (ShopSel + 1) % Shop.Count;
                        if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || (gpd != null && gpd.buttonSouth.wasPressedThisFrame)) Buy(ShopSel);
                        if (gpd != null && gpd.buttonEast.wasPressedThisFrame) CloseShop();
                    }
                }
                return;
            }
            ComputePrompt();
            if (Prompt != null && pl.Locked && kb != null && Keys.Down(Act.Use)) { pl.Reach(); var a = promptAct; a?.Invoke(); return; }
            // атрибуты: P — открыть, 1–5 — вложить очко
            if (kb != null && Keys.Down(Act.Perks)) CharOpen = !CharOpen;
            if (CharOpen && kb != null)
                for (int k = 0; k < 5; k++)
                    if (kb[(Key)((int)Key.Digit1 + k)].wasPressedThisFrame && AttrPts > 0 && Attr[k] < 10) { Attr[k]++; AttrPts--; Recalc(); Sfx.I.Play(Sfx.I.ui, 0.6f, 1.2f); }
            if (CharOpen && kb != null)
                for (int br = 0; br < 4; br++)
                    if (kb[(Key)((int)Key.Digit6 + br)].wasPressedThisFrame) { int k = br * 3; while (k < br * 3 + 2 && Perk[k]) k++; BuyPerk(k); }
            if (Cut.Playing) return;

            var pp = pl.transform.position;
            if (Stage == 6 && Cars.I.Driving == null && pp.x > 491 && pp.x < 529 && pp.z > 491.5f && pp.z < 529)
            {
                Stage = 7; SpawnStage();
                CutBoss(() => SetStage(7));
                return;
            }
            if (Stage == 7 && !AliveCollector()) { Note("Коллектор уничтожен"); SetStage(8); }
            for (int i = 0; i < 3; i++)
            {
                if (Gig[i] == 2) continue;
                if (Gig[i] == 0 && Stage >= 2 && Flat(pp, GIG_POS[i]) < 48) { Gig[i] = 1; Note("ЗАКАЗ: " + GIG_NAME[i] + ". " + GIG_DESC[i]); Sfx.I.Play(Sfx.I.ui, 0.6f); }
                if (i == 0 && Gig[0] == 1 && !AliveIn(10)) GigDone(0);
                if (i == 1 && Gig[1] == 1) { bool alive = false; foreach (var e in Enemy.All) if (e.Group == 11 && e.T == EType.Brute && !e.Dead) alive = true; if (!alive) GigDone(1); }
                if (i == 2 && Gig[2] == 1 && vanCar != null && Cars.I.Driving == vanCar && Flat(vanCar.P, P_DELIVER) < 9 && vanCar.P.y < 1) { pl.ExitCar(); GigDone(2); }
            }
        }
        public bool CharOpen;
        float voiceT;
        public bool SpeakingNow => InDialog && DlgT * 60 < Dlg[DlgI].text.Length;
        // Для тестовых снимков.
        public void TestTalk(int who) { switch (who) { case 0: TalkDoc(); break; case 1: TalkFixer(); break; case 2: TalkVendor(); break; case 3: TalkBeacon(); break; default: FinalChoice(); break; } }
        public void TestShop(int w) => OpenShop(w);
        public void TestStage(int s) { Stage = s; SpawnStage(); }
        public void TestEnding(int e) => CutEnding(e);
        static bool AliveCollector() { foreach (var e in Enemy.All) if (e.T == EType.Collector && !e.Dead) return true; return false; }
    }
}
