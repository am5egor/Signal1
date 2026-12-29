using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Signal
{
    // Режим «Корпорат»: игрок — Молох, взыскатель «Гелиос Кредит». Начало — катсцена сборки в лаборатории
    // «Гелиос-Арм»: манипулятор опускает голову на корпус, доктор Вейс ведёт протокол. Задания выдаёт Вейс:
    // калибровка → долг «Ржавых» → поиск должника 7731 (клиника, бар) → перехват Эхо у ретранслятора → финал.
    // Игрок всё время в корпусе «Молох» (каркас нельзя снять или сменить), задания — отдельный счётчик Stage.
    public class Corp : MonoBehaviour
    {
        public static Corp I;
        public static bool On;                        // выбран режим «Корпорат»
        public int Stage;                             // 0 калибровка … 8 свободная игра
        public static readonly Vector3 LAB = Exo.P_EXO;                          // ложемент сборки
        public static readonly Vector3 P_WEISS = new Vector3(22.5f, 0, 25.5f);   // место доктора Вейс
        public static readonly Vector3 SPAWN = new Vector3(25.5f, 0.2f, 31f);    // здесь Молох встаёт после сборки и после гибели
        const int G_DRONES = 30, G_ECHO = 31;
        static readonly Vector3 P_RELAY = new Vector3(510, 0, 92);
        public static readonly Vector3 P_LISA = new Vector3(298.5f, 0, 262);     // информатор «Гелиоса» на улице нижнего города
        public static readonly Vector3 P_CLINIC = new Vector3(270, 0, 276.5f);   // у входа в клинику: Молох в проём не пролезет, терминал взламывает с порога
        Spawner sp; Person weiss, lisa;
        bool armed;                                   // враги текущего задания уже на месте

        public void Setup(Spawner s) { I = this; sp = s; }

        static bool Alive(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return true; return false; }
        static int Count(int g) { int c = 0; foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) c++; return c; }
        static Vector3? First(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return e.transform.position; return null; }

        // ---------- задание и метка ----------
        public string Objective
        {
            get
            {
                switch (Stage)
                {
                    case 0: return "Калибровка: сбей учебные дроны (осталось " + Count(G_DRONES) + ")";
                    case 1: case 3: return "Доложи доктору Вейс";
                    case 2: return "Взыскание: зачисти логово «Ржавых»";
                    case 4: return "Встреться с информатором Лисой в нижнем городе";
                    case 5: return "Обыщи брошенную подпольную клинику";
                    case 6: return "Перехвати должника 7731 у ретранслятора";
                    case 7: return "Вернись к доктору Вейс";
                    default: return "Свободная игра: Меридиан платит по счетам";
                }
            }
        }
        public Vector3? Pos
        {
            get
            {
                switch (Stage)
                {
                    case 0: return First(G_DRONES) ?? LAB;
                    case 1: case 3: case 7: return P_WEISS;
                    case 2: return Story.P_GIG1;
                    case 4: return P_LISA;
                    case 5: return P_CLINIC;
                    case 6: return First(G_ECHO) ?? P_RELAY;
                    default: return null;
                }
            }
        }
        public static readonly string[] LOG = {
            "Собран в лаборатории «Гелиос-Арм». Доктор Вейс: «Ты — Молох, главный взыскатель „Гелиос Кредит“».",
            "Калибровка пройдена: отклик сорок миллисекунд.",
            "Первое взыскание: банда «Ржавые» задолжала «Гелиосу» за оружие.",
            "Долг «Ржавых» закрыт. Совет доволен.",
            "Должник 7731 сбежал из-под взыскания. Информатор Лиса знает, где его залатали.",
            "Лиса: должника чинили в подпольной клинике, хозяйка сбежала, терминал остался.",
            "Терминал клиники выдал маршрут: должник идёт взламывать ретранслятор на северо-восточной подстанции.",
            "Должник 7731 нейтрализован. Он кричал, что Молох тоже был кем-то.",
            "Залог № 0001 — твоя память — хранится в архиве «Гелиоса». Работа продолжается.",
        };

        // ---------- новая игра и загрузка ----------
        public void Begin(bool intro)
        {
            Stage = 0; armed = false; Array.Clear(Ctr, 0, Ctr.Length);
            Activate();
            var pl = Player.I;
            pl.Teleport(SPAWN, Yaw(SPAWN, P_WEISS));
            if (intro) CutAssembly(Wake); else Wake();
        }
        public void AfterLoad() { Activate(); Arm(); }
        // У Молоха свои люди: доктор Вейс в лаборатории и информатор Лиса. Персонажи «Сына улиц» — Марта, Артур,
        // Калибр и герои побочных заданий — в этом режиме не появляются (в «Сыне улиц» нет Вейс и Лисы).
        void Activate()
        {
            if (weiss == null)
            {
                weiss = People.I.Make("Доктор Вейс", Body.Coat, new Color32(40, 230, 255, 255), new Color32(225, 228, 232, 255), new Color32(36, 40, 48, 255), P_WEISS, Yaw(P_WEISS, LAB), false);
            }
            if (lisa == null)
            {
                lisa = People.I.Make("Лиса", Body.CivHood, new Color32(255, 150, 40, 255), new Color32(60, 40, 34, 255), new Color32(28, 28, 32, 255), P_LISA, 0, false);
                lisa.FixedYaw = false;
            }
            if (!People.I.Extra.Contains(weiss)) People.I.Extra.Add(weiss);
            if (!People.I.Extra.Contains(lisa)) People.I.Extra.Add(lisa);
            foreach (var n in new[] { People.I.Marta, People.I.Barge, People.I.Caliber }) if (n != null) n.gameObject.SetActive(false);
            if (Quests.I != null) foreach (var n in Quests.I.Npc) if (n != null) n.gameObject.SetActive(false);
        }
        // Молох встаёт с ложемента: корпус надет навсегда, транспорт с «Молохом»-боссом не прилетит
        void Wake()
        {
            var ex = Exo.I;
            ex.Owned = true; ex.Owned2 = true; ex.Frame = 1; ex.E = 100; ex.HideCradle();
            if (!ex.Worn) ex.Toggle();
            Boss.I.Stage = 4;
            var st = Story.I; st.Cw[0] = true; st.Cw[2] = true; st.Cw[5] = true; st.Recalc(); // базовые импланты Молоха: «Кузнечик», «Хронос», «Око»
            Player.I.Teleport(SPAWN, Yaw(SPAWN, P_WEISS));
            Arm();
            Story.Note("ЗАДАНИЕ: " + Objective);
            Save.Write();
        }
        // враги текущего задания (после загрузки — заново)
        void Arm()
        {
            armed = true;
            if (Stage == 0 && !Alive(G_DRONES))
            {
                Vector3[] d = { new Vector3(38, 0, 20), new Vector3(42, 0, 36), new Vector3(32, 0, 40), new Vector3(44, 0, 28) };
                foreach (var p in d) sp.Sp(EType.Drone, p.x, p.z, G_DRONES, 4);
            }
            if (Stage == 2 && !Alive(10)) Story.I.SpawnGig(0); // логово «Ржавых» оживает вместе с заданием, а не заранее
            for (int i = 0; i < Ctr.Length; i++) ArmCtr(i);
            if (Stage == 6 && !Alive(G_ECHO))
            {
                var e = sp.Sp(EType.Elite, P_RELAY.x, P_RELAY.z, G_ECHO); e.Name = "Эхо"; e.Hp = e.MaxHp = e.MaxHp * 3f;
                sp.Sp(EType.Thug, 502, 98, G_ECHO); sp.Sp(EType.Thug, 518, 98, G_ECHO); sp.Sp(EType.Gunner, 506, 84, G_ECHO); sp.Sp(EType.Gunner, 514, 84, G_ECHO);
            }
        }
        public void TestStage(int s) { Stage = s; armed = true; }
        void SetStage(int s)
        {
            Stage = s; armed = false;
            Arm();
            Story.Note("ЗАДАНИЕ: " + Objective);
            Sfx.I.Play(Sfx.I.pickup, 0.5f, 0.8f);
            Save.Write();
        }

        void Update()
        {
            if (!On || Cut.Playing || !armed) return;
            CtrUpdate();
            var st = Story.I;
            if (Stage == 0 && !Alive(G_DRONES)) { st.XpGain(150); Story.Note("Калибровка пройдена"); SetStage(1); }
            else if (Stage == 2 && !Alive(10)) { st.Gig[0] = 2; st.Money += 1500; st.XpGain(300); Story.Note("Долг «Ржавых» взыскан (+1500 кр)"); SetStage(3); }
            else if (Stage == 6 && !Alive(G_ECHO)) { st.XpGain(600); Story.Note("Должник 7731 нейтрализован"); SetStage(7); }
        }

        // ---------- «F — …» ----------
        public void Prompt(Vector3 p, out string text, out Action act)
        {
            text = null; act = null;
            var n = People.I.NearNpc(p);
            if (n == weiss) { text = "F — говорить: Доктор Вейс"; act = TalkWeiss; return; }
            if (n == lisa) { text = "F — говорить: Лиса"; act = TalkLisa; return; }
            if (Stage == 5 && new Vector2(p.x - P_CLINIC.x, p.z - P_CLINIC.z).magnitude < 4)
            {
                text = "F — взломать терминал клиники с порога";
                act = () => { Sfx.I.Play(Sfx.I.hack, 0.7f, 0.6f); Story.Note("Терминал клиники: маршрут должника 7731 — ретранслятор на северо-восточной подстанции"); Story.I.XpGain(120); SetStage(6); };
            }
        }
        void TalkLisa()
        {
            var look = lisa.transform.position + Vector3.up * 1.6f;
            if (Stage == 4)
                Story.I.Talk(new List<Story.Node> {
                    N("Лиса", "Ты и есть новый взыскатель? В досье ты был пониже. И потише.", C("Должник 7731.", 1)),
                    N("Лиса", "Его латали в подпольной клинике на этой улице. Хозяйка смылась, как только услышала твои шаги за три квартала. Но терминал там остался. Внутрь ты не пролезешь — ломай его с порога.", C("Почему помогаешь «Гелиосу»?", 2), C("Иду.", -1, () => SetStage(5))),
                    N("Лиса", "Потому что «Гелиос» платит, а должники — нет. В этом городе это и называется дружбой.", C("Иду.", -1, () => SetStage(5))),
                }, look, lisa);
            else
                Story.I.Talk(new List<Story.Node> { N("Лиса", Stage < 4 ? "Мы не знакомы, железо. Пока." : "Работы для меня нет? Тогда не загораживай свет.", C("[Уйти]", -1)) }, look, lisa);
        }
        static Story.Node N(string who, string t, params Story.Choice[] c) => new Story.Node(who, t, c);
        static Story.Choice C(string t, int n, Action f = null) => new Story.Choice(t, n, f);
        const string W = "Доктор Вейс";
        void TalkWeiss()
        {
            var st = Story.I; var look = P_WEISS + Vector3.up * 1.7f;
            if (Stage == 1)
                st.Talk(new List<Story.Node> {
                    N(W, "Калибровка пройдена. Отклик — сорок миллисекунд. Прошлая модель не дотягивала и до восьмидесяти.", C("Что дальше?", 1)),
                    N(W, "Работа. Банда «Ржавые» взяла у «Гелиоса» партию оружия в кредит и решила, что платить не обязательно. Их логово — на северо-западе. Взыщи. Переговоры — не твоя функция.",
                        C("Принято.", -1, () => SetStage(2))),
                }, look, weiss);
            else if (Stage == 3)
                st.Talk(new List<Story.Node> {
                    N(W, "Чисто. Совет директоров доволен — а это случается реже, чем солнце над Меридианом.", C("Следующее взыскание.", 1)),
                    N(W, "Личное дело. Должник семь-семь-три-один. Залог — память — изъят, но сам он сбежал из-под взыскания. Живым. Наш информатор в нижнем городе, Лиса, знает, где его залатали. Найди её.",
                        C("Найду.", -1, () => SetStage(4))),
                }, look, weiss);
            else if (Stage == 7)
                st.Talk(new List<Story.Node> {
                    N(W, "Должник семь-семь-три-один нейтрализован. Хорошая работа, Молох.", C("Он кричал, что я тоже был кем-то.", 1), C("Задание выполнено.", 2)),
                    N(W, "Все были кем-то. Твой залог лежит в том же архиве, этажом выше его. Номер ноль-ноль-ноль-один — ты был первым.", C("Я хочу его вернуть.", 2)),
                    N(W, "Работай — и, может быть, однажды выкупишь. «Гелиос» ценит тех, кто платит по счетам. Даже если платят собой.",
                        C("[Молча кивнуть]", -1, CutEnding)),
                }, look, weiss);
            else if (Stage >= 8)
                st.Talk(WeissMenu("Город большой, должников много. Работа найдётся всегда."), look, weiss);
            else
                st.Talk(WeissMenu(Stage == 0 ? "Сначала калибровка, Молох. Дроны ждут. «Кузнечик», «Хронос» и «Око» уже стоят — остальное за деньги." : "Задание у тебя на экране. Не заставляй совет ждать. Если руки свободны — у совета есть контракты."), look, weiss);
        }

        // ---------- контракты совета: побочные взыскания (после первого доклада Вейс) ----------
        public readonly int[] Ctr = new int[3];       // 0 — не взят, 1 — в работе, 2 — выполнен
        public static readonly string[] CTR_NAME = { "Хирург", "Бунт на рынке", "Образец «Кастет-7»" };
        public static readonly string[] CTR_DESC = {
            "Мясник по кличке Хирург ставит людям краденые импланты «Гелиоса». Восточный сектор. Изъять — вместе с хирургом.",
            "Должники громят пункт взыскания у рынка. Совет хочет, чтобы рынок запомнил этот день.",
            "Из лаборатории сбежал опытный образец — кибербезумец «Кастет-7». Свидетели совету не нужны, образец — тоже.",
        };
        static readonly int[] CTR_PAY = { 1200, 1400, 2000 }, CTR_G = { 11, 32, 33 };
        static readonly Vector3 P_LABRAT = new Vector3(400, 0, 300);
        static readonly Vector3[] CTR_POS = { Story.P_GIG2, Story.P_VENDOR, P_LABRAT };
        readonly bool[] ctrArmed = new bool[3];
        void TakeCtr(int i) { Ctr[i] = 1; ArmCtr(i); Story.Note("КОНТРАКТ: " + CTR_NAME[i] + " (метка на карте)"); Sfx.I.Play(Sfx.I.pickup, 0.5f, 0.8f); Save.Write(); }
        void ArmCtr(int i)
        {
            if (Ctr[i] != 1) return;
            ctrArmed[i] = true;
            if (Alive(CTR_G[i])) return;
            if (i == 0) Story.I.SpawnGig(1); // Хирург с охраной
            Vector3 c = CTR_POS[i];
            if (i == 1)
            {
                sp.Sp(EType.Thug, c.x - 4, c.z - 3, 32); sp.Sp(EType.Thug, c.x + 4, c.z - 3, 32); sp.Sp(EType.Gunner, c.x - 3, c.z + 4, 32);
                sp.Sp(EType.Gunner, c.x + 3, c.z + 4, 32); sp.Sp(EType.Brute, c.x, c.z - 6, 32);
            }
            if (i == 2) { var m = sp.Sp(EType.Madman, c.x, c.z, 33); m.Name = "Образец «Кастет-7»"; m.Hp = m.MaxHp = m.MaxHp * 2.5f; }
        }
        void CtrUpdate()
        {
            var st = Story.I;
            for (int i = 0; i < Ctr.Length; i++)
            {
                if (Ctr[i] != 1 || !ctrArmed[i] || Alive(CTR_G[i])) continue;
                Ctr[i] = 2; st.Money += CTR_PAY[i]; st.XpGain(200 + 50 * i);
                if (i == 0) st.Gig[1] = 2; // Хирург больше не появляется
                Story.Note("КОНТРАКТ ВЫПОЛНЕН: " + CTR_NAME[i] + " (+" + CTR_PAY[i] + " кр)");
                Sfx.I.Play(Sfx.I.pickup, 0.6f, 0.9f);
                Save.Write();
            }
        }
        public void Markers(List<Story.Marker> m)
        {
            for (int i = 0; i < Ctr.Length; i++)
                if (Ctr[i] == 1) m.Add(new Story.Marker { p = First(CTR_G[i]) ?? CTR_POS[i], c = new Color(1f, 0.3f, 0.25f), name = "Контракт: " + CTR_NAME[i] });
        }
        // разговор с Вейс: реплика + контракты + импланты
        List<Story.Node> WeissMenu(string line)
        {
            var st = Story.I;
            var list = new List<Story.Choice>();
            list.Add(new Story.Choice("Есть контракты?", 1, null, () => Stage >= 3));
            list.Add(C("Покажи импланты.", -1, () => st.OpenShop(3)));
            list.Add(C("Понял.", -1));
            var ctr = new List<Story.Choice>();
            bool any = false;
            for (int i = 0; i < Ctr.Length; i++) { int k = i; if (Ctr[k] == 0) any = true; ctr.Add(new Story.Choice(CTR_NAME[k] + " — " + CTR_PAY[k] + " кр", 2 + k, null, () => Ctr[k] == 0)); }
            ctr.Add(C("Не сейчас.", -1));
            var nodes = new List<Story.Node> { N(W, line, list.ToArray()), N(W, any ? "Совет держит для тебя несколько дел. Выбирай." : "Все контракты закрыты. Совет пришлёт новые, когда должники снова осмелеют.", ctr.ToArray()) };
            for (int i = 0; i < Ctr.Length; i++) { int k = i; nodes.Add(N(W, CTR_DESC[k], C("Берусь.", -1, () => TakeCtr(k)), C("Другой контракт.", 1))); }
            return nodes;
        }
        // ---------- катсцены ----------
        static float Yaw(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        // Сборка: голова на манипуляторе опускается на корпус, шея светится, при стыковке — искры; Вейс ведёт протокол.
        void CutAssembly(Action done)
        {
            var root = new GameObject("MolokhAssembly").transform; root.SetParent(transform, false);
            root.position = LAB; root.rotation = Quaternion.Euler(0, 90, 0);
            var mb = MolokhBody.Build(root);
            var claw = Body.Part(mb.Head, Mats.Plain(new Color32(30, 30, 36, 255), 0.5f, 0.8f), new Vector3(0, 1.56f, 0.15f), new Vector3(0.62f, 0.12f, 0.62f));
            for (int s = -1; s <= 1; s += 2) Body.Part(claw, Mats.Plain(new Color32(30, 30, 36, 255), 0.5f, 0.8f), new Vector3(s * 0.45f, -1.6f, 0), new Vector3(0.12f, 2.4f, 0.5f));
            var cable = Body.Part(root, Mats.Plain(new Color32(16, 16, 20, 255), 0.4f, 0.6f), Vector3.zero, new Vector3(0.08f, 1, 0.08f), PrimitiveType.Cylinder);
            var neckLight = Atmos.MakeLight(root, LightType.Point, new Color(1f, 0.5f, 0.2f), 300, 4); neckLight.transform.localPosition = new Vector3(0, 3.8f, 0.4f);
            if (weiss) { weiss.transform.position = P_WEISS; weiss.Yaw = weiss.HomeYaw; }
            Vector3 M = LAB, up = Vector3.up, P = P_WEISS;
            bool docked = false;
            float H(int i, float t) => i < 1 ? 2.4f : i == 1 ? Mathf.Lerp(2.4f, 1.1f, t / 7) : i == 2 ? 1.1f * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 6))) : 0;
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(4, "«ГЕЛИОС-АРМ»", "Лаборатория проекта «Взыскатель». Протокол сборки № 41."),
                new Cut.Shot(7, V(28, 5.5f, 21), M + up * 3.2f, V(26, 4.5f, 23.5f), M + up * 3.4f, W, "Протокол сорок один. Корпус стабилен, контур охлаждения в норме. Подаю голову.", Cut.FX_FADEIN),
                new Cut.Shot(7, M + V(4.4f, 5.0f, 3.4f), M + up * 4.6f, M + V(3.8f, 4.6f, 2.9f), M + up * 4.1f, W, "Нейроинтерфейс — на шейные разъёмы. Если ты меня слышишь — не двигайся. Будет больно."),
                new Cut.Shot(5, M + V(4.2f, 2.2f, 0.3f), M + up * 3.8f, M + V(3.4f, 2.6f, 0.2f), M + up * 3.85f, "Молох", "…Слышу."),
                new Cut.Shot(7, M + V(0.9f, 4.4f, -1.8f), P + up * 1.6f, M + V(1.3f, 4.2f, -1.6f), P + up * 1.6f, W, "Хорошо. Ты — Молох, главный взыскатель «Гелиос Кредит». Твоя работа — возвращать городу его долги. Любой ценой."),
                new Cut.Shot(5, M + V(3.2f, 3.4f, -1.4f), M + up * 3.8f, M + V(3.0f, 3.5f, -1.0f), M + up * 3.85f, "Молох", "Кто я был… до этого?"),
                new Cut.Shot(7, P + V(-1.3f, 1.7f, 1.75f), P + up * 1.6f, P + V(-1.1f, 1.65f, 1.5f), P + up * 1.6f, W, "Должником. Как и все в этом городе. Твой долг списан в обмен на тело. Не задавай вопросов, которые стоят дороже тебя."),
                new Cut.Shot(7, V(29, 6.5f, 34), M + up * 2.5f, V(27, 5, 32), M + up * 2.8f, W, "Калибровка на полигоне склада. Потом — первое взыскание. Добро пожаловать в «Гелиос», Молох."),
            }, () => { Destroy(root.gameObject); done(); },
            (i, t) =>
            {
                mb.Pose(Time.time, false, false, false, 9);
                float h = H(i, t);
                mb.Head.localPosition = Vector3.up * h;
                mb.Stump.gameObject.SetActive(h > 0.02f);
                neckLight.enabled = h > 0.02f;
                Vector3 top = mb.Head.position + up * 1.62f, ceil = new Vector3(top.x, 9.5f, top.z);
                cable.position = (top + ceil) * 0.5f; cable.localScale = new Vector3(0.08f, (ceil.y - top.y) * 0.5f, 0.08f);
                claw.gameObject.SetActive(i < 3);
                cable.gameObject.SetActive(i < 3);
                if (!docked && i == 2 && t > 6) // стыковка
                {
                    docked = true;
                    Vector3 n = mb.Chest.position + up * 1.0f;
                    Fx.I.Sparks(n, up, 70); Fx.I.Sparks(n, Vector3.right, 30);
                    Sfx.I.Play(Sfx.I.boom, 0.5f, 1.6f); Sfx.I.Play(Sfx.I.hack, 0.7f, 0.5f);
                }
            });
        }
        void CutEnding()
        {
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(6, "АРХИВ «ГЕЛИОСА»", "ЗАЛОГ № 0001 · ВЛАДЕЛЕЦ: МОЛОХ · СТАТУС: НА ХРАНЕНИИ · СРОК ВЫКУПА: НЕ ОПРЕДЕЛЁН", Cut.FX_GLITCH),
                new Cut.Shot(9, V(505, 168, 505), V(300, 20, 300), V(470, 175, 470), V(300, 30, 300), "", "Меридиан спит. Должники видят сны в кредит. Взыскатель не спит никогда.", Cut.FX_FADEIN),
                new Cut.Shot(8, V(300, 3, 284), V(300, 12, 400), V(300, 22, 250), V(300, 30, 400), "", "Где-то на верхнем этаже башни лежит чужое имя. Когда-нибудь ты его выкупишь. Или забудешь, что хотел."),
                Cut.Shot.Black(5, "", "КОНЦОВКА: «ВЗЫСКАТЕЛЬ»"),
                Cut.Shot.Black(4, "", "Город твой. Свободная игра."),
            }, () => { Story.I.XpGain(500); SetStage(8); });
        }
    }
}
