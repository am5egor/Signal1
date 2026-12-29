using System;
using System.Collections;
using UnityEngine;

namespace Signal
{
    // Сквозная проверка сюжета (тесты 159 — «Сын улиц» и акт II, 160 — «Корпорат»): проходит все этапы по порядку
    // через те же подсказки «F» и диалоги, что и игрок, и пробует нарушить порядок. Итог — SIGNAL PLAY RESULT в логе.
    public class PlayTest : MonoBehaviour
    {
        public static bool Done;
        int fails, n;
        Story st; Player pl;

        public void Begin(bool corp) { st = Story.I; pl = Player.I; pl.God = true; Done = false; StartCoroutine(corp ? CorpRun() : StreetRun()); }

        void Check(string what, bool ok) { n++; if (!ok) fails++; Debug.Log("SIGNAL PLAY " + (ok ? "ok   " : "FAIL ") + what + " | stage=" + (Corp.On ? Corp.I.Stage : st.Stage) + " act=" + Act2.I.Act); }
        void Finish() { Debug.Log("SIGNAL PLAY RESULT checks=" + n + " fails=" + fails); Done = true; }

        void Go(Vector3 p) { pl.Teleport(new Vector3(p.x, p.y + 0.2f, p.z), 0); }
        IEnumerator Settle(int k = 6)
        {
            for (int i = 0; i < k; i++) yield return null;
            for (int i = 0; i < 40 && Cut.Playing; i++) { Cut.I.Seek(99, 999); yield return null; yield return null; }
            yield return null;
        }
        // Подойти, нажать F, пройти разговор: выбираем ответ с текстом want, иначе последний.
        IEnumerator Use(Vector3 p, string want = null)
        {
            Go(p); yield return Settle();
            st.TestPrompt(); yield return null;
            for (int i = 0; i < 30 && st.InDialog; i++)
            {
                var v = st.Visible; int k = v.Count - 1;
                if (want != null) for (int c = 0; c < v.Count; c++) if (v[c].text.Contains(want)) k = c;
                st.DlgT = 999; st.Choose(k); yield return null;
            }
            yield return Settle();
        }
        IEnumerator Talk(Person who, string want = null) => Use(who.transform.position + new Vector3(0.6f, 0, 0.6f), want);
        IEnumerator Kill(int g)
        {
            for (int i = 0; i < 200 && Alive(g); i++)
            {
                foreach (var e in Enemy.All.ToArray()) if (e.Group == g && !e.Dead) e.Damage(99999, false, e.Center, Vector3.down);
                yield return null;
            }
            yield return Settle();
        }
        static bool Alive(int g) { foreach (var e in Enemy.All) if (e.Group == g && !e.Dead) return true; return false; }
        bool Marker(string name) { foreach (var m in st.Markers()) if (m.name == name) return true; return false; }
        string Side() { string s = ""; foreach (var g in Quests.GIVER) if (Marker(g)) s += g + " "; return s.Trim(); }
        IEnumerator Prompt(Vector3 p) { Go(p); yield return Settle(); }

