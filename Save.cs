using System;
using System.IO;
using UnityEngine;

namespace Signal
{
    // Сохранение игры в JSON (как save.dat в C++: этап, заказы, секрет, статы, оружие, импланты, каркасы, позиция).
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string savedAt;
        public int stage, secret, money, rep, lvl, xp, attrPts, kills;
        public int[] gig = new int[3], attr = new int[5];
        public bool[] cw = new bool[10];
        public float x, y, z, yaw, hp;
        public bool[] has = new bool[5];
        public int[] mag = new int[5], reserve = new int[5], mods = new int[4], paint = new int[5], charm = new int[5];
        public int weapon, stims;
        public bool exo, exo2, worn; public float exoE; public int frame;
        public int boss;
        public int[] q = new int[5], qn = new int[5];
        public int mad, ramBonus, nades;
        public int ending = -1, act2;
        public bool[] perk = new bool[12]; public int perkPts, parts; public int[] upg = new int[3];
        public bool corp; public int corpStage; public int[] corpCtr = new int[3]; // режим «Корпорат», его задание и контракты совета
    }

    public static class Save
    {
        public static bool Disabled; // тестовые прогоны не трогают сохранение игрока
        public static string Override; // тест сохранения пишет в свой файл
        public static string PathFile => Override ?? System.IO.Path.Combine(Application.persistentDataPath, "save.json");
        public static bool Exists => File.Exists(PathFile);
        public static string Info
        {
            get
            {
                try { var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile)); return d.savedAt + " · " + (d.corp ? "Корпорат · " + (d.corpStage >= 8 ? "свободная игра" : "задание " + (d.corpStage + 1) + " из 8") : "Сын улиц · " + Story.ChapterName(d.stage, d.act2)) + " · ур. " + d.lvl; }
                catch { return ""; }
            }
        }
        public static bool Write()
        {
            if (Disabled) return false;
            var st = Story.I; var pl = Player.I; var ex = Exo.I;
            if (st == null || pl == null || pl.Dead || Cut.Playing) return false;
            var d = new SaveData
            {
                savedAt = DateTime.Now.ToString("dd.MM HH:mm"),
                stage = st.Stage, secret = st.Secret, money = st.Money, rep = st.Rep, lvl = st.Lvl, xp = st.Xp, attrPts = st.AttrPts, kills = st.Kills,
                hp = pl.Hp, yaw = pl.Yaw, weapon = pl.Weapon, stims = pl.Stims,
                exo = ex.Owned, exo2 = ex.Owned2, worn = ex.Worn, exoE = ex.E, frame = ex.Frame,
                boss = Boss.I.Stage >= 3 ? 4 : 0,
                mad = Quests.I.Mad, ramBonus = Hack.I.RamBonus, nades = pl.Nades, ending = st.Ending, act2 = Act2.I.Act, perkPts = st.PerkPts, parts = ex.Parts,
                corp = Corp.On, corpStage = Corp.I != null ? Corp.I.Stage : 0,
                corpCtr = Corp.I != null ? (int[])Corp.I.Ctr.Clone() : new int[3],
            };
            Array.Copy(st.Perk, d.perk, 12); Array.Copy(ex.Upg, d.upg, 3);
            Array.Copy(Quests.I.Q, d.q, 5); Array.Copy(Quests.I.Qn, d.qn, 5);
            Array.Copy(st.Gig, d.gig, 3); Array.Copy(st.Attr, d.attr, 5); Array.Copy(st.Cw, d.cw, st.Cw.Length);
            Array.Copy(pl.Has, d.has, 5); Array.Copy(pl.Mag, d.mag, 5); Array.Copy(pl.Reserve, d.reserve, 5); Array.Copy(pl.Mods, d.mods, 4); Array.Copy(pl.Paint, d.paint, 5); Array.Copy(pl.Charm, d.charm, 5);
            // в машине или в воздухе — сохраняемся на земле рядом
            Vector3 p = Cars.I.Driving != null ? Cars.I.Driving.P : pl.transform.position;
            if (Physics.Raycast(p + Vector3.up * 2, Vector3.down, out var h, 300, Enemy.WorldMask)) p.y = h.point.y;
            d.x = p.x; d.y = p.y + 0.2f; d.z = p.z;
            try { File.WriteAllText(PathFile, JsonUtility.ToJson(d, true)); }
            catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); return false; }
            Hud.I?.Saved();
            return true;
        }

        // Загрузка в уже построенный мир (сразу после запуска, из главного меню).
        public static bool Read()
        {
            if (!Exists) return false;
            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile)); } catch { return false; }
            if (d == null || d.version != 1) return false;
            var st = Story.I; var pl = Player.I; var ex = Exo.I;
            Corp.On = d.corp; if (Corp.I != null) { Corp.I.Stage = d.corpStage; if (d.corpCtr != null) Array.Copy(d.corpCtr, Corp.I.Ctr, Math.Min(d.corpCtr.Length, Corp.I.Ctr.Length)); }
            st.Stage = d.stage; st.Secret = d.secret; st.Money = d.money; st.Rep = d.rep; st.Lvl = Mathf.Max(1, d.lvl); st.Xp = d.xp; st.AttrPts = d.attrPts; st.Kills = d.kills;
            Array.Copy(d.gig, st.Gig, 3); Array.Copy(d.attr, st.Attr, 5); if (d.cw != null) Array.Copy(d.cw, st.Cw, Math.Min(d.cw.Length, st.Cw.Length)); // старые сохранения — 6 имплантов
            for (int i = 0; i < 3; i++) if (st.Gig[i] == 1) st.Gig[i] = 0; // начатый заказ — заново
            Array.Copy(d.has, pl.Has, Math.Min(5, d.has.Length)); Array.Copy(d.mag, pl.Mag, Math.Min(5, d.mag.Length)); Array.Copy(d.reserve, pl.Reserve, Math.Min(5, d.reserve.Length));
            if (d.mods != null) Array.Copy(d.mods, pl.Mods, Math.Min(4, d.mods.Length)); pl.ApplyMods();
            if (d.paint != null) Array.Copy(d.paint, pl.Paint, Math.Min(5, d.paint.Length)); if (d.charm != null) Array.Copy(d.charm, pl.Charm, Math.Min(5, d.charm.Length)); pl.ApplyLooks();
            pl.Stims = d.stims; pl.Weapon = Mathf.Clamp(d.weapon, 0, 4); pl.Nades = d.nades;
            if (d.q != null && d.q.Length == 5) { Array.Copy(d.q, Quests.I.Q, 5); Array.Copy(d.qn, Quests.I.Qn, 5); }
            Quests.I.Mad = d.mad; Hack.I.RamBonus = d.ramBonus; st.Ending = d.ending; Act2.I.Act = d.act2; st.PerkPts = d.perkPts; ex.Parts = d.parts;
            if (d.perk != null && d.perk.Length == 12) Array.Copy(d.perk, st.Perk, 12); if (d.upg != null && d.upg.Length == 3) Array.Copy(d.upg, ex.Upg, 3);
            st.Recalc();
            pl.Hp = Mathf.Clamp(d.hp, 30, pl.MaxHp);
            pl.Teleport(new Vector3(d.x, d.y, d.z), d.yaw);
            pl.ShowGun();
            if (d.exo) { ex.Owned = true; ex.HideCradle(); ex.E = Mathf.Clamp(d.exoE, 1, 100); }
            if (d.exo2) { ex.Owned2 = true; ex.Frame = d.frame & 1; Boss.I.Stage = 4; }
            if (d.exo && d.worn) ex.Toggle();
            st.AfterLoad();
            return true;
        }
    }
}
