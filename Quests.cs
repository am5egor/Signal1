using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Signal
{
    // Побочные персонажи и их задания (перенос quests.h): Шёпот, Сава, Ник, Резак, Вега и кибербезумцы.
    // Q[i]: 0 не взято, 1..2 в процессе, 3 выполнено; Qn[i] — счётчик внутри задания.
    public class Quests : MonoBehaviour
    {
        public static Quests I;
        public const int WHISPER = 0, SAVA = 1, NIKA = 2, REZAK = 3, VEGA = 4;
        public static readonly string[] NAME = { "Шум в эфире", "Последний рейс", "Чужой сын", "Тихий подряд", "Контракты Веги" };
        public static readonly string[] GIVER = { "Шёпот", "Сава", "Ник", "Резак", "Вега" };
        public static readonly Vector3 P_WHISPER = new Vector3(369.5f, 0, 210), P_SAVA = new Vector3(318, 0, 290.5f), P_NIKA = new Vector3(290.5f, 0, 324),
            P_REZAK = new Vector3(129.5f, 0, 270), P_VEGA = new Vector3(336, 0, 272.5f),
            P_FARE = new Vector3(470.5f, 0, 410.5f), P_FARE_DROP = new Vector3(69.5f, 0, 309.5f), P_IROD = new Vector3(390, 0, 429.5f);
        public static readonly Vector3[] P_RELAY = { new Vector3(69.5f, 0, 189.5f), new Vector3(470.5f, 0, 129.5f), new Vector3(189.5f, 0, 530.5f) };
        static readonly Vector3[] GIVER_POS = { P_WHISPER, P_SAVA, P_NIKA, P_REZAK, P_VEGA };
        const float FARE_TIME = 55;
        public const int GRelay = 40, GNika = 50, GIrod = 52, GBounty = 54, GMad = 56;

        // ---------- Состояние ----------
        public readonly int[] Q = new int[5], Qn = new int[5];
        public int Mad, MadState;   // кибербезумцы: сколько остановлено (0..6), идёт ли охота
        public float FareLeft => qT - Time.time;
        float qT = -1000, qW = -1000;
        string bountyName;
        Enemy irod, bounty, mad;
        public readonly Person[] Npc = new Person[5];
        // С какого этапа сюжета открывается история: Резак и Сава — глава 2, Шёпот и Ник — глава 3, Вега — глава 4.
        static readonly int[] OPEN = { 4, 2, 4, 2, 6 };
        static readonly string[] LOCKED = {
            "Не сейчас. В эфире шумно, а про тебя я ещё ничего не слышала. Разберись сначала с долгом Марте.",
            "Погоди, сынок. Сходи к Артуру в бар, он тебя давно ждёт. А я никуда не денусь.",
            "Не подходи. Я тебя не знаю. Я вообще мало кого знаю.",
            "Марта за тебя ещё не ручалась, Артур — тоже. Приходи, когда будет кому.",
            "С новичками не работаю. Закончи дело, за которое взялся, — и поговорим о контрактах." };
        // начатое в старых сохранениях не закрывается
        bool Open(int i) => st.Stage >= OPEN[i] || Q[i] != 0 || Qn[i] != 0 || (i == VEGA && (Mad > 0 || MadState == 1));
        public bool IsNpc(Person p) => p == fare || Array.IndexOf(Npc, p) >= 0;
        public string OpensAt(int stage) { string s = ""; for (int i = 0; i < 5; i++) if (OPEN[i] == stage && Q[i] == 0) s += (s == "" ? "" : ", ") + GIVER[i]; return s; }
        Person fare;
        Car taxi;
        readonly Renderer[] relayGlow = new Renderer[3];
        Material mPink, mVio, mGrn;
        Spawner sp; Story st;

        struct MadInfo { public string name, bio; public int variant; public float hp; public int pay; public MadInfo(string n, string b, int v, float h, int p) { name = n; bio = b; variant = v; hp = h; pay = p; } }
        static readonly MadInfo[] MAD = {
            new MadInfo("Шрапнель", "Бывший охранник товарного склада. Вшил себе вторую пару рук с автоматикой и запасное сердце, чтобы не уставать на смене. Неделю назад смена для него закончилась навсегда — а стрелять он не перестал. Носит гранатомёт на плече.", 0, 950, 900),
            new MadInfo("Мотылёк", "Курьерша. Ставила ускорители рефлексов поверх ускорителей, пока мир для неё не замер. Теперь люди вокруг для неё — статуи, а статуи можно резать. Двигается рывками, лезвия на предплечьях. Не стой на месте.", 1, 750, 1100),
            new MadInfo("Пастор", "Сетевой проповедник. Вживил себе двенадцать дек, чтобы «слышать всех сразу». Услышал. Теперь лезет в импланты каждого, кто подойдёт ближе, — держи ОЗУ в запасе и не задерживайся у него на виду.", 2, 700, 1300),
            new MadInfo("Бетономешалка", "Строитель с нижних уровней. Заменил тело промышленными приводами, чтобы брать двойные смены. Двойные смены кончились, приводы — нет. Медленный, но если подпустишь близко, ударом о землю отправит в полёт.", 3, 1900, 1500),
            new MadInfo("Ржа", "Уличный боец, который проиграл в карты собственную нервную систему и купил новую с рук. Новая оказалась быстрее старой и злее хозяина. Рывки, лезвия, никакой усталости.", 1, 1000, 1700),
            new MadInfo("Хор", "Никто не знает, кем он был. Говорят, в его голове звучат голоса всех, кого «Гелиос» лишил памяти. Взламывает на расстоянии и не подпускает к себе. Последний в моём списке — и самый опасный.", 2, 1300, 2200),
        };
        static readonly string[] BOUNTY_NAMES = { "Глушитель", "Вдова Кейн", "Крюк", "Сто процентов", "Мэр Свалки", "Тихий Ло", "Бетон", "Пять Пальцев", "Рыжий Оффшор", "Доктор Залог" };

        public void Setup(Spawner s)
        {
            I = this; sp = s; st = Story.I;
            var pp = People.I;
            var dark = new Color32(26, 26, 32, 255);
            Npc[WHISPER] = pp.Make("Шёпот", Body.CivHood, new Color32(40, 230, 255, 255), new Color32(40, 40, 60, 255), dark, Free(P_WHISPER), 90, false);
            Npc[SAVA] = pp.Make("Сава", Body.CivShort, new Color32(255, 220, 60, 255), new Color32(110, 90, 60, 255), dark, Free(P_SAVA), 0, false);
            Npc[NIKA] = pp.Make("Ник", Body.CivShort, new Color32(255, 45, 150, 255), new Color32(150, 150, 170, 255), dark, Free(P_NIKA), 90, false, 0.95f);
            Npc[REZAK] = pp.Make("Резак", Body.CivShort, new Color32(255, 60, 60, 255), new Color32(120, 40, 40, 255), dark, Free(P_REZAK), -90, false);
            Npc[VEGA] = pp.Make("Вега", (int)EType.Gunner, new Color32(70, 255, 140, 255), new Color32(30, 60, 50, 255), dark, Free(P_VEGA), 180, false);
            fare = pp.Make("Пассажирка", Body.CivLong, new Color32(255, 60, 60, 255), new Color32(160, 120, 170, 255), dark, P_FARE + new Vector3(1.5f, 0, 0), -90, false, 0.95f);
            fare.gameObject.SetActive(false);
            taxi = Cars.I.Parked(311, 293.6f, 90, new Color32(230, 190, 40, 255), false); // «Ласточка» Савы
            // ретрансляторы «Гелиоса»: столб с мигающим блоком и антенной
            mPink = Mats.Neon(new Color32(255, 45, 150, 255), 30); mVio = Mats.Neon(new Color32(170, 90, 255, 255), 30); mGrn = Mats.Neon(new Color32(70, 255, 140, 255), 30);
            for (int k = 0; k < 3; k++)
            {
                var r = new GameObject("Relay").transform; r.SetParent(transform, false); r.position = P_RELAY[k];
                Body.Part(r, Mats.Plain(new Color32(30, 32, 40, 255), 0.5f, 0.6f), new Vector3(0, 1.4f, 0), new Vector3(0.7f, 2.8f, 0.7f));
                relayGlow[k] = Body.Part(r, mPink, new Vector3(0, 2.2f, 0), new Vector3(0.74f, 0.9f, 0.74f)).GetComponent<Renderer>();
                Body.Part(r, Mats.DarkMetal, new Vector3(0, 3.1f, 0), new Vector3(0.08f, 0.8f, 0.08f));
                var bc = r.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 1.4f, 0); bc.size = new Vector3(0.7f, 2.8f, 0.7f);
                var l = Atmos.MakeLight(r, LightType.Point, new Color(1f, 0.3f, 0.7f), 300, 7); l.transform.localPosition = new Vector3(0, 2.3f, 0.6f);
            }
        }
        static Vector3 Free(Vector3 p)
        {
            Vector3 p0 = p; // ищем вокруг исходной точки, не дальше 3 м: персонаж не уходит к чужому месту
            for (int k = 0; k < 40 && Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.5f, Enemy.WorldMask, QueryTriggerInteraction.Ignore); k++)
            {
                Vector2 o = Random.insideUnitCircle * Mathf.Min(3f, 0.8f + k * 0.1f);
                p = p0 + new Vector3(o.x, 0, o.y);
            }
            return p;
        }
        void Reward(int money, int xp, int rep, string what)
        {
            st.Money += money; st.XpGain(xp); st.Rep += rep;
            Story.Note("ЗАДАНИЕ ВЫПОЛНЕНО: " + what + " (+" + money + " кр" + (rep > 0 ? ", репутация +1" : "") + ")");
            Sfx.I.Play(Sfx.I.pickup, 0.8f, 0.6f);
        }
        public void NewGame() { for (int i = 0; i < 5; i++) { Q[i] = 0; Qn[i] = 0; } Mad = 0; MadState = 0; Hack.I.RamBonus = 0; }
        // После загрузки: «живые» этапы начинаются заново, охрана появляется снова.
        public void AfterLoad()
        {
            if (Q[SAVA] == 2) Q[SAVA] = 1;
            if (Q[NIKA] == 1) { Q[NIKA] = 0; Qn[NIKA] = 0; }
            if (Q[VEGA] == 1) Q[VEGA] = 0;
            MadState = 0;
            if (Q[WHISPER] == 1) SpawnRelayGuards();
            if (Q[REZAK] == 1) SpawnIrod();
        }

        // ---------- Охрана, волны, цели ----------
        void SpawnRelayGuards()
        {
            for (int k = 0; k < 3; k++)
            {
                if ((Qn[WHISPER] & (1 << k)) != 0) continue;
                var c = P_RELAY[k];
                sp.Sp(EType.Gunner, c.x + 4, c.z + 3, GRelay + k); sp.Sp(EType.Gunner, c.x - 3, c.z + 5, GRelay + k);
                sp.Sp(EType.Drone, c.x + 1, c.z - 4, GRelay + k, 4);
            }
        }
        void SpawnIrod()
        {
            var c = P_IROD;
            irod = sp.Sp(EType.Thug, c.x, c.z, GIrod); irod.Name = "Скупщик Ирод"; irod.Hp = irod.MaxHp = irod.MaxHp * 1.6f;
            sp.Sp(EType.Thug, c.x + 5, c.z - 3, GIrod); sp.Sp(EType.Gunner, c.x - 6, c.z - 2, GIrod);
            sp.Sp(EType.Guard, c.x + 1, c.z - 7, GIrod); sp.Sp(EType.Thug, c.x - 3, c.z + 4, GIrod);
        }
        void NikaWave(int w)
        {
            Qn[NIKA] = w;
            var c = P_NIKA;
            if (w == 1) { sp.Sp(EType.Guard, c.x - 18, c.z - 22, GNika); sp.Sp(EType.Guard, c.x - 4, c.z - 22, GNika); sp.Sp(EType.Gunner, c.x + 8, c.z - 6, GNika); sp.Sp(EType.Guard, c.x + 8, c.z + 8, GNika); }
            if (w == 2) { sp.Sp(EType.Guard, c.x + 8, c.z - 14, GNika); sp.Sp(EType.Guard, c.x + 8, c.z + 14, GNika); sp.Sp(EType.Guard, c.x - 24, c.z - 22, GNika); sp.Sp(EType.Gunner, c.x - 10, c.z - 22, GNika); sp.Sp(EType.Drone, c.x + 4, c.z, GNika, 4); sp.Sp(EType.Drone, c.x - 12, c.z - 20, GNika, 4); }
            if (w == 3)
            {
                var t = sp.Sp(EType.Brute, c.x + 9, c.z - 2, GNika); t.Name = "Взыскатель Тарн"; t.Hp = t.MaxHp = t.MaxHp * 2.4f;
                sp.Sp(EType.Guard, c.x + 8, c.z - 16, GNika); sp.Sp(EType.Guard, c.x + 8, c.z + 14, GNika); sp.Sp(EType.Gunner, c.x - 16, c.z - 22, GNika); sp.Sp(EType.Gunner, c.x + 9, c.z + 6, GNika);
            }
            Vector3 pp = Player.I.transform.position;
            foreach (var e in Enemy.All) if (e.Group == GNika && !e.Dead) e.Alert(pp);
            Story.Note("ВЗЫСКАТЕЛИ: волна " + w + " из 3");
            Sfx.I.Play(Sfx.I.alarm, 0.6f, 0.9f);
        }
        // Случайный угол обычного квартала подальше от игрока.
        static Vector3 FarCorner(float min)
        {
            Vector3 pp = Player.I.transform.position;
            int i = 0, j = 0;
            for (int t = 0; t < 80; t++)
            {
                i = Random.Range(0, City.NB); j = Random.Range(0, City.NB);
                if (City.blockKind(i, j) == 0 && Vector3.Distance(Corner(i, j, 0), pp) > min) break;
            }
            return Free(Corner(i, j, Random.Range(0, 4)));
        }
        static Vector3 Corner(int i, int j, int c) => new Vector3((c == 0 || c == 3) ? i * City.PITCH + 9.5f : i * City.PITCH + 50.5f, 0, c < 2 ? j * City.PITCH + 9.5f : j * City.PITCH + 50.5f);
        void StartBounty()
        {
            var c = FarCorner(120);
            bountyName = BOUNTY_NAMES[Random.Range(0, BOUNTY_NAMES.Length)];
            int lv = st.Lvl;
            bounty = sp.Sp(Random.value < 0.5f ? EType.Brute : EType.Gunner, c.x, c.z, GBounty);
            bounty.Name = bountyName; bounty.Hp = bounty.MaxHp = bounty.MaxHp * (1.8f + 0.15f * lv);
            sp.Sp(EType.Thug, c.x + 4, c.z + 2, GBounty); sp.Sp(EType.Gunner, c.x - 3, c.z + 4, GBounty); sp.Sp(EType.Thug, c.x + 2, c.z - 5, GBounty);
            if (lv >= 4) sp.Sp(EType.Guard, c.x - 5, c.z - 3, GBounty);
            if (lv >= 6) sp.Sp(EType.Drone, c.x, c.z + 6, GBounty, 4);
            Q[VEGA] = 1;
            Story.Note("КОНТРАКТ: цель «" + bountyName + "» (метка на карте)");
        }
        void StartMadman()
        {
            if (Mad >= 6) return;
            var mi = MAD[Mad];
            var c = FarCorner(150);
            mad = sp.Sp(EType.Madman, c.x, c.z, GMad);
            mad.Name = mi.name; mad.Hp = mad.MaxHp = mi.hp * (1 + 0.06f * st.Lvl);
            mad.SetVariant(mi.variant);
            for (int k = 0; k < 3; k++) // жертвы рядом
            {
                var v = People.I.Make("Жертва", Random.Range(Body.CivShort, Body.CivHood + 1), new Color32(255, 45, 150, 255),
                    new Color32((byte)Random.Range(40, 150), (byte)Random.Range(40, 150), (byte)Random.Range(50, 160), 255), new Color32(30, 30, 36, 255),
                    Free(c + new Vector3(Random.Range(-6f, 6f), 0, Random.Range(-6f, 6f))), Random.Range(0, 360f), true);
                v.Lay();
            }
            MadState = 1;
            Story.Note("КИБЕРБЕЗУМЕЦ: «" + mi.name + "» (метка на карте). Ослабь и усмири — или убей");
            Sfx.I.Play(Sfx.I.alarm, 0.5f, 1.2f);
        }

        // ---------- Диалоги ----------
        static Story.Choice C(string t, int n, Action f = null, Func<bool> c = null) => new Story.Choice(t, n, f, c);
        static Story.Node N(string who, string t, params Story.Choice[] c) => new Story.Node(who, t, c);
        public void Talk(int who)
        {
            Vector3 look = Npc[who].Head;
            // побочные дела открываются по главам; самое первое — только после того как очнулся у Марты и получил первое задание
            if (st.Stage < 1 && Q[who] == 0) { st.Talk(new List<Story.Node> { N(GIVER[who], "Ты еле на ногах стоишь. Сначала к Марте — потом поговорим.", C("[Уйти]", -1)) }, look, Npc[who]); return; }
            if (!Open(who)) { st.Talk(new List<Story.Node> { N(GIVER[who], LOCKED[who], C("[Уйти]", -1)) }, look, Npc[who]); return; }
            switch (who)
            {
                case WHISPER: TalkWhisper(look); break;
                case SAVA: TalkSava(look); break;
                case NIKA: TalkNika(look); break;
                case REZAK: TalkRezak(look); break;
                default: TalkVega(look); break;
            }
        }
        void TalkWhisper(Vector3 look)
        {
            var who = Npc[WHISPER]; int s = Q[WHISPER];
            Action take = () => { Q[WHISPER] = 1; Qn[WHISPER] = 0; SpawnRelayGuards(); Story.Note("ЗАДАНИЕ: «Шум в эфире» — взломай три ретранслятора (метки на карте)"); Save.Write(); };
            if (s == 0)
                st.Talk(new List<Story.Node> {
                    N("Шёпот", "Не пялься, оптику сожжёшь. Видишь рекламные столбы? Это не реклама. Это ретрансляторы «Гелиоса». Каждую ночь они шепчут людям одно и то же: «возьми кредит».", C("Шепчут?", 1), C("Мне некогда.", -1)),
                    N("Шёпот", "Прямо в имплант, на частоте, которую мозг не отличает от собственной мысли. Половина должников этого яруса никогда не хотела того, за что теперь платит памятью.", C("Что ты предлагаешь?", 2)),
                    N("Шёпот", "Три узла держат сигнал: северо-запад, северо-восток и юг. Подойди к каждому и взломай. Узлы стерегут — «Гелиос» знает, что они стоят дороже патрулей.", C("Берусь.", -1, take), C("Почему сама не сделаешь?", 3)),
                    N("Шёпот", "Потому что я слышу их, Эхо. Всегда. Подойду ближе — и сама пойду подписывать договор. А у тебя память выдрали, тебе шептать нечего.", C("Берусь.", -1, take)),
                }, look, who);
            else if (s == 1)
                st.Talk(new List<Story.Node> { N("Шёпот", "Взломано узлов: " + RelaysDone() + " из трёх. Шёпот ещё идёт — я его слышу.", C("Иду.", -1)) }, look, who);
            else if (s == 2)
                st.Talk(new List<Story.Node> {
                    N("Шёпот", "…Тихо. Впервые за шесть лет — тихо. Ты не представляешь, каково это: думать и знать, что мысль твоя.", C("Что дальше?", 1)),
                    N("Шёпот", "«Гелиос» поставит новые узлы через неделю. Но неделю полрайона будет хотеть только своего. Держи — я расширила тебе буфер деки. Тебе нужнее.",
                        C("[Принять] Спасибо.", -1, () => { Q[WHISPER] = 3; Hack.I.RamBonus += 2; st.Recalc(); Hack.I.Ram = Hack.I.MaxRam; Reward(600, 300, 1, "Шум в эфире"); Story.Note("Дека расширена: +2 ОЗУ навсегда"); Save.Write(); })),
                }, look, who);
            else st.Talk(new List<Story.Node> { N("Шёпот", "Тихо пока. Наслаждаюсь. Заходи, если услышишь что-нибудь, чего не должно быть слышно.", C("Бывай.", -1)) }, look, who);
        }
        int RelaysDone() { int n = 0; for (int k = 0; k < 3; k++) if ((Qn[WHISPER] & (1 << k)) != 0) n++; return n; }
        void TalkSava(Vector3 look)
        {
            var who = Npc[SAVA]; int s = Q[SAVA];
            if (s == 0)
                st.Talk(new List<Story.Node> {
                    N("Сава", "Сорок лет за рулём, сынок. Сначала по асфальту, потом по воздуху. А теперь руки трясутся — стабилизатор не держит. Видишь жёлтую? Моя «Ласточка».", C("Красивая машина.", 1), C("Мне пора.", -1)),
                    N("Сава", "Последний заказ у меня остался. Девочка на северо-востоке, на ней кредитный ошейник. Через пару дней «Гелиос» его активирует — и всё, что она знает, уйдёт в архив.", C("Чем помочь?", 2)),
                    N("Сава", "Заберёшь её на «Ласточке» и довезёшь до западной окраины, там глушилка — ошейник замолчит. Но как только она сядет, ошейник почует движение. Пятьдесят пять секунд, не больше. Пробел — вверх, Ctrl — вниз.",
                        C("Довезу.", -1, () => { Q[SAVA] = 1; Story.Note("ЗАДАНИЕ: «Последний рейс» — сядь в жёлтое такси и забери пассажирку"); Save.Write(); })),
                }, look, who);
            else if (s < 3) st.Talk(new List<Story.Node> { N("Сава", "Ласточка ждёт. Девочка тоже. Время у неё не резиновое.", C("Уже еду.", -1)) }, look, who);
            else st.Talk(new List<Story.Node> { N("Сава", "Она прислала весточку: устроилась, ошейник сняли. Говорит, помнит, как ты закладывал вираж над рынком. Ласточка теперь твоя — береги её. А если руки зачешутся — у меня есть круг по городу. Десять колец. Рекорд пока мой.", C("Давай гонку.", -1, () => Race.I.Start3()), C("Спасибо, Сава.", -1)) }, look, who);
        }
        void TalkNika(Vector3 look)
        {
            var who = Npc[NIKA]; int s = Q[NIKA];
            bool back = st.Ending >= 1; // концовки «Чужое» и «Остаточный сигнал»: память вернулась всем, и Нику тоже
            Action fight = () => { Q[NIKA] = 1; NikaWave(1); Save.Write(); };
            if (s == 0 && back)
                st.Talk(new List<Story.Node> {
                    N("Ник", "Эхо! Я тебя помню. Ты учил меня свистеть в два пальца, а отец ругался. Всё вернулось — и им это не нравится. «Гелиос» прислал взыскателей: забрать обратно. Видишь людей у рынка?", C("Я их задержу.", -1, fight)),
                }, look, who);
            else if (s == 0)
                st.Talk(new List<Story.Node> {
                    N("Ник", "Ты друг Артура? Он всё время смотрит на меня так, будто я должен его помнить. Говорят, он мой отец. Я верю. Просто не помню.", C("Твоя память в архиве «Гелиоса».", 1)),
                    N("Ник", "Знаю. Он заложил моё детство, чтобы мне сделали операцию. А теперь пришла вторая очередь взыскания. Они хотят забрать и то, что было после. Они уже здесь. Видишь людей у рынка?", C("Я их задержу.", -1, fight), C("Почему ты не бежишь?", 2)),
                    N("Ник", "Потому что это всё, что у меня есть. Этот рынок, эти люди. Если убегу — останусь ни с чем, и без памяти, и без дома.", C("Я их задержу.", -1, fight)),
                }, look, who);
            else if (s == 1) st.Talk(new List<Story.Node> { N("Ник", "Они не уходят! Пожалуйста…", C("[В бой]", -1)) }, look, who);
            else if (s == 2)
                st.Talk(new List<Story.Node> {
                    N("Ник", back ? "Ты остался. Ты и раньше всегда оставался — теперь я это помню." : "Ты… остался. Никто не остаётся. Знаешь, я сегодня впервые подумал, что могу сам решать, кого помнить.", C("Сходи к отцу.", 1)),
                    N("Ник", (back ? "Схожу. Нам пять лет надо наговорить. " : "Схожу. Познакомлюсь заново. ") + "Держи — это его деньги, он мне их совал, а я не брал. Тебе нужнее.", C("[Принять]", -1, () => { Q[NIKA] = 3; Reward(800, 350, 1, "Чужой сын"); Save.Write(); })),
                }, look, who);
            else st.Talk(new List<Story.Node> { N("Ник", back ? "Мы с отцом ходим по рынку. Теперь рассказываю я, а он слушает." : "Мы с отцом ходим по рынку. Он рассказывает, а я делаю вид, что вспоминаю. Иногда — не делаю вид.", C("Рад за вас.", -1)) }, look, who);
        }
        void TalkRezak(Vector3 look)
        {
            var who = Npc[REZAK]; int s = Q[REZAK];
            Action take = () => { Q[REZAK] = 1; Qn[REZAK] = 0; SpawnIrod(); Story.Note("ЗАДАНИЕ: «Тихий подряд» — устрани Ирода, не поднимая тревоги"); Save.Write(); };
            if (s == 0)
                st.Talk(new List<Story.Node> {
                    N("Резак", "От Марты пахнет антисептиком, от тебя — тоже. Значит, ты её. Ладно, мне нужен не друг, а исполнитель. Слышал про Ирода?", C("Кто это?", 1), C("Не интересно.", -1)),
                    N("Резак", "Скупщик. Берёт импланты у должников. Иногда вместе с должниками. Сидит на северо-востоке от рынка, у него охрана из «Ржавых». Убери его — тихо. Если поднимется тревога, его люди растащат товар.",
                        C("Сколько?", 2), C("[ХЛАДНОКРОВИЕ 5] Тебе-то что с этого?", 3, () => st.XpGain(40), () => st.Attr[4] >= 5)),
                    N("Резак", "Пятьсот сразу. Ещё пятьсот, если никто не успеет поднять тревогу. Так что не стреляй, если можешь резать.", C("Договорились.", -1, take)),
                    N("Резак", "Хм. Глаза у тебя пустые, а голова работает. Ирод продал моего брата по частям. Я хочу, чтобы он умер, не успев понять, что его нашли. Пятьсот. И ещё пятьсот за тишину.", C("Договорились.", -1, take)),
                }, look, who);
            else if (s == 1) st.Talk(new List<Story.Node> { N("Резак", "Ирод ещё дышит. Мне это не нравится.", C("Скоро перестанет.", -1)) }, look, who);
            else if (s == 2)
            {
                bool quiet = Qn[REZAK] == 0;
                st.Talk(new List<Story.Node> {
                    N("Резак", quiet ? "Тихо, чисто, никто ничего не понял. Ты страшный человек, Эхо. Мне нравится." : "Шумно сработал. Половину товара растащили, но Ирода больше нет — и это главное.",
                        C("[Взять деньги]", -1, () => { Q[REZAK] = 3; Reward(quiet ? 1000 : 500, quiet ? 400 : 250, 1, "Тихий подряд"); Save.Write(); })),
                }, look, who);
            }
            else st.Talk(new List<Story.Node> { N("Резак", "Если ещё кого надо будет найти — я буду здесь. Я всегда здесь.", C("Знаю.", -1)) }, look, who);
        }
        void TalkVega(Vector3 look)
        {
            var who = Npc[VEGA];
            string madOpt = Mad >= 6 ? "Кибербезумцы ещё есть?" : MadState == 1 ? "Что с «" + MAD[Mad].name + "»?" : "Есть сведения о кибербезумцах?";
            if (Q[VEGA] == 1)
            {
                st.Talk(new List<Story.Node> { N("Вега", "«" + bountyName + "» ещё ходит по ярусу. Контракт не закроется сам.", C(madOpt, -1, () => TalkVegaMad(look)), C("Иду.", -1)) }, look, who);
                return;
            }
            int pay = 250 + 100 * st.Lvl;
            st.Talk(new List<Story.Node> {
                N("Вега", Qn[VEGA] == 0 ? "Вега. Охочусь на тех, на кого охотиться не положено: на людей, которые сами собирают долги. Хочешь в долю — бери контракт."
                                        : "Закрыто контрактов: " + Qn[VEGA] + ". Неплохо для человека без прошлого. Ещё один?",
                    C("Давай контракт. (" + pay + " кр)", -1, StartBounty), C(madOpt, -1, () => TalkVegaMad(look)), C("Не сейчас.", -1)),
            }, look, who);
        }
        void TalkVegaMad(Vector3 look)
        {
            var who = Npc[VEGA];
            if (MadState == 1) { st.Talk(new List<Story.Node> { N("Вега", "«" + MAD[Mad].name + "» всё ещё на свободе. Каждый час — новые трупы.", C("Иду.", -1)) }, look, who); return; }
            if (Mad >= 6) { st.Talk(new List<Story.Node> { N("Вега", "Список пуст. Новых пока нет — но они появятся. Импланты дешевеют быстрее, чем люди умнеют.", C("Понятно.", -1)) }, look, who); return; }
            var mi = MAD[Mad];
            Action take = () => { StartMadman(); Save.Write(); };
            var nodes = new List<Story.Node>();
            if (Mad == 0)
                nodes.Add(N("Вега", "Кибербезумие. Импланты не сводят с ума сами. С ума сводит момент, когда перестаёшь чувствовать, где кончаешься ты и начинается железо. У меня список из шести таких. Корпорациям плевать, полиция боится. Остаёмся мы.",
                    C("Кто первый?", 1), C("Не сейчас.", -1)));
            nodes.Add(N("Вега", "«" + mi.name + "». " + mi.bio, C("Берусь. (" + mi.pay + " кр)", -1, take), C("Их можно спасти?", nodes.Count + 1), C("Позже.", -1)));
            nodes.Add(N("Вега", "Иногда. Ослабь — и вколи нейроблокатор, пока он на ногах. Будет жить, даже вспомнит своё имя. Заплачу больше — живые свидетели мне полезнее трупов.",
                C("Берусь. (" + mi.pay + " кр)", -1, take), C("Позже.", -1)));
            st.Talk(nodes, look, who);
        }

        // ---------- Действия на месте (F) ----------
        public bool Prompt(Vector3 p, out string text, out Action act)
        {
            text = null; act = null;
            if (MadState == 1 && mad != null && !mad.Dead && mad.Hp < mad.MaxHp * 0.3f && Flat(mad.transform.position, p) < 3.2f)
            {
                var t = mad;
                text = "F — усмирить «" + t.Name + "»: вколоть нейроблокатор";
                act = () => { t.Pacified = true; t.Damage(99999, false, t.Center, Vector3.down); Sfx.I.Play(Sfx.I.hack, 0.7f, 1.3f); Fx.I.Sparks(t.Center, Vector3.up, 20); };
                return true;
            }
            if (Q[WHISPER] == 1)
                for (int k = 0; k < 3; k++)
                    if ((Qn[WHISPER] & (1 << k)) == 0 && Flat(p, P_RELAY[k]) < 2.8f)
                    {
                        int kk = k;
                        text = "F — взломать ретранслятор";
                        act = () =>
                        {
                            Qn[WHISPER] |= 1 << kk;
                            Sfx.I.Play(Sfx.I.hack, 0.8f); if (Exo.I) Exo.I.GlitchT = 0.35f; Fx.I.Sparks(P_RELAY[kk] + Vector3.up * 2, Vector3.up, 24);
                            Enemy.Noise(P_RELAY[kk], 30); st.XpGain(60);
                            int n = RelaysDone();
                            if (n == 3) { Q[WHISPER] = 2; Story.Note("Все ретрансляторы взломаны. Вернись к Шёпот"); }
                            else Story.Note("Ретранслятор взломан (" + n + "/3)");
                            Save.Write();
                        };
                        return true;
                    }
            return false;
        }
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- Обновление ----------
        void Update()
        {
            if (st == null || Menu.Paused || Cut.Playing || Player.I.Dead) return;
            for (int k = 0; k < 3; k++) relayGlow[k].sharedMaterial = (Qn[WHISPER] & (1 << k)) != 0 ? mGrn : (Time.time % 0.5f < 0.25f ? mPink : mVio);
            fare.gameObject.SetActive(Q[SAVA] == 1);
            var drv = Cars.I.Driving;
            // Сава: пассажирка садится, когда такси приземлилось рядом; затем гонка на время
            if (Q[SAVA] == 1 && drv == taxi && Flat(taxi.P, P_FARE) < 8 && taxi.P.y < 1.5f)
            {
                Q[SAVA] = 2; qT = Time.time + FARE_TIME;
                Story.Note("Пассажирка в машине. Ошейник ожил — 55 секунд до западной окраины!");
                Sfx.I.Play(Sfx.I.alarm, 0.5f, 1.3f);
            }
            if (Q[SAVA] == 2)
            {
                if (drv == taxi && Flat(taxi.P, P_FARE_DROP) < 9 && taxi.P.y < 1.5f)
                {
                    Q[SAVA] = 3; Reward(700, 300, 1, "Последний рейс");
                    Story.Note("«Ласточка» теперь твоя"); Save.Write();
                }
                else if (Time.time > qT)
                {
                    Q[SAVA] = 1;
                    Story.Note("Не успели: ошейник подал сигнал, пассажирка выскочила на остановке. Попробуй снова");
                    Sfx.I.Play(Sfx.I.deny, 0.6f);
                }
            }
            // Ник: следующая волна через 3 секунды после зачистки предыдущей
            if (Q[NIKA] == 1 && !Alive(GNika))
            {
                if (qW < Time.time - 100) qW = Time.time + 3;
                if (Time.time >= qW)
                {
                    qW = -1000;
                    if (Qn[NIKA] < 3) NikaWave(Qn[NIKA] + 1);
                    else { Q[NIKA] = 2; Story.Note("Взыскатели отбиты. Поговори с Ником"); Save.Write(); }
                }
            }
            // Резак: охрана подняла тревогу, пока Ирод жив, — бонус за тишину потерян
            if (Q[REZAK] == 1)
            {
                bool alive = irod != null && !irod.Dead;
                if (alive && Qn[REZAK] == 0)
                    foreach (var e in Enemy.All)
                        if (e.Group == GIrod && !e.Dead && e.State == 2) { Qn[REZAK] = 1; Story.Note("Охрана Ирода подняла тревогу — бонус за тишину потерян"); break; }
                if (!alive) { Q[REZAK] = 2; Story.Note("Ирод устранён. Вернись к Резаку"); Save.Write(); }
            }
            // Кибербезумец: усмирён или убит
            if (MadState == 1)
            {
                if (mad == null) MadState = 0;
                else if (mad.Dead)
                {
                    var mi = MAD[Mad];
                    bool calm = mad.Pacified;
                    int pay = calm ? mi.pay * 3 / 2 : mi.pay;
                    mad.Group = 0; mad = null;
                    st.Money += pay; st.XpGain(calm ? 400 : 300); if (calm) st.Rep++;
                    Story.Note(calm ? "«" + mi.name + "» усмирён и будет жить: +" + pay + " кр, репутация +1" : "«" + mi.name + "» уничтожен: +" + pay + " кр");
                    Story.Note(Mad < 5 ? "Вега ждёт: у неё есть сведения о следующем" : "Список Веги закрыт: все шесть кибербезумцев остановлены");
                    Sfx.I.Play(Sfx.I.pickup, 0.8f, 0.6f);
                    Mad++; MadState = 0;
                    Save.Write();
                }
            }
            // Вега: контракт закрыт, когда цель мертва
            if (Q[VEGA] == 1 && (bounty == null || bounty.Dead))
            {
                Q[VEGA] = 0; Qn[VEGA]++;
                Reward(250 + 100 * st.Lvl, 120, Qn[VEGA] % 5 == 0 ? 1 : 0, "контракт «" + bountyName + "»");
                bounty = null;
                Save.Write();
            }
        }
        static bool Alive(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return true; return false; }

        public void Markers(List<Story.Marker> m)
        {
            var qc = new Color(0.47f, 0.9f, 1f); var red = new Color(1f, 0.3f, 0.3f); var pink = new Color(1f, 0.3f, 0.8f); var yel = new Color(1f, 0.85f, 0.25f);
            if (Q[WHISPER] == 1) for (int k = 0; k < 3; k++) if ((Qn[WHISPER] & (1 << k)) == 0) m.Add(new Story.Marker { p = P_RELAY[k], c = qc, name = "Ретранслятор" });
            bool inTaxi = Cars.I.Driving == taxi;
            if (Q[SAVA] == 1) m.Add(new Story.Marker { p = inTaxi ? P_FARE : taxi.P, c = qc, name = inTaxi ? "Пассажирка" : "Такси «Ласточка»" });
            if (Q[SAVA] == 2) m.Add(new Story.Marker { p = P_FARE_DROP, c = yel, name = "Глушилка · " + Mathf.CeilToInt(Mathf.Max(0, FareLeft)) + " с" });
            if (Q[NIKA] == 1) m.Add(new Story.Marker { p = P_NIKA, c = red, name = "Защити Ника" });
            if (Q[REZAK] == 1 && irod != null && !irod.Dead) m.Add(new Story.Marker { p = irod.transform.position, c = qc, name = "Ирод" });
            if (MadState == 1 && mad != null && !mad.Dead) m.Add(new Story.Marker { p = mad.transform.position, c = pink, name = "Кибербезумец" });
            if (Q[VEGA] == 1 && bounty != null && !bounty.Dead) m.Add(new Story.Marker { p = bounty.transform.position, c = red, name = "Контракт" });
            // персонажи, у которых есть что сказать
            for (int i = 0; i < 5; i++)
            {
                bool ready = Q[i] == 0 || (Q[i] == 2 && i != SAVA);
                if (i == VEGA) ready = Q[i] == 0 || (MadState == 0 && Mad < 6);
                if (ready && Open(i)) m.Add(new Story.Marker { p = GIVER_POS[i], c = new Color(0.9f, 0.9f, 1f), name = GIVER[i] });
            }
        }
        // Для журнала.
        public List<(string text, bool done)> Journal()
        {
            var l = new List<(string, bool)>();
            string[] state = {
                Q[WHISPER] == 1 ? "взломано " + RelaysDone() + "/3 ретрансляторов" : Q[WHISPER] == 2 ? "вернись к Шёпот" : "",
                Q[SAVA] >= 1 && Q[SAVA] < 3 ? "довези пассажирку на «Ласточке»" : "",
                Q[NIKA] == 1 ? "волна " + Qn[NIKA] + " из 3" : Q[NIKA] == 2 ? "поговори с Ником" : "",
                Q[REZAK] == 1 ? "устрани Ирода" + (Qn[REZAK] == 0 ? " тихо" : "") : Q[REZAK] == 2 ? "вернись к Резаку" : "",
                Q[VEGA] == 1 ? "цель «" + bountyName + "»" : "контрактов закрыто: " + Qn[VEGA],
            };
            for (int i = 0; i < 5; i++)
            {
                if (i != VEGA && Q[i] == 0) continue;
                if (i == VEGA && Q[i] == 0 && Qn[i] == 0) continue;
                bool done = i != VEGA && Q[i] == 3;
                l.Add((GIVER[i] + ": «" + NAME[i] + "»" + (done ? " — выполнено" : " — " + state[i]), done));
            }
            if (Mad > 0 || MadState == 1) l.Add(("Кибербезумцы Веги: остановлено " + Mad + " из 6" + (MadState == 1 ? " · охота на «" + MAD[Mad].name + "»" : ""), Mad >= 6));
            return l;
        }
        // Тесты.
        public void TestStartMad(int k) { Mad = k; StartMadman(); }
        public Enemy TestMad => mad;
        public void TestTake(int q) { if (q == WHISPER) { Q[q] = 1; SpawnRelayGuards(); } else if (q == NIKA) { Q[q] = 1; NikaWave(1); } else if (q == REZAK) { Q[q] = 1; SpawnIrod(); } else if (q == VEGA) StartBounty(); else Q[q] = 1; }
    }
}
