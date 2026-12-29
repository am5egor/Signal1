using UnityEngine;
using UnityEngine.InputSystem;

namespace Signal
{
    // Дека и быстрые взломы (перенос castHack из game.h): Tab — сканер, 1–4 — скрипт по цели под прицелом.
    // ОЗУ тратится на скрипты и медленно восстанавливается; ИНТЕЛЛЕКТ даёт +1 ОЗУ и силу скриптов.
    public class Hack : MonoBehaviour
    {
        public static Hack I;
        public static readonly string[] NAME = { "Перегрев", "Сбой оптики", "Замыкание", "Перехват", "Самоуничтожение", "Цепная реакция", "Подавление тревоги" };
        public static readonly string[] DESC = { "цель горит 6 с", "цель слепнет и забывает тебя на 9 с", "разряд и оглушение, по технике ×2", "дрон или турель воюет за тебя 25 с", "имплант цели взрывается через 2 с", "разряд перескакивает на троих рядом", "враги в 30 м забывают тебя, розыск −1" };
        public static readonly int[] COST = { 4, 3, 5, 6, 7, 6, 4 };
        public static int Cost(int h) => Mathf.Max(2, COST[h] - (Story.I && Story.I.Perk[4] ? 1 : 0));
        readonly System.Collections.Generic.List<(Enemy e, float t)> bombs = new System.Collections.Generic.List<(Enemy, float)>();
        public float Ram = 7, MaxRam = 7;
        public int RamBonus;     // +ОЗУ от задания Шёпот
        public bool Scanning, ForceScan; // ForceScan — для тестовых снимков
        public Enemy Target;
        GUIStyle mid, small, tiny;

        public void Setup() { I = this; }
        public void Recalc()
        {
            var st = Story.I;
            MaxRam = 7 + (st ? st.Attr[3] : 0) + RamBonus + (st && st.Perk[3] ? 3 : 0); // как в C++: 4 + ИНТЕЛЛЕКТ 3 на старте
            Ram = Mathf.Min(Ram, MaxRam);
        }
        // Чужой взлом: ОЗУ уходит, экран рябит.
        public void Drain(float n, float glitch)
        {
            Ram = Mathf.Max(0, Ram - n);
            if (Exo.I) Exo.I.GlitchT = Mathf.Max(Exo.I.GlitchT, glitch);
        }