        IEnumerator StreetRun()
        {
            var P = People.I; var Q = Quests.I;
            st.NewGame(false); yield return Settle();
            // разговор — с ближайшим, даже если рядом стоит сюжетный персонаж
            Debug.Log("SIGNAL PLAY NPC Вега—Артур " + Vector3.Distance(Q.Npc[4].transform.position, P.Barge.transform.position).ToString("0.0") + " м");
            Vector3 vega = Q.Npc[4].transform.position; Q.Npc[4].transform.position = P.Barge.transform.position + new Vector3(0, 0, 2.5f);
            Check("отвечает ближайший персонаж", P.NearNpc(Q.Npc[4].transform.position + new Vector3(0.6f, 0, 0.6f)) == Q.Npc[4] && P.NearNpc(P.Barge.transform.position) == P.Barge);
            Q.Npc[4].transform.position = vega;
            // глава 1: ничего нельзя начать раньше Марты
            yield return Talk(P.Barge); Check("Артур до Марты не двигает сюжет", st.Stage == 0);
            yield return Talk(P.Caliber); Check("Калибр до Марты не торгует", !st.InShop);
            for (int i = 0; i < 5; i++) yield return Talk(Q.Npc[i]);
            Check("побочные до Марты закрыты", Q.Q[0] + Q.Q[1] + Q.Q[2] + Q.Q[3] + Q.Q[4] == 0 && Side() == "");
            Check("целей заказов на старте нет", !Alive(10) && !Alive(11) && !Alive(12));
            Check("сюжетные персонажи неуязвимы", !P.Killable(P.Marta) && !P.Killable(P.Barge) && !P.Killable(P.Caliber) && !P.Killable(Q.Npc[0]));
            yield return Prompt(Story.P_CRATE); Check("контейнер раньше времени не взять", st.Prompt == null);
            yield return Talk(P.Marta); Check("Марта → искать Артура", st.Stage == 1 && pl.Has[0]);
            yield return Prompt(Story.P_BEACON); Check("маяк до Артура молчит", st.Prompt == null);
            for (int i = 0; i < 5; i++) yield return Talk(Q.Npc[i]);
            Check("побочные в главе 1 закрыты", Q.Q[0] + Q.Q[1] + Q.Q[2] + Q.Q[3] + Q.Q[4] == 0 && Side() == "");
            // глава 2
            yield return Talk(P.Barge); Check("Артур → контейнер", st.Stage == 2);
            Check("глава 2 открыла Саву и Резака: " + Side(), Side() == "Сава Резак" && Alive(10) && Alive(11) && Alive(12));
            yield return Prompt(Story.P_SUBTERM); Check("ретранслятор раньше времени не взломать", st.Prompt == null);
            // тайна: маяк → «Атлант» → Молох
            yield return Use(Story.P_BEACON); Check("маяк дал протокол", st.Secret == 1);
            yield return Use(Exo.P_EXO + new Vector3(3, 0, 0)); Check("«Атлант» забран", st.Secret == 2 && Exo.I.Owned);
            for (float t = 0; t < 40 && !(Boss.I.Stage == 2 && Boss.I.Mol != null && Boss.I.Mol.Landed); t += Time.unscaledDeltaTime) yield return null;
            yield return Settle();
            Check("Молох прилетел за «Атлантом»", Boss.I.Stage == 2);
            for (int i = 0; i < 300 && Boss.I.Stage == 2; i++) { Boss.I.Mol.Damage(99999, false, Boss.I.Mol.Center, Vector3.down); yield return null; }
            Check("Молох побеждён", Boss.I.Stage == 3);
            if (Boss.I.Stage == 3) { Boss.I.TakeBody(); yield return Settle(); }
            Check("корпус Молоха забран", Exo.I.Owned2);
            if (Exo.I.Worn) Exo.I.Toggle();
            yield return Use(Story.P_CRATE); Check("контейнер взят", st.Stage == 3);
            // глава 3
            yield return Talk(P.Barge); Check("Артур → ретранслятор", st.Stage == 4 && pl.Has[1]);
            Check("глава 3 открыла Шёпот и Ника: " + Side(), Side() == "Шёпот Сава Ник Резак");
            yield return Use(Story.P_SUBTERM); Check("ключ записан", st.Stage == 5);
            yield return Talk(P.Barge); Check("Артур не перескакивает через Марту", st.Stage == 5);
            yield return Prompt(new Vector3(510, 0, 500)); Check("Коллектор раньше времени не появляется", st.Stage == 5 && !Alive(4));
            yield return Talk(P.Marta); Check("Марта → архив", st.Stage == 6);
            // глава 4
            Check("глава 4 открыла Вегу: " + Side(), Side() == "Шёпот Сава Ник Резак Вега");
            yield return Prompt(new Vector3(510, 0, 500)); Check("бой с Коллектором", st.Stage == 7 && Alive(4));
            yield return Prompt(Story.P_HTERM); Check("терминал закрыт, пока жив Коллектор", st.Prompt == null);
            yield return Kill(4); Check("Коллектор побеждён", st.Stage == 8);
            yield return Use(Story.P_HTERM, "Стереть реестр"); yield return Settle(); Check("концовка «Чужое»", st.Stage == 9 && st.Ending == 1 && Act2.I.Act == 1);
            // акт II
            yield return Talk(P.Barge, "после архива"); Check("акт II: чистильщики", Act2.I.Act == 2);
            yield return Kill(Act2.G1); Check("чистильщики остановлены", Act2.I.Act == 3);
            yield return Talk(P.Barge, "после архива"); Check("акт II: ликвидатор", Act2.I.Act == 4);
            yield return Kill(Act2.G2); Check("Сорель побеждён", Act2.I.Act == 5);
            yield return Talk(P.Barge, "после архива"); Check("акт II: совет", Act2.I.Act == 6);
            yield return Kill(Act2.G3); yield return Settle(); Check("акт II завершён", Act2.I.Act == 7 && Story.ChapterName(st.Stage, Act2.I.Act) == "Эпилог");
            Finish();
        }

        IEnumerator CorpRun()
        {
            var c = Corp.I;
            st.NewGame(false, true); yield return Settle();
            Person weiss = People.I.Extra[0], lisa = People.I.Extra[1];
            Check("старт: калибровка, логово пусто", c.Stage == 0 && Alive(30) && !Alive(10));
            yield return Talk(lisa); yield return Talk(weiss, "Понял"); Check("Лиса и Вейс не перескакивают калибровку", c.Stage == 0);
            yield return Kill(30); Check("калибровка пройдена", c.Stage == 1);
            yield return Talk(weiss); Check("Вейс → «Ржавые»", c.Stage == 2 && Alive(10));
            yield return Kill(10); Check("логово зачищено", c.Stage == 3);
            yield return Prompt(Corp.P_CLINIC); Check("терминал клиники раньше Лисы закрыт", st.Prompt == null);
            yield return Talk(weiss); Check("Вейс → Лиса", c.Stage == 4);
            yield return Talk(lisa); Check("Лиса → клиника", c.Stage == 5 && !Alive(31));
            yield return Use(Corp.P_CLINIC); Check("терминал → Эхо", c.Stage == 6 && Alive(31));
            yield return Kill(31); Check("Эхо перехвачен", c.Stage == 7);
            yield return Talk(weiss); yield return Settle(); Check("концовка «Взыскатель»", c.Stage == 8);
            // контракт: Хирург появляется вместе с контрактом и не засчитывается сам
            yield return Talk(weiss, "Есть контракты"); // последний ответ — «Не сейчас»
            Go(weiss.transform.position + new Vector3(0.6f, 0, 0.6f)); yield return Settle(); st.TestPrompt(); yield return null;
            foreach (var w in new[] { "контракты", "Хирург", "Берусь" })
            {
                if (!st.InDialog) break;
                var v = st.Visible; int k = v.FindIndex(x => x.text.Contains(w));
                st.DlgT = 999; st.Choose(k); yield return null;
            }
            yield return Settle(); Check("контракт «Хирург» взят, цель на месте", c.Ctr[0] == 1 && Alive(11));
            yield return Kill(11); Check("контракт закрыт", c.Ctr[0] == 2);
            Finish();
        }
    }
}
