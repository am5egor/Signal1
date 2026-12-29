using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Второй акт «Пепел архива»: после концовки «Гелиос» отвечает. Артур даёт три задания,
    // реплики и последствия зависят от выбора в архиве (Story.Ending: 0 своё, 1 чужое, 2 остаточный сигнал).
    public class Act2 : MonoBehaviour
    {
        public static Act2 I;
        public int Act; // 0 нет, 1 предложено, 2/4/6 — задание идёт, 3/5 — выполнено, 7 — акт завершён
        static readonly Vector3 P_M1 = new Vector3(510, 0, 82), P_M2 = new Vector3(452, 0, 336), P_M3 = new Vector3(510, 0, 512);
        public const int G1 = 70, G2 = 71, G3 = 72;
        Spawner sp; Story st;
        Enemy hunter;
        float hunterT = 300;

        public void Setup(Spawner s) { I = this; sp = s; st = Story.I; }
        int End => Mathf.Max(0, st.Ending);

        public string Objective
        {
            get
            {
                switch (Act)
                {
                    case 1: return "Акт II: поговори с Артуром";
                    case 2: return "Акт II: «Чистильщики» — останови зачистку на подстанции";
                    case 3: return "Акт II: вернись к Артуру";
                    case 4: return "Акт II: «Ликвидатор» — найди Сореля у восточного склада";
                    case 5: return "Акт II: вернись к Артуру";
                    case 6: return "Акт II: «Совет директоров» — пробейся в башню «Гелиоса»";
                    default: return null;
                }
            }
        }
        // Для журнала: по строке на каждый шаг акта (индекс — Act).
        public static readonly string[] LOG = {
            "", "Артур зовёт в бар: «Гелиос» отвечает на ту ночь.",
            "«Чистильщики» жгут резервные копии архива на старой подстанции.",
            "Копии архива спасены.",
            "По следу вышел ликвидатор Сорель. Он ждёт у восточного склада.",
            "Сорель мёртв.",
            "Совет директоров собрался в башне «Гелиоса».",
            "Совет распущен. Город сам решает, что ему помнить.",
        };
        public Vector3? Pos
        {
            get
            {
                switch (Act)
                {
                    case 1: case 3: case 5: return Story.P_FIXER;
                    case 2: return P_M1;
                    case 4: return hunter != null && !hunter.Dead ? hunter.transform.position : P_M2;
                    case 6: return P_M3;
                    default: return null;
                }
            }
        }

        public void AfterEnding() { if (Act == 0) { Act = 1; Story.Note("Город гудит после той ночи. Артур хочет поговорить"); } }
        public void AfterLoad() { if (Act == 2) SpawnM1(); if (Act == 4) SpawnM2(); if (Act == 6) SpawnM3(); }

        void SpawnM1()
        {
            var c = P_M1;
            for (int k = 0; k < 5; k++) sp.Sp(EType.Guard, c.x - 8 + k * 4, c.z + (k % 2) * 6, G1);
            sp.Sp(EType.Elite, c.x, c.z + 10, G1).Name = "Старший чистильщик";
            sp.Sp(EType.Drone, c.x - 6, c.z + 4, G1, 4); sp.Sp(EType.Drone, c.x + 6, c.z + 4, G1, 4);
        }
        void SpawnM2()
        {
            var c = P_M2;
            hunter = sp.Sp(EType.Elite, c.x, c.z, G2); hunter.Name = "Ликвидатор Сорель"; hunter.Hp = hunter.MaxHp = hunter.MaxHp * 4;
            for (int k = 0; k < 4; k++) sp.Sp(EType.Drone, c.x + Mathf.Cos(k * 1.57f) * 6, c.z + Mathf.Sin(k * 1.57f) * 6, G2, 4);
            sp.Sp(EType.Guard, c.x - 5, c.z - 4, G2); sp.Sp(EType.Guard, c.x + 5, c.z - 4, G2);
        }
        void SpawnM3()
        {
            var c = P_M3;
            for (int k = 0; k < 3; k++) sp.Sp(EType.Elite, c.x - 8 + k * 8, c.z + 4, G3);
            for (int k = 0; k < 4; k++) sp.Sp(EType.Guard, c.x - 12 + k * 8, c.z - 6, G3);
            sp.Sp(EType.Turret, c.x - 10, c.z + 10, G3); sp.Sp(EType.Turret, c.x + 10, c.z + 10, G3);
        }

        static Story.Choice C(string t, int n, System.Action f = null) => new Story.Choice(t, n, f);
        static Story.Node N(string t, params Story.Choice[] c) => new Story.Node("Артур", t, c);
        public bool HasTalk => Act == 1 || Act == 3 || Act == 5 || Act == 7;
        public void Talk()
        {
            var look = Story.P_FIXER + Vector3.up * 1.8f; var who = People.I.Barge;
            string[] open = {
                "Ты вернул себе память — и «Гелиос» это заметил. Залог, выданный владельцу, для них не возврат, а утечка. Они начали чистить хвосты.",
                "Полгорода вспомнило себя. «Гелиос» в бешенстве: реестр не вернуть, а люди помнят, кто им должен на самом деле. Они пытаются стереть копии.",
                "Башня до сих пор тёмная. «Гелиос» ослеп — и от этого злее. Они ищут, кто расщепил канал. Ищут тебя.",
            };
            if (Act == 1)
                st.Talk(new List<Story.Node> {
                    N(open[End], C("Что они делают?", 1)),
                    N("На старой подстанции их люди жгут резервные копии архива. Там память тех, кого ещё не вернули. Сгорит — не вернёт никто и никогда.",
                        C("Еду.", -1, () => { Act = 2; SpawnM1(); Story.Note("АКТ II: «Чистильщики» — останови зачистку на подстанции"); Save.Write(); })),
                }, look, who);
            else if (Act == 3)
                st.Talk(new List<Story.Node> {
                    N("Копии целы. Теперь «Гелиос» знает, кто им мешает. За тобой выслали Сореля — ликвидатора, который ещё ни разу не возвращался без головы.", C("Где он?", 1)),
                    N("Засел на восточном складе с дронами. Он будет ждать, что ты придёшь. Приди.",
                        C("Приду.", -1, () => { Act = 4; SpawnM2(); Story.Note("АКТ II: «Ликвидатор» — Сорель ждёт у восточного склада"); Save.Write(); })),
                }, look, who);
            else if (Act == 5)
                st.Talk(new List<Story.Node> {
                    N("Сореля больше нет. Совет директоров «Гелиоса» собрался в башне — решают, как переписать город заново. Последний раз они это решают.", C("Иду в башню.", -1, () => { Act = 6; SpawnM3(); Story.Note("АКТ II: «Совет директоров» — пробейся в башню"); Save.Write(); })),
                }, look, who);
            else
                st.Talk(new List<Story.Node> { N(End == 0 ? "Ты своё вернул. Ты снова меня помнишь, а мне большего и не надо." : End == 1 ? "Ник зовёт меня папой. Каждое утро. Я каждое утро удивляюсь." : "Над башней видно звёзды. Привыкаю.", C("Бывай, Артур.", -1)) }, look, who);
        }

        static bool Alive(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return true; return false; }
        void Update()
        {
            if (st == null || Menu.Paused || Cut.Playing) return;
            if (st.Stage >= 9 && Act == 0 && st.Ending >= 0) AfterEnding();
            if (Act == 2 && !Alive(G1)) { Act = 3; st.Money += 1500; st.XpGain(400); st.Rep++; Story.Note("ЗАДАНИЕ ВЫПОЛНЕНО: копии архива спасены (+1500 кр). Вернись к Артуру"); Save.Write(); }
            if (Act == 4 && hunter != null && hunter.Dead) { Act = 5; st.Money += 2500; st.XpGain(600); st.Rep++; Story.Note("ЗАДАНИЕ ВЫПОЛНЕНО: Ликвидатор Сорель мёртв (+2500 кр). Вернись к Артуру"); Save.Write(); }
            if (Act == 6 && !Alive(G3)) { Act = 7; Finale(); }
            // «Чужое»: пока акт не закончен, по следу ходят охотники «Гелиоса»
            if (st.Ending == 1 && Act >= 1 && Act < 7 && Wanted.I.Level == 0)
            {
                hunterT -= Time.deltaTime;
                if (hunterT <= 0) { hunterT = Random.Range(360f, 540f); Story.Note("Охотники «Гелиоса» вышли на твой след"); Wanted.I.Add(); Wanted.I.Add(); }
            }
        }
        void Finale()
        {
            string[] l = {
                "Совет распущен. Башня снова светится — но теперь у неё нет права держать чужую память. Ты помнишь всё. Город — почти всё.",
                "Совет распущен. Над Меридианом встаёт утро, в которое никто никому не должен. Даже ты — себе.",
                "Совет распущен. Последний сервер «Гелиоса» гаснет, и остаточный сигнал наконец замолкает. Ему больше не нужно звать на помощь.",
            };
            Cut.I.Play(new List<Cut.Shot> {
                Cut.Shot.Black(6, "ГЕЛИОС КРЕДИТ", "СОВЕТ ДИРЕКТОРОВ: КВОРУМ ОТСУТСТВУЕТ. РЕЕСТР: НЕДОСТУПЕН. ДОЛЖНИК № 7731: СТАТУС НЕ ОПРЕДЕЛЁН.", Cut.FX_GLITCH),
                new Cut.Shot(9, new Vector3(505, 168, 505), new Vector3(300, 20, 300), new Vector3(470, 175, 470), new Vector3(300, 30, 300), "", l[End], Cut.FX_FADEIN),
                Cut.Shot.Black(5, "", "АКТ II ЗАВЕРШЁН: «ПЕПЕЛ АРХИВА»"),
            }, () => { st.Money += 5000; st.Rep += 3; st.XpGain(1000); Story.Note("Акт II завершён: +5000 кр, репутация +3"); Save.Write(); });
        }
        public void Markers(List<Story.Marker> m) { }
        public void TestStart(int act, int ending) { st.Ending = ending; Act = act; if (act == 2) SpawnM1(); if (act == 4) SpawnM2(); if (act == 6) SpawnM3(); }
    }
}