        void Update()
        {
            var pl = Player.I; var kb = Keyboard.current;
            float dt = Rt.Dt;
            var st = Story.I;
            Ram = Mathf.Min(MaxRam, Ram + dt * 0.3f * (1 + 0.05f * (st ? st.Attr[3] : 0)) * (st && st.Cw[9] ? 2 : 1)); // «Нейроускоритель»
            // заложенные «Самоуничтожением» импланты
            for (int i = bombs.Count - 1; i >= 0; i--)
            {
                var b = bombs[i]; b.t -= Time.deltaTime; bombs[i] = b;
                if (b.e != null && !b.e.Dead && Random.value < 0.3f) Fx.I.Sparks(b.e.Center, Vector3.up, 2);
                if (b.t <= 0) { bombs.RemoveAt(i); if (b.e != null && !b.e.Dead) { Vector3 c = b.e.Center; b.e.Damage(99999, false, c, Vector3.up); Fx.I.Explode(c, 5, 160, true, true); } }
            }
            Scanning = false; Target = null;
            if (pl == null || pl.Dead || Menu.Blocking || Cut.Playing || Cars.I.Driving != null) return;
            if (st != null && (st.InDialog || st.InShop)) return;
            if (!ForceScan && (kb == null || !pl.Locked || !Keys.Held(Act.Scan))) return;
            Scanning = true;
            // цель — ближе всего к центру прицела, в прямой видимости
            Vector3 eye = pl.Eye, f = pl.Cam.transform.forward;
            float best = 0.94f;
            foreach (var e in Enemy.All)
            {
                if (e.Dead || e.FriendT > 0) continue;
                Vector3 d = e.Center - eye;
                float l = d.magnitude;
                if (l > 70) continue;
                float dot = Vector3.Dot(d / l, f);
                if (dot > best && !Physics.Linecast(eye, e.Center, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) { best = dot; Target = e; }
            }
            if (kb != null) for (int k = 0; k < 7; k++) if (kb[(Key)((int)Key.Digit1 + k)].wasPressedThisFrame) Cast(k);
        }

        public void Cast(int h)
        {
            var e = Target;
            if (e == null) { Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            if (Ram < Cost(h)) { Hud.I.Note("Недостаточно ОЗУ"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            bool mech = e.D.mech;
            if (h == 3 && (!mech || e.T == EType.Cop || e.T == EType.Interceptor)) { Hud.I.Note("«Перехват» работает только на дронах и турелях"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            if ((e.T == EType.Collector || e.T == EType.Elite || e.IsMolokh) && h == 1) { Hud.I.Note("Цель защищена от этого скрипта"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            if (h == 4 && (e.IsMolokh || e.T == EType.Collector)) { Hud.I.Note("Цель защищена от этого скрипта"); Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            Ram -= Cost(h);
            Sfx.I.Play(Sfx.I.hack, 0.6f);
            if (Exo.I) Exo.I.GlitchT = Mathf.Max(Exo.I.GlitchT, 0.25f);
            var st = Story.I;
            float pw = 1 + 0.15f * (st ? st.Attr[3] : 0);
            switch (h)
            {
                case 0:
                    e.Burn = 6; e.BurnDps = 14 * pw; Fx.I.Sparks(e.Center, Vector3.up, 16);
                    if (st && st.Perk[5]) foreach (var o in Enemy.All) if (o != e && !o.Dead && (o.transform.position - e.transform.position).sqrMagnitude < 36) { o.Burn = 4; o.BurnDps = 10 * pw; } // «Вирус»
                    break;
                case 4: bombs.Add((e, 2f)); Hud.I.Note("Имплант " + e.Name + " перегружен: 2 секунды"); break;
                case 5:
                    {
                        e.Damage(45 * pw * (mech ? 2 : 1), false, e.Center, Vector3.up); e.Stun(2);
                        Vector3 from = e.Center; int n = 0;
                        var list = new System.Collections.Generic.List<Enemy>(Enemy.All); list.Sort((a, b) => (a.transform.position - e.transform.position).sqrMagnitude.CompareTo((b.transform.position - e.transform.position).sqrMagnitude));
                        foreach (var o in list)
                        {
                            if (o == e || o.Dead || n >= 3 || (o.transform.position - e.transform.position).sqrMagnitude > 100) continue;
                            Fx.I.Tracer(from, o.Center, Mats.UnlitAdd(new Color32(40, 230, 255, 255), 12), 0.03f, 0.2f);
                            o.Damage(30 * pw * (o.D.mech ? 2 : 1), false, o.Center, Vector3.up); o.Stun(1.5f); n++;
                        }
                    }
                    break;
                case 6:
                    foreach (var o in Enemy.All) if (!o.Dead && (o.transform.position - e.transform.position).sqrMagnitude < 900 && !o.IsMolokh) { o.State = 0; o.Detect = 0; }
                    if (Wanted.I && Wanted.I.Level > 0) { Wanted.I.Level--; if (Wanted.I.Level == 0) Wanted.I.Clear(); }
                    Hud.I.Note("Тревога подавлена");
                    break;
                case 1: e.Blind = 9; e.State = 0; e.Detect = 0; break;
                case 2: e.Damage(45 * pw * (mech ? 2 : 1), false, e.Center, Vector3.up); e.Stun(e.T == EType.Collector ? 1 : 2.5f); Fx.I.Sparks(e.Center, Vector3.up, 24); break;
                case 3: e.FriendT = 25; e.State = 0; e.Detect = 0; Hud.I.Note(e.Name + " теперь на твоей стороне"); break;
            }
            if (h == 0 && !e.Dead) e.Alert(Player.I.transform.position);
        }

        void Label(float x, float y, float w, float h, string s, GUIStyle st, Color c)
        {
            st.normal.textColor = new Color(0, 0, 0, c.a * 0.7f); GUI.Label(new Rect(x + 1, y + 1, w, h), s, st);
            st.normal.textColor = c; GUI.Label(new Rect(x, y, w, h), s, st);
        }
        static void Box(float x, float y, float w, float h, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); GUI.color = o; }

        void OnGUI()
        {
            var pl = Player.I;
            if (pl == null || Menu.Blocking || Cut.Playing || pl.Dead || Cars.I.Driving != null) return;
            var st = Story.I;
            if (st != null && (st.InDialog || st.InShop)) return;
            if (mid == null) { mid = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold }; small = new GUIStyle(GUI.skin.label) { fontSize = 15 }; tiny = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true }; }
            float W = Screen.width, H = Screen.height;
            var cyan = new Color(0.3f, 0.9f, 1f);
            // ОЗУ: ячейки над здоровьем
            Label(30, H - 128, 300, 22, "ОЗУ " + Mathf.FloorToInt(Ram) + "/" + Mathf.RoundToInt(MaxRam) + (Scanning ? "" : "  [" + Keys.N(Act.Scan) + "] сканер"), small, cyan);
            int n = Mathf.RoundToInt(MaxRam);
            float cw = Mathf.Min(24, 260f / Mathf.Max(1, n) - 3);
            for (int i = 0; i < n; i++)
            {
                float fill = Mathf.Clamp01(Ram - i);
                Box(30 + i * (cw + 3), H - 104, cw, 8, new Color(0, 0, 0, 0.5f));
                Box(30 + i * (cw + 3), H - 104, cw * fill, 8, fill >= 1 ? cyan : new Color(0.3f, 0.9f, 1f, 0.45f));
            }
            if (!Scanning) return;
            // сканер: голубая рамка, скрипты и описание цели
            Box(0, 0, W, H, new Color(0.1f, 0.5f, 0.7f, 0.08f));
            for (int i = 0; i < 40; i++) Box(0, i * H / 40, W, 1, new Color(0.3f, 0.9f, 1f, 0.05f));
            var e = Target;
            if (e != null)
            {
                Vector3 a = pl.Cam.WorldToScreenPoint(e.Center + Vector3.up * 0.9f * e.D.scale), b = pl.Cam.WorldToScreenPoint(e.Center - Vector3.up * 0.9f * e.D.scale);
                if (a.z > 0)
                {
                    float hh = Mathf.Max(30, Mathf.Abs(a.y - b.y)), x = a.x, y = H - a.y, ww = hh * 0.6f;
                    Box(x - ww / 2, y, ww, 2, cyan); Box(x - ww / 2, y + hh, ww, 2, cyan);
                    Box(x - ww / 2, y, 2, hh, cyan); Box(x + ww / 2, y, 2, hh + 2, cyan);
                    Label(x + ww / 2 + 10, y, 360, 24, e.Name, mid, cyan);
                    Label(x + ww / 2 + 10, y + 22, 360, 22, "ЗДОРОВЬЕ " + Mathf.CeilToInt(e.Hp) + "/" + Mathf.CeilToInt(e.MaxHp) + (e.D.mech ? " · техника" : ""), small, new Color(1, 1, 1, 0.8f));
                    string fx = (e.Burn > 0 ? "горит · " : "") + (e.Blind > 0 ? "ослеплён · " : "");
                    if (fx.Length > 0) Label(x + ww / 2 + 10, y + 42, 360, 22, fx, small, new Color(1f, 0.6f, 0.3f));
                }
            }
            float px = W / 2 - 330, py = H - 300;
            Box(px, py, 660, 128, new Color(0.02f, 0.05f, 0.08f, 0.8f)); Box(px, py, 660, 2, cyan);
            for (int k = 0; k < 7; k++)
            {
                bool ok = Ram >= Cost(k) && e != null;
                float cx = px + 12 + (k < 4 ? k : k - 4) * 162, cy = py + (k < 4 ? 6 : 68);
                Label(cx, cy, 160, 22, (k + 1) + ". " + NAME[k] + " · " + Cost(k), small, ok ? cyan : new Color(1, 1, 1, 0.35f));
                Label(cx, cy + 22, 156, 34, DESC[k], tiny, new Color(1, 1, 1, ok ? 0.6f : 0.3f));
            }
            if (e == null) Label(W / 2 - 160, H / 2 + 40, 400, 24, "наведи на цель", small, new Color(0.3f, 0.9f, 1f, 0.7f));
        }
    }
}
