using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Квартира Эхо: дверь на улице рядом с клиникой ведёт в маленькую комнату (она построена отдельно, под городом).
    // Кровать — поспать до утра и сохраниться; терминал — журнал; полка трофеев растёт по мере прохождения.
    public class Home : MonoBehaviour
    {
        public static Home I;
        public static readonly Vector3 DOOR = new Vector3(283.6f, 0, 283), DOOR_OUT = new Vector3(282.2f, 0.2f, 283);
        static readonly Vector3 O = new Vector3(280, -60, 280); // угол комнаты
        public Vector3 Inside => O + new Vector3(2.2f, 0.2f, 3.5f);
        public bool IsInside => Player.I.transform.position.y < -30;
        GameObject tMolokh, tCollector, tKey, tKatana, tAtlas; Transform tags; readonly GameObject[] rack = new GameObject[4];

        static Transform B(Transform p, Material m, Vector3 pos, Vector3 size, PrimitiveType pt = PrimitiveType.Cube) => Body.Part(p, m, pos, size, pt);
        static void Wall(Transform p, Material m, Vector3 pos, Vector3 size) { var t = B(p, m, pos, size); var c = t.gameObject.AddComponent<BoxCollider>(); }

        public void Setup()
        {
            I = this;
            // дверь на улице
            var d = new GameObject("HomeDoor").transform; d.SetParent(transform, false); d.position = DOOR;
            B(d, Mats.Plain(new Color32(30, 32, 40, 255), 0.6f, 0.7f), new Vector3(0, 1.1f, 0), new Vector3(0.12f, 2.2f, 1.2f));
            B(d, Mats.Neon(new Color32(70, 255, 140, 255), 12), new Vector3(-0.07f, 2.3f, 0), new Vector3(0.02f, 0.05f, 1.3f));
            B(d, Mats.Neon(new Color32(70, 255, 140, 255), 18), new Vector3(-0.07f, 1.1f, 0.45f), new Vector3(0.02f, 0.12f, 0.06f));
            // комната
            var r = new GameObject("Apartment").transform; r.SetParent(transform, false); r.position = O;
            var wall = Mats.Plain(new Color32(52, 50, 58, 255), 0.35f, 0); var floor = Mats.Plain(new Color32(44, 34, 30, 255), 0.55f, 0); var dk = Mats.DarkMetal;
            Wall(r, floor, new Vector3(4.5f, -0.1f, 3.5f), new Vector3(9, 0.2f, 7));
            Wall(r, wall, new Vector3(4.5f, 3.3f, 3.5f), new Vector3(9, 0.2f, 7));
            Wall(r, wall, new Vector3(-0.1f, 1.6f, 3.5f), new Vector3(0.2f, 3.4f, 7));
            Wall(r, wall, new Vector3(9.1f, 1.6f, 3.5f), new Vector3(0.2f, 3.4f, 7));
            Wall(r, wall, new Vector3(4.5f, 1.6f, -0.1f), new Vector3(9, 3.4f, 0.2f));
            Wall(r, wall, new Vector3(4.5f, 1.6f, 7.1f), new Vector3(9, 3.4f, 0.2f));
            // окно на ночной город: тёмное стекло, за ним силуэты домов с огнями
            B(r, Mats.Plain(new Color32(6, 8, 18, 255), 0.95f, 0), new Vector3(4.5f, 1.8f, 7.0f), new Vector3(4, 1.8f, 0.02f));
            var rnd = new System.Random(7);
            for (int k = 0; k < 9; k++)
            {
                float x = 2.7f + k * 0.42f, h = 0.4f + (float)rnd.NextDouble() * 1.2f;
                B(r, Mats.Plain(new Color32(14, 12, 24, 255), 0.5f, 0), new Vector3(x, 0.9f + h / 2, 6.99f), new Vector3(0.38f, h, 0.01f));
                for (int w = 0; w < 6; w++) if (rnd.NextDouble() < 0.5) B(r, Mats.Neon(rnd.NextDouble() < 0.7 ? new Color32(255, 200, 120, 255) : new Color32(255, 45, 150, 255), 4), new Vector3(x - 0.1f + (w % 2) * 0.2f, 1.0f + (w / 2) * 0.3f, 6.98f), new Vector3(0.06f, 0.06f, 0.005f));
            }
            B(r, dk, new Vector3(4.5f, 2.72f, 6.95f), new Vector3(4.1f, 0.06f, 0.1f)); B(r, dk, new Vector3(4.5f, 0.88f, 6.95f), new Vector3(4.1f, 0.06f, 0.1f));
            // кровать
            B(r, dk, new Vector3(7.6f, 0.2f, 2.0f), new Vector3(2.1f, 0.4f, 1.6f));
            B(r, Mats.Plain(new Color32(60, 70, 90, 255), 0.2f, 0), new Vector3(7.6f, 0.48f, 2.0f), new Vector3(2.0f, 0.16f, 1.5f));
            B(r, Mats.Plain(new Color32(170, 170, 176, 255), 0.25f, 0), new Vector3(8.35f, 0.62f, 2.0f), new Vector3(0.4f, 0.12f, 1.0f));
            Wall(r, dk, new Vector3(7.6f, 0.3f, 2.0f), new Vector3(2.1f, 0.6f, 1.6f));
            // стол с терминалом
            B(r, Mats.Plain(new Color32(60, 50, 44, 255), 0.5f, 0), new Vector3(1.0f, 0.75f, 5.5f), new Vector3(1.4f, 0.05f, 0.8f));
            B(r, dk, new Vector3(1.0f, 0.38f, 5.5f), new Vector3(1.3f, 0.74f, 0.05f));
            B(r, dk, new Vector3(1.0f, 1.05f, 5.75f), new Vector3(0.7f, 0.45f, 0.04f));
            B(r, Mats.Neon(new Color32(40, 230, 255, 255), 5), new Vector3(1.0f, 1.05f, 5.72f), new Vector3(0.64f, 0.38f, 0.005f));
            // полка трофеев на восточной стене и стойка с оружием
            B(r, Mats.Plain(new Color32(60, 50, 44, 255), 0.5f, 0), new Vector3(8.8f, 1.3f, 5.2f), new Vector3(0.4f, 0.04f, 2.6f));
            B(r, Mats.Neon(new Color32(255, 45, 150, 255), 8), new Vector3(8.98f, 1.27f, 5.2f), new Vector3(0.02f, 0.015f, 2.6f));
            tMolokh = new GameObject("MolokhHead"); tMolokh.transform.SetParent(r, false);
            B(tMolokh.transform, Mats.Plain(new Color32(36, 36, 42, 255), 0.6f, 0.9f), new Vector3(8.8f, 1.52f, 4.3f), new Vector3(0.36f, 0.4f, 0.38f));
            B(tMolokh.transform, Mats.Neon(new Color32(255, 40, 30, 255), 15), new Vector3(8.6f, 1.58f, 4.3f), new Vector3(0.02f, 0.05f, 0.24f));
            tCollector = new GameObject("CollectorMask"); tCollector.transform.SetParent(r, false);
            B(tCollector.transform, Mats.Plain(new Color32(30, 30, 36, 255), 0.6f, 0.6f), new Vector3(8.85f, 1.5f, 5.1f), new Vector3(0.08f, 0.36f, 0.3f));
            B(tCollector.transform, Mats.Neon(new Color32(255, 220, 60, 255), 15), new Vector3(8.8f, 1.56f, 5.1f), new Vector3(0.01f, 0.05f, 0.26f));
            tKey = new GameObject("ArchiveKey"); tKey.transform.SetParent(r, false);
            B(tKey.transform, Mats.Neon(new Color32(40, 230, 255, 255), 12), new Vector3(8.8f, 1.35f, 5.8f), new Vector3(0.14f, 0.02f, 0.08f));
            tAtlas = new GameObject("AtlasModel"); tAtlas.transform.SetParent(r, false);
            B(tAtlas.transform, Mats.Plain(new Color32(70, 70, 76, 255), 0.6f, 0.9f), new Vector3(8.8f, 1.5f, 6.2f), new Vector3(0.16f, 0.36f, 0.14f));
            B(tAtlas.transform, Mats.Neon(new Color32(255, 200, 60, 255), 10), new Vector3(8.72f, 1.62f, 6.2f), new Vector3(0.01f, 0.03f, 0.1f));
            tags = new GameObject("MadTags").transform; tags.SetParent(r, false);
            for (int k = 0; k < 6; k++) B(tags, Mats.Neon(new Color32(255, 60, 200, 255), 8), new Vector3(8.97f, 2.0f, 4.3f + k * 0.35f), new Vector3(0.01f, 0.18f, 0.12f));
            for (int w = 0; w < 4; w++)
            {
                rack[w] = new GameObject("Rack" + w); rack[w].transform.SetParent(r, false);
                B(rack[w].transform, dk, new Vector3(0.05f, 1.2f + w * 0.42f, 2.2f), new Vector3(0.08f, 0.1f, 0.3f + w * 0.12f));
            }
            tKatana = new GameObject("KatanaRack"); tKatana.transform.SetParent(r, false);
            B(tKatana.transform, Mats.Plain(new Color32(190, 196, 206, 255), 0.92f, 1), new Vector3(0.05f, 2.75f, 2.2f), new Vector3(0.01f, 0.03f, 1.0f));
            B(tKatana.transform, Mats.Rubber, new Vector3(0.05f, 2.75f, 1.6f), new Vector3(0.03f, 0.03f, 0.26f));
            // свет: тёплая лампа и неон над кроватью
            var l = Atmos.MakeLight(r, LightType.Point, new Color(1f, 0.78f, 0.55f), 160, 9); l.transform.localPosition = new Vector3(3.5f, 2.9f, 3.5f);
            l.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0;
            var n = Atmos.MakeLight(r, LightType.Point, new Color(1f, 0.3f, 0.7f), 50, 5); n.transform.localPosition = new Vector3(7.6f, 2.6f, 2.0f);
            n.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0;
            B(r, Mats.Neon(new Color32(255, 45, 150, 255), 10), new Vector3(8.98f, 2.4f, 2.0f), new Vector3(0.02f, 0.04f, 1.6f));
            // дверь изнутри
            B(r, Mats.Plain(new Color32(30, 32, 40, 255), 0.6f, 0.7f), new Vector3(0.02f, 1.1f, 3.5f), new Vector3(0.06f, 2.2f, 1.2f));
            B(r, Mats.Neon(new Color32(70, 255, 140, 255), 12), new Vector3(0.07f, 2.3f, 3.5f), new Vector3(0.02f, 0.05f, 1.3f));
            Refresh();
        }

        // Трофеи появляются по прогрессу.
        public void Refresh()
        {
            var st = Story.I; var pl = Player.I;
            tMolokh.SetActive(Boss.I != null && Boss.I.Stage >= 3);
            tCollector.SetActive(st != null && st.Stage >= 8);
            tKey.SetActive(st != null && st.Stage >= 5);
            tAtlas.SetActive(Exo.I != null && Exo.I.Owned);
            int mad = Quests.I != null ? Quests.I.Mad : 0;
            for (int k = 0; k < 6; k++) tags.GetChild(k).gameObject.SetActive(k < mad);
            for (int w = 0; w < 4; w++) rack[w].SetActive(pl.Has[w]);
            tKatana.SetActive(pl.Has[Player.KATANA]);
        }

        public bool Prompt(Vector3 p, out string text, out Action act)
        {
            text = null; act = null;
            if (!IsInside && new Vector2(p.x - DOOR.x, p.z - DOOR.z).magnitude < 2.2f && p.y > -1)
            {
                text = "F — войти домой";
                act = () =>
                {
                    if (Exo.I != null && Exo.I.Worn) { Hud.I.Note("В каркасе в квартиру не войти — сними его (V)"); return; }
                    Refresh(); Player.I.Teleport(Inside, 90); Sfx.I.Play(Sfx.I.ui, 0.6f, 0.7f);
                };
                return true;
            }
            if (!IsInside) return false;
            Vector3 l = p - O;
            if (l.x < 1.3f && Mathf.Abs(l.z - 3.5f) < 1.2f) { text = "F — выйти на улицу"; act = () => { Player.I.Teleport(DOOR_OUT, -90); Sfx.I.Play(Sfx.I.ui, 0.6f, 0.7f); }; return true; }
            if (l.x > 6.2f && l.z < 3.3f) { text = "F — поспать до утра (сохранение)"; act = Sleep; return true; }
            if (l.x < 2.2f && l.z > 4.6f) { text = "F — терминал"; act = Terminal; return true; }
            return false;
        }
        // Терминал: журнал и мастерская «Атланта» — улучшения за детали с сильных врагов и деньги.
        static readonly string[] UPG = { "Броня", "Волна", "Антиграв" };
        static readonly string[] UPG_D = { "−5% входящего урона в каркасе", "+30% урона и +2 м радиуса ударной волны", "+5 с полёта" };
        public static int UpgParts(int lvl) => 3 * (lvl + 1);
        public static int UpgMoney(int lvl) => 1000 * (lvl + 1);
        void Terminal()
        {
            var st = Story.I; var ex = Exo.I;
            var ch = new System.Collections.Generic.List<Story.Choice>();
            if (ex.Owned)
                for (int k = 0; k < 3; k++)
                {
                    int kk = k, lvl = ex.Upg[k];
                    if (lvl >= 2) continue;
                    ch.Add(new Story.Choice("«Атлант»: " + UPG[k] + " " + (lvl + 1) + "/2 — " + UPG_D[k] + " (" + UpgParts(lvl) + " дет., " + UpgMoney(lvl) + " кр)", -1, () =>
                    {
                        if (ex.Parts < UpgParts(lvl) || st.Money < UpgMoney(lvl)) { Story.Note("Не хватает деталей или денег"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
                        ex.Parts -= UpgParts(lvl); st.Money -= UpgMoney(lvl); ex.Upg[kk]++;
                        Story.Note("«Атлант» улучшен: " + UPG[kk] + " " + ex.Upg[kk] + "/2"); Sfx.I.Play(Sfx.I.pickup, 0.7f, 0.8f);
                    }));
                }
            ch.Add(new Story.Choice("Выключить.", -1));
            string txt = "ДЕКА ЭХО. ДЕТАЛЕЙ ДЛЯ «АТЛАНТА»: " + ex.Parts + ". " + (ex.Owned ? "УЛУЧШЕНИЯ: БРОНЯ " + ex.Upg[0] + "/2 · ВОЛНА " + ex.Upg[1] + "/2 · АНТИГРАВ " + ex.Upg[2] + "/2." : "ЭКЗОКАРКАС НЕ ПОДКЛЮЧЁН.");
            st.Talk(new System.Collections.Generic.List<Story.Node> { new Story.Node("ТЕРМИНАЛ", txt, ch.ToArray()) }, O + new Vector3(1.0f, 1.05f, 5.75f));
        }
        void Sleep()
        {
            var pl = Player.I;
            Cut.I.Play(new System.Collections.Generic.List<Cut.Shot> { Cut.Shot.Black(3.5f, "", "Дождь стучит в стекло. Впервые за долгое время — без снов.") }, () =>
            {
                pl.Hp = pl.MaxHp; if (Hack.I) Hack.I.Ram = Hack.I.MaxRam;
                var a = Atmos.I; float h = a.Hour; a.Hour = h < 7 ? 8 : (h > 20 ? 8 + 24 - 24 : (h + 8) % 24); if (h >= 20 || h < 7) a.Hour = 8;
                Story.Note("Ты выспался. Сейчас " + a.Clock);
                Save.Write();
            });
        }
    }
}
