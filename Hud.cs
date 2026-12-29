using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Интерфейс: прицел, здоровье, оружие, метки попаданий, направление урона, тревога врагов, смерть.
    public class Hud : MonoBehaviour
    {
        public static Hud I;
        GUIStyle big, small, mid, center;
        float hitT, killT; bool hitHead;
        struct Dmg { public Vector3 from; public float t; }
        readonly List<Dmg> dmgs = new List<Dmg>();
        struct Num { public Vector3 p; public string s; public float t; public bool head; }
        readonly List<Num> nums = new List<Num>();
        struct NoteL { public string s; public float t; }
        readonly List<NoteL> notes = new List<NoteL>();
        float cashT; int cash;
        public bool ShowHelp = true;

        void Awake() { I = this; }
        public void HitMarker(bool head, bool kill, int dmg, Vector3 p)
        {
            hitT = 0.15f; hitHead = head; if (kill) killT = 0.4f;
            Sfx.I.Play(kill ? Sfx.I.kill : Sfx.I.hit, kill ? 0.5f : 0.35f, head ? 1.4f : 1);
            nums.Add(new Num { p = p + Vector3.up * 0.2f, s = dmg.ToString(), t = 0.9f, head = head });
        }
        public void Hurt(Vector3 from, float d) { dmgs.Add(new Dmg { from = from, t = 1.2f }); }
        public void Note(string s) { notes.Add(new NoteL { s = s, t = 5 }); if (notes.Count > 5) notes.RemoveAt(0); }
        public void Cash(int n) { cash = n; cashT = 1.6f; }
        float savedT;
        public void Saved() { savedT = 2.2f; }

        void Update()
        {
            float dt = Time.deltaTime;
            hitT -= dt; killT -= dt; cashT -= dt; savedT -= Rt.Dt;
            for (int i = notes.Count - 1; i >= 0; i--) { var n = notes[i]; n.t -= Rt.Dt; notes[i] = n; if (n.t <= 0) notes.RemoveAt(i); }
            for (int i = dmgs.Count - 1; i >= 0; i--) { var d = dmgs[i]; d.t -= dt; dmgs[i] = d; if (d.t <= 0) dmgs.RemoveAt(i); }
            for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; n.t -= dt; n.p += Vector3.up * dt * 0.8f; nums[i] = n; if (n.t <= 0) nums.RemoveAt(i); }
        }

        static void R(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color; GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }
        void Label(float x, float y, float w, float h, string s, GUIStyle st, Color c)
        {
            var sh = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, c.a * 0.7f);
            GUI.Label(new Rect(x + 1, y + 1, w, h), s, st);
            st.normal.textColor = c;
            GUI.Label(new Rect(x, y, w, h), s, st);
            st.normal.textColor = sh;
        }

        // Катсцена: чёрные полосы кино, имя и реплика; чёрный экран с текстом; проявление; помехи.
        GUIStyle sub, subWho, blackTxt;
        void CutOverlay(float W, float H)
        {
            if (sub == null)
            {
                sub = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter, wordWrap = true };
                subWho = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
                blackTxt = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            }
            var s = Cut.I.Cur; float t = Cut.I.T;
            bool black = (s.fx & Cut.FX_BLACK) != 0;
            if (black)
            {
                R(0, 0, W, H, Color.black);
                float a = Mathf.Clamp01(t / 0.6f);
                if ((s.fx & Cut.FX_TITLE) != 0)
                {
                    float jx = Random.value < 0.08f ? Random.Range(-8f, 8f) : 0;
                    Label(jx - 3, H / 2 - 40, W, 80, s.line, center, new Color(0.2f, 0.9f, 1f, a * 0.6f));
                    Label(jx + 3, H / 2 - 40, W, 80, s.line, center, new Color(1f, 0.2f, 0.4f, a * 0.6f));
                    Label(jx, H / 2 - 40, W, 80, s.line, center, new Color(1, 1, 1, a));
                }
                else
                {
                    if (s.who.Length > 0) Label(0, H / 2 - 80, W, 30, s.who, subWho, new Color(1f, 0.3f, 0.25f, a));
                    Label(W * 0.15f, H / 2 - 40, W * 0.7f, 120, s.line, blackTxt, new Color(0.9f, 0.92f, 1f, a));
                }
            }
            else
            {
                float bar = H * 0.11f;
                R(0, 0, W, bar, Color.black); R(0, H - bar, W, bar, Color.black);
                if (s.line.Length > 0)
                {
                    float a = Mathf.Clamp01(t / 0.4f);
                    Label(0, H - bar - 82, W, 26, s.who, subWho, new Color(1f, 0.35f, 0.3f, a));
                    Label(W * 0.15f, H - bar - 56, W * 0.7f, 60, s.line, sub, new Color(1, 1, 1, a));
                }
                if ((s.fx & Cut.FX_FADEIN) != 0 && t < 1.2f) R(0, 0, W, H, new Color(0, 0, 0, 1 - t / 1.2f));
            }
            if ((s.fx & Cut.FX_GLITCH) != 0)
                for (int i = 0; i < 6; i++) R(Random.Range(-40, 40), Random.Range(0, H), W, Random.Range(2, 10), new Color(Random.value, 0.1f, 0.2f, 0.18f));
            Label(W - 260, H - 30, 250, 24, "Пробел — пропустить", small, new Color(1, 1, 1, 0.35f));
        }
        void BossBar(float W, float H)
        {
            var b = Boss.I; if (b == null) return;
            foreach (var e in Enemy.All) // полоса Коллектора
                if (e.T == EType.Collector && !e.Dead && e.State == 2)
                {
                    Label(W / 2 - 300, 70, 600, 26, e.Phase2 ? "КОЛЛЕКТОР · ВЗЫСКАНИЕ ВТОРОЙ ОЧЕРЕДИ" : "КОЛЛЕКТОР · ГЛАВНЫЙ ВЗЫСКАТЕЛЬ «ГЕЛИОСА»", mid, new Color(1f, 0.85f, 0.3f));
                    R(W / 2 - 300, 98, 600, 10, new Color(0, 0, 0, 0.6f));
                    R(W / 2 - 300, 98, 600 * Mathf.Clamp01(e.Hp / e.MaxHp), 10, new Color(1f, 0.8f, 0.2f));
                }
            if (b.Stage == 2 && b.Mol != null && b.Mol.Landed && !b.Mol.Dead)
            {
                var m = b.Mol;
                Label(W / 2 - 300, 70, 600, 26, m.Phase2 ? "МОЛОХ · ВЗЫСКАТЕЛЬ «ГЕЛИОСА» · КОРПУС БОЛЬШЕ НЕ БЕРЕЖЁТ" : "МОЛОХ · ВЗЫСКАТЕЛЬ «ГЕЛИОСА»", mid, new Color(1f, 0.3f, 0.25f));
                R(W / 2 - 300, 98, 600, 10, new Color(0, 0, 0, 0.6f));
                R(W / 2 - 300, 98, 600 * Mathf.Clamp01(m.Hp / m.MaxHp), 10, m.Phase2 ? new Color(1f, 0.15f, 0.1f) : new Color(0.85f, 0.2f, 0.18f));
                R(W / 2, 96, 2, 14, new Color(1, 1, 1, 0.5f)); // отметка второй фазы
            }
            if (b.Stage == 1) Label(W / 2 - 300, 70, 600, 26, "ТРАНСПОРТ «ГЕЛИОСА» ПРИБЛИЖАЕТСЯ", mid, new Color(1f, 0.3f, 0.25f, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 8)));
            if (b.NearBody) Label(W / 2 - 220, H / 2 + 60, 600, 30, "F — забрать корпус «Молох»", mid, new Color(1f, 0.35f, 0.3f));
        }

        // ---------- Сюжет: задание, деньги, метки, подсказка действия, атрибуты ----------
        GUIStyle wrap, choice, tiny;
        void Styles()
        {
            if (wrap != null) return;
            wrap = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
            choice = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            tiny = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        }
        void StoryPanel(float W, float H)
        {
            var st = Story.I; if (st == null) return;
            Styles();
            var pl = Player.I; var cam = pl.Cam;
            Label(30, 22, 900, 24, "ЗАДАНИЕ", small, new Color(1f, 0.85f, 0.3f, 0.8f));
            Label(30, 42, 900, 26, st.Objective, mid, new Color(1f, 0.92f, 0.6f));
            Label(W - 320, 22, 300, 26, st.Money + " кр", mid, new Color(1f, 0.85f, 0.3f));
            if (Atmos.I) Label(W - 320, 2, 300, 22, Atmos.I.Clock + " · " + Atmos.WEATHER_NAME[(int)Atmos.I.Next], small, new Color(0.75f, 0.8f, 1f, 0.7f));
            Label(W - 320, 46, 300, 24, "Ур. " + st.Lvl + " · Репутация " + st.Rep + (st.AttrPts > 0 ? " · [" + Keys.N(Act.Perks) + "] +" + st.AttrPts : ""), small, new Color(0.7f, 0.9f, 1f));
            // метки: ромб над целью и расстояние; за краем экрана — у края
            foreach (var m in st.Markers())
            {
                Vector3 wp = m.p + Vector3.up * 2.4f;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                float dist = Vector3.Distance(pl.transform.position, m.p);
                bool behind = sp.z < 0;
                float x = sp.x, y = H - sp.y;
                if (behind) { x = W - x; y = H - 40; }
                x = Mathf.Clamp(x, 30, W - 30); y = Mathf.Clamp(y, 90, H - 120);
                Matrix4x4 mm = GUI.matrix;
                GUIUtility.RotateAroundPivot(45, new Vector2(x, y));
                R(x - 7, y - 7, 14, 14, new Color(0, 0, 0, 0.5f)); R(x - 5, y - 5, 10, 10, m.c);
                GUI.matrix = mm;
                Label(x - 60, y + 10, 160, 20, m.name + " · " + Mathf.RoundToInt(dist) + " м", small, new Color(m.c.r, m.c.g, m.c.b, 0.9f));
            }
            if (st.Prompt != null) Label(W / 2 - 220, H / 2 + 60, 700, 30, Keys.F(st.Prompt), mid, new Color(1f, 0.85f, 0.3f));
            else if (Player.I.TakedownTarget != null) Label(W / 2 - 220, H / 2 + 60, 700, 30, Keys.N(Act.Use) + " — бесшумно устранить", mid, new Color(1f, 0.4f, 0.4f));
            if (st.CharOpen)
            {
                float px = W / 2 - 330, py = H / 2 - 300;
                R(px, py, 660, 620, new Color(0.03f, 0.04f, 0.08f, 0.9f)); R(px, py, 660, 2, new Color(0.3f, 0.9f, 1f));
                // ветки навыков
                Label(px + 24, py + 384, 620, 24, "НАВЫКИ · очков: " + st.PerkPts + "   6–9 — изучить следующий навык ветки", mid, new Color(1f, 0.4f, 0.8f));
                for (int br = 0; br < 4; br++)
                {
                    float bx = px + 24 + br * 156, by = py + 412;
                    Label(bx, by, 150, 22, (6 + br) + ". " + Story.BRANCH[br], small, new Color(1f, 0.85f, 0.3f));
                    for (int k = 0; k < 3; k++)
                    {
                        int id = br * 3 + k; bool has = st.Perk[id], next = !has && (k == 0 || st.Perk[id - 1]);
                        R(bx, by + 26 + k * 58, 146, 54, has ? new Color(0.2f, 0.6f, 0.35f, 0.35f) : next ? new Color(1f, 0.4f, 0.8f, 0.12f) : new Color(1, 1, 1, 0.04f));
                        Label(bx + 6, by + 28 + k * 58, 140, 20, (has ? "✓ " : "") + Story.PERK_NAME[id], small, has ? new Color(0.5f, 1f, 0.6f) : next ? Color.white : new Color(1, 1, 1, 0.4f));
                        Label(bx + 6, by + 46 + k * 58, 140, 34, Story.PERK_DESC[id], tiny, new Color(1, 1, 1, has || next ? 0.6f : 0.3f));
                    }
                }
                Label(px + 24, py + 14, 600, 28, "ЭХО · уровень " + st.Lvl + " · опыт " + st.Xp + "/" + 100 * st.Lvl + " · очков: " + st.AttrPts, mid, Color.white);
                for (int k = 0; k < 5; k++)
                {
                    float yy = py + 56 + k * 46;
                    Label(px + 24, yy, 260, 24, (k + 1) + ". " + Story.ATTR_NAME[k], mid, new Color(1f, 0.85f, 0.3f));
                    Label(px + 24, yy + 22, 300, 20, Story.ATTR_DESC[k], small, new Color(1, 1, 1, 0.6f));
                    for (int i = 0; i < 10; i++) R(px + 330 + i * 26, yy + 4, 20, 16, i < st.Attr[k] ? new Color(0.3f, 0.9f, 1f) : new Color(0.15f, 0.17f, 0.25f));
                }
                string cw = "Импланты: "; bool any = false;
                for (int k = 0; k < st.Cw.Length; k++) if (st.Cw[k]) { cw += (any ? ", " : "") + Story.CW_NAME[k]; any = true; }
                Label(px + 24, py + 300, 620, 24, any ? cw : Corp.On ? "Импланты: нет — лаборатория Вейс" : "Импланты: нет — клиника Марты", small, new Color(0.5f, 1f, 0.7f));
                Label(px + 24, py + 330, 620, 24, "1–5 — вложить очко · P — закрыть · убито врагов: " + st.Kills, small, new Color(1, 1, 1, 0.5f));
            }
        }
        // Диалог: имя, реплика с печатью по буквам, варианты ответа (клик или 1–4).
        void DialogPanel(float W, float H, Story st)
        {
            Styles();
            var node = st.Dlg[st.DlgI];
            float px = W * 0.12f, pw = W * 0.76f, py = H - 300;
            R(px, py, pw, 280, new Color(0.02f, 0.03f, 0.06f, 0.86f)); R(px, py, pw, 2, new Color(1f, 0.3f, 0.45f));
            Label(px + 24, py + 12, pw, 26, node.who, mid, new Color(1f, 0.4f, 0.55f));
            int n = Mathf.Min(node.text.Length, (int)(st.DlgT * 60));
            Label(px + 24, py + 42, pw - 48, 100, node.text.Substring(0, n), wrap, Color.white);
            if (n < node.text.Length) return;
            var vis = st.Visible;
            for (int i = 0; i < vis.Count; i++)
            {
                var r = new Rect(px + 24, py + 150 + i * 30, pw - 48, 28);
                bool hover = r.Contains(Event.current.mousePosition) || (Keys.UsingPad && i == st.PadSel);
                if (hover) R(r.x - 6, r.y, r.width, r.height, new Color(1f, 0.3f, 0.45f, 0.18f));
                Label(r.x, r.y + 2, r.width, r.height, (i + 1) + ". " + vis[i].text, choice, hover ? new Color(1f, 0.9f, 0.5f) : new Color(0.75f, 0.92f, 1f));
                if (hover && Event.current.type == EventType.MouseDown) { st.Choose(i); Event.current.Use(); return; }
            }
        }
        // Магазин: список товаров, цена, «куплено»; клик или W/S + Enter; Esc — выйти.
        int shopFirst;
        void ShopPanel(float W, float H, Story st)
        {
            Styles();
            float px = W / 2 - 360, py = H / 2 - 260, pw = 720;
            R(px, py, pw, 520, new Color(0.02f, 0.03f, 0.06f, 0.9f)); R(px, py, pw, 2, new Color(0.3f, 0.9f, 1f));
            Label(px + 24, py + 14, pw, 28, st.ShopTitle, mid, new Color(0.3f, 0.9f, 1f));
            Label(px + pw - 220, py + 14, 200, 28, st.Money + " кр · реп. " + st.Rep, mid, new Color(1f, 0.85f, 0.3f));
            // длинный список прокручивается: видно 8 строк вокруг выбранной
            const int VIS = 8;
            if (st.ShopSel < shopFirst) shopFirst = st.ShopSel; if (st.ShopSel >= shopFirst + VIS) shopFirst = st.ShopSel - VIS + 1;
            shopFirst = Mathf.Clamp(shopFirst, 0, Mathf.Max(0, st.Shop.Count - VIS)); int first = shopFirst;
            if (first > 0) Label(px + pw - 60, py + 40, 40, 20, "▲", small, new Color(1, 1, 1, 0.5f));
            if (first + VIS < st.Shop.Count) Label(px + pw - 60, py + 456, 40, 20, "▼", small, new Color(1, 1, 1, 0.5f));
            for (int i = first; i < Mathf.Min(st.Shop.Count, first + VIS); i++)
            {
                var it = st.Shop[i];
                var r = new Rect(px + 20, py + 56 + (i - first) * 50, pw - 40, 46);
                bool hover = r.Contains(Event.current.mousePosition);
                if (hover) st.ShopSel = i;
                if (i == st.ShopSel) R(r.x, r.y, r.width, r.height, new Color(0.3f, 0.9f, 1f, 0.12f));
                bool owned = it.owned != null && it.owned();
                bool locked = st.Rep < it.rep;
                Label(r.x + 8, r.y + 2, 420, 24, it.name, mid, owned ? new Color(0.5f, 1f, 0.6f) : locked ? new Color(1, 1, 1, 0.4f) : Color.white);
                Label(r.x + 8, r.y + 24, 520, 20, it.desc, small, new Color(1, 1, 1, 0.55f));
                Label(r.x + r.width - 170, r.y + 10, 170, 24, owned ? "есть" : locked ? "реп. " + it.rep : it.price + " кр", mid, owned ? new Color(0.5f, 1f, 0.6f) : st.Money >= it.price ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.35f, 0.35f));
                if (hover && Event.current.type == EventType.MouseDown) { st.Buy(i); Event.current.Use(); }
            }
            Label(px + 24, py + 490, pw, 24, "Клик или Enter — купить · W/S или колесо — листать · Esc — выйти", small, new Color(1, 1, 1, 0.5f));
        }

        // Панель «Атланта»: лимит, антиграв, откаты, перегрузка с полосой восстановления; «Хронос».
        void ExoPanel(float W, float H)
        {
            var x = Exo.I; if (x == null) return;
            var red = new Color(1f, 0.25f, 0.2f); var yel = new Color(1f, 0.85f, 0.3f); var vio = new Color(0.7f, 0.45f, 1f);
            if (x.NearCradle) Label(W / 2 - 180, H / 2 + 60, 360, 30, "F — забраться в «Атлант»", mid, yel);
            if (x.ChronoT > 0)
            {
                Label(W / 2 - 100, 56, 200, 26, "ХРОНОС " + x.ChronoT.ToString("0.0"), mid, new Color(0.5f, 0.8f, 1f));
            }
            if (!x.Owned) return;
            float bx = W / 2 - 170, by = H - 92;
            if (x.Worn && x.Frame == 1)
            {
                Label(bx, by - 24, 400, 22, Corp.On ? "«МОЛОХ»" : x.Over ? "«МОЛОХ» · НЕЙРОПЕРЕГРУЗКА" : "«МОЛОХ» · ЛИМИТ " + Mathf.CeilToInt(x.E) + "%", small, red);
                if (!Corp.On) { R(bx, by, 340, 10, new Color(0, 0, 0, 0.55f)); // в «Корпорате» лимита и нейроперегрузки нет
                R(bx, by, 340 * x.E / 100f, 10, x.Over ? new Color(0.4f, 0.8f, 1f, 0.9f) : red); }
                R(bx, by + 16, 340, 5, new Color(0, 0, 0, 0.5f)); R(bx, by + 16, 340 * Mathf.Clamp01(1 - x.RocketCd / 6), 5, new Color(1f, 0.5f, 0.3f));
                Label(bx, by + 22, 400, 20, Corp.On ? "[ПКМ] ракеты" : "[ПКМ] ракеты · [" + Keys.N(Act.ExoSwap) + "] сменить корпус", small, new Color(1f, 0.55f, 0.4f));
                Label(W - 320, H - 100, 300, 26, "Пулемёт и ракеты «Молоха»", small, new Color(1f, 0.6f, 0.55f));
                return;
            }
            if (x.Worn)
            {
                Label(bx, by - 24, 340, 22, x.Over ? "«АТЛАНТ» · НЕЙРОПЕРЕГРУЗКА" : "«АТЛАНТ» · ЛИМИТ " + Mathf.CeilToInt(x.E) + "%", small, x.Over ? red : yel);
                R(bx, by, 340, 10, new Color(0, 0, 0, 0.55f));
                R(bx, by, 340 * x.E / 100f, 10, x.Over ? new Color(0.4f, 0.8f, 1f, 0.9f) : (x.E < 25 ? red : yel));
                // антиграв и откаты
                R(bx, by + 16, 165, 5, new Color(0, 0, 0, 0.5f)); R(bx, by + 16, 165 * x.FlyT / x.FlyMax, 5, x.Flying ? new Color(0.4f, 0.9f, 1f) : new Color(0.4f, 0.9f, 1f, 0.5f));
                Label(bx, by + 22, 170, 20, x.Flying ? "АНТИГРАВ " + x.FlyT.ToString("0.0") + " с" : "[E] антиграв", small, new Color(0.5f, 0.9f, 1f));
                R(bx + 175, by + 16, 165, 5, new Color(0, 0, 0, 0.5f)); R(bx + 175, by + 16, 165 * Mathf.Clamp01(1 - x.GravCd / 4), 5, vio);
                Label(bx + 175, by + 22, 170, 20, "[" + Keys.N(Act.GravField) + "] гравиполе · [ПКМ] волна", small, vio);
                if (x.Over)
                {
                    // помехи по экрану и полоса восстановления
                    for (int i = 0; i < 8; i++)
                    {
                        float yy = Random.Range(0, H), hh = Random.Range(2, 14);
                        R(Random.Range(-40, 40), yy, W, hh, new Color(Random.value, 0.1f, Random.value * 0.5f, 0.12f));
                    }
                    Label(W / 2 - 200, H / 2 - 120, 700, 30, "НЕЙРОПЕРЕГРУЗКА · ПРИЁМЫ ОТКЛЮЧЕНЫ", mid, red);
                    R(W / 2 - 150, H / 2 - 88, 300, 6, new Color(0, 0, 0, 0.6f));
                    R(W / 2 - 150, H / 2 - 88, 300 * x.E / 100f, 6, new Color(0.4f, 0.8f, 1f));
                }
                Label(W - 320, H - 100, 300, 26, "Кулаки «Атланта»", small, new Color(0.85f, 0.9f, 1f));
            }
            else Label(bx, by - 24, 340, 22, "[" + Keys.N(Act.Exo) + "] надеть «Атлант» · лимит " + Mathf.CeilToInt(x.E) + "%", small, new Color(1, 0.85f, 0.3f, 0.7f));
        }

        // Прицел: оптика — чёрная маска с круглым окном, тонкие нити и метки; коллиматор — красная точка в тубусе.
        static Texture2D ring;
        static Texture2D Ring()
        {
            if (ring) return ring;
            const int n = 512; ring = new Texture2D(n, n, TextureFormat.RGBA32, false); ring.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2 + 0.5f, y - n / 2 + 0.5f).magnitude / (n / 2);
                    float a = Mathf.Clamp01((r - 0.9f) / 0.1f); // мягкий край линзы
                    float vig = Mathf.Clamp01((r - 0.6f) / 0.3f) * 0.35f;
                    px[y * n + x] = new Color(0, 0, 0, Mathf.Max(a, vig));
                }
            ring.SetPixels(px); ring.Apply(); return ring;
        }
        // Тубус коллиматора: только тонкое тёмное кольцо, за его пределами — прозрачно.
        static Texture2D tube;
        static Texture2D Tube()
        {
            if (tube) return tube;
            const int n = 512; tube = new Texture2D(n, n, TextureFormat.RGBA32, false); tube.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2 + 0.5f, y - n / 2 + 0.5f).magnitude / (n / 2);
                    float a = r > 1 ? 0 : Mathf.Clamp01((r - 0.82f) / 0.06f) * Mathf.Clamp01((1 - r) / 0.03f);
                    px[y * n + x] = new Color(0.05f, 0.05f, 0.06f, a * 0.9f);
                }
            tube.SetPixels(px); tube.Apply(); return tube;
        }
        void ScopeOverlay(float W, float H, Player pl)
        {
            float d = H * 0.94f, x0 = W / 2 - d / 2, y0 = H / 2 - d / 2;
            if (pl.Weapon == 0) // коллиматор: тубус по краю, красная точка
            {
                GUI.DrawTexture(new Rect(W / 2 - H * 0.3f, H / 2 - H * 0.3f, H * 0.6f, H * 0.6f), Tube());
                R(W / 2 - 6, H / 2 - 6, 12, 12, new Color(1f, 0.1f, 0.05f, 0.25f)); // ореол
                R(W / 2 - 3.5f, H / 2 - 3.5f, 7, 7, new Color(1f, 0.15f, 0.1f)); R(W / 2 - 1.5f, H / 2 - 1.5f, 3, 3, new Color(1f, 0.75f, 0.65f));
                return;
            }
            GUI.DrawTexture(new Rect(x0, y0, d, d), Ring());
            R(0, 0, x0 + 1, H, Color.black); R(x0 + d - 1, 0, W - x0 - d + 1, H, Color.black);
            R(0, 0, W, y0 + 1, Color.black); R(0, y0 + d - 1, W, H, Color.black);
            var line = new Color(0, 0, 0, 0.85f);
            R(x0, H / 2 - 0.5f, d / 2 - 14, 1, line); R(W / 2 + 14, H / 2 - 0.5f, d / 2 - 14, 1, line);
            R(W / 2 - 0.5f, y0, 1, d / 2 - 14, line); R(W / 2 - 0.5f, H / 2 + 14, 1, d / 2 - 14, line);
            R(x0, H / 2 - 2, d * 0.18f, 4, line); R(x0 + d * 0.82f, H / 2 - 2, d * 0.18f, 4, line); R(W / 2 - 2, y0 + d * 0.82f, 4, d * 0.18f, line); // толстые нити по краям
            for (int k = 1; k <= 4; k++) { float o = k * d * 0.045f; R(W / 2 - 3, H / 2 + o, 6, 1, line); R(W / 2 + o, H / 2 - 3, 1, 6, line); R(W / 2 - o, H / 2 - 3, 1, 6, line); }
            R(W / 2 - 1.5f, H / 2 - 1.5f, 3, 3, new Color(1f, 0.2f, 0.15f, 0.9f));
        }

        void OnGUI()
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                mid = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                center = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            var pl = Player.I; var cam = pl.Cam;
            float W = Screen.width, H = Screen.height;
            if (Menu.Blocking) return;
            if (Cut.Playing) { CutOverlay(W, H); return; }
            var story = Story.I;
            if (story != null && story.InDialog) { DialogPanel(W, H, story); return; }
            if (story != null && story.InShop) { ShopPanel(W, H, story); return; }
            BossBar(W, H);
            var cars = Cars.I;
            if (cars != null && cars.Driving != null)
            {
                var c = cars.Driving;
                Label(W - 320, H - 110, 300, 40, Mathf.RoundToInt(Mathf.Abs(c.Speed) * 3.6f) + " км/ч", big, new Color(0.4f, 0.95f, 1f));
                Label(W - 320, H - 74, 300, 24, c.Bike ? "мотоцикл · ЛКМ — стрелять" : c.P.y > 0.6f ? "ВЫСОТА " + Mathf.RoundToInt(c.P.y) + " м · антиграв" : "на колёсах · ЛКМ — стрелять", small, new Color(0.6f, 0.9f, 1f));
                // прицел и патроны: из машины можно стрелять
                if (pl.Weapon != Player.KATANA && pl.Has[pl.Weapon])
                {
                    var xc = new Color(0.9f, 1f, 1f, 0.7f);
                    R(W / 2 - 1, H / 2 - 12, 2, 6, xc); R(W / 2 - 1, H / 2 + 6, 2, 6, xc); R(W / 2 - 12, H / 2 - 1, 6, 2, xc); R(W / 2 + 6, H / 2 - 1, 6, 2, xc);
                    Label(W - 320, H - 140, 300, 26, Player.WD[pl.Weapon].name + "  " + pl.Mag[pl.Weapon] + " / " + pl.Reserve[pl.Weapon], small, new Color(0.4f, 0.95f, 1f));
                }
                Label(W / 2 - 300, H - 140, 600, 24, cars.CanExit ? (c.Bike ? "F — слезть · W/S газ · A/D руль · Shift — тормоз и занос" : "F — выйти · W/S газ · A/D руль · Пробел вверх · Ctrl вниз · Shift тормоз") : "Чтобы выйти, приземлись (Ctrl — вниз)", small, new Color(1f, 0.85f, 0.3f));
                Label(30, H - 80, 300, 24, "ЗДОРОВЬЕ " + Mathf.CeilToInt(pl.Hp), small, new Color(1f, 0.45f, 0.5f));
                R(30, H - 56, 260, 10, new Color(0, 0, 0, 0.5f)); R(30, H - 56, 260 * pl.Hp / pl.MaxHp, 10, new Color(1f, 0.3f, 0.35f, 0.9f));
                return;
            }
            if (cars != null && !pl.Dead && cars.Near(pl.transform.position) is Car nc && (story == null || story.Prompt == null) && (Boss.I == null || !Boss.I.NearBody))
                Label(W / 2 - 160, H / 2 + 60, 500, 30, Keys.F(nc.Van ? "F — сесть в фургон" : nc.Bike ? "F — сесть на мотоцикл" : "F — сесть в машину"), mid, new Color(1f, 0.85f, 0.3f));

            // метки над врагами: «?» — подозревает, «!» — бой, полоска здоровья у раненых
            foreach (var e in Enemy.All)
            {
                if (e.Dead) continue;
                Vector3 top = e.transform.position + Vector3.up * (e.Fly ? 0.6f : 2.05f * e.D.scale);
                Vector3 sp = cam.WorldToScreenPoint(top);
                float dist = Vector3.Distance(cam.transform.position, top);
                if (sp.z <= 0 || dist > 60) continue;
                float x = sp.x, y = H - sp.y;
                if (e.State == 1) Label(x - 6, y - 26, 30, 30, "?", mid, new Color(1, 0.85f, 0.2f, Mathf.Clamp01(0.4f + e.Detect)));
                else if (e.State == 2) Label(x - 4, y - 26, 30, 30, "!", mid, new Color(1, 0.25f, 0.25f));
                if (e.Hp < e.MaxHp && dist < 45)
                {
                    float bw = 50;
                    R(x - bw / 2, y, bw, 5, new Color(0, 0, 0, 0.6f));
                    R(x - bw / 2, y, bw * Mathf.Clamp01(e.Hp / e.MaxHp), 5, new Color(1, 0.3f, 0.3f, 0.9f));
                }
            }
            // цифры урона
            foreach (var n in nums)
            {
                Vector3 sp = cam.WorldToScreenPoint(n.p);
                if (sp.z <= 0) continue;
                Label(sp.x - 20, H - sp.y - 12, 60, 24, n.s, mid, n.head ? new Color(1, 0.85f, 0.2f, Mathf.Clamp01(n.t * 2)) : new Color(1, 1, 1, Mathf.Clamp01(n.t * 2)));
            }

            if (pl.ScopeView) ScopeOverlay(W, H, pl);
            if (!pl.Dead)
            {
                // прицел (раздвигается от разброса), при прицеливании — точка
                float gap = pl.Aiming ? 3 : 7 + Player.WD[pl.Weapon].spread * 260;
                var cc = new Color(0.9f, 1f, 1f, pl.ScopeView ? 0 : pl.Aiming ? (pl.Weapon == 0 ? 0 : 0.6f) : 0.85f); // у пистолета при прицеливании — только мушка
                R(W / 2 - 1, H / 2 - gap - 6, 2, 6, cc); R(W / 2 - 1, H / 2 + gap, 2, 6, cc);
                R(W / 2 - gap - 6, H / 2 - 1, 6, 2, cc); R(W / 2 + gap, H / 2 - 1, 6, 2, cc);
                if (hitT > 0) // метка попадания
                {
                    var hc = killT > 0 ? new Color(1, 0.2f, 0.2f) : hitHead ? new Color(1, 0.85f, 0.2f) : Color.white;
                    for (int k = 0; k < 4; k++)
                    {
                        float sx = (k % 2 == 0 ? -1 : 1), sy = (k < 2 ? -1 : 1);
                        Matrix4x4 m = GUI.matrix;
                        GUIUtility.RotateAroundPivot(45 * sx * sy, new Vector2(W / 2 + sx * 10, H / 2 + sy * 10));
                        R(W / 2 + sx * 10 - 5, H / 2 + sy * 10 - 1, 10, 2, hc);
                        GUI.matrix = m;
                    }
                }
                // направление, откуда стреляют
                foreach (var d in dmgs)
                {
                    Vector3 to = d.from - pl.transform.position; to.y = 0;
                    float ang = Vector3.SignedAngle(Quaternion.Euler(0, pl.Yaw, 0) * Vector3.forward, to, Vector3.up);
                    Matrix4x4 m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(ang, new Vector2(W / 2, H / 2));
                    R(W / 2 - 40, H / 2 - 150, 80, 6, new Color(1, 0.15f, 0.1f, Mathf.Clamp01(d.t)));
                    R(W / 2 - 25, H / 2 - 158, 50, 6, new Color(1, 0.15f, 0.1f, Mathf.Clamp01(d.t) * 0.6f));
                    GUI.matrix = m;
                }
            }

            // здоровье
            Label(30, H - 80, 300, 24, "ЗДОРОВЬЕ " + Mathf.CeilToInt(pl.Hp), small, new Color(1f, 0.45f, 0.5f));
            R(30, H - 56, 260, 10, new Color(0, 0, 0, 0.5f));
            R(30, H - 56, 260 * pl.Hp / pl.MaxHp, 10, pl.Hp < 30 ? new Color(1f, 0.15f, 0.15f) : new Color(1f, 0.3f, 0.35f, 0.9f));
            Label(300, H - 62, 300, 24, "[" + Keys.N(Act.Stim) + "] стим ×" + pl.Stims + (pl.Nades > 0 ? "   [" + Keys.N(Act.Grenade) + "] граната ×" + pl.Nades : ""), small, new Color(0.4f, 1f, 0.6f));
            // оружие
            var w = Player.WD[pl.Weapon];
            if ((Exo.I == null || !Exo.I.Worn) && !pl.Has[pl.Weapon]) Label(W - 320, H - 76, 300, 30, "без оружия", mid, new Color(1, 1, 1, 0.5f));
            else if (Exo.I == null || !Exo.I.Worn)
            {
            Label(W - 320, H - 100, 300, 26, w.name, small, new Color(0.85f, 0.9f, 1f));
            if (pl.Weapon == Player.KATANA) Label(W - 320, H - 76, 300, 40, pl.Blocking ? "БЛОК" : "клинок", big, pl.Blocking ? new Color(1f, 0.85f, 0.3f) : new Color(0.4f, 0.95f, 1f));
            else Label(W - 320, H - 76, 300, 40, pl.Mag[pl.Weapon] + " / " + pl.Reserve[pl.Weapon], big, pl.Mag[pl.Weapon] == 0 ? new Color(1, 0.3f, 0.3f) : new Color(0.4f, 0.95f, 1f));
            if (pl.ReloadFrac > 0) { R(W / 2 - 60, H / 2 + 40, 120, 4, new Color(0, 0, 0, 0.5f)); R(W / 2 - 60, H / 2 + 40, 120 * pl.ReloadFrac, 4, new Color(0.4f, 0.95f, 1f)); }
            for (int i = 0; i < 5; i++) if (pl.Has[i]) Label(W - 320 + i * 28, H - 128, 30, 24, (i + 1).ToString(), small, i == pl.Weapon ? new Color(1, 0.85f, 0.2f) : new Color(1, 1, 1, 0.4f));
            }
            // счётчик врагов поблизости и подсказки
            int alert = 0; foreach (var e in Enemy.All) if (!e.Dead && e.State == 2) alert++;
            if (alert > 0) Label(W / 2 - 120, 20, 240, 30, "БОЙ · противников: " + alert, mid, new Color(1, 0.3f, 0.3f));
            for (int i = 0; i < notes.Count; i++) Label(W / 2 - 330, H - 160 - (notes.Count - 1 - i) * 22, 900, 24, notes[i].s, small, new Color(0.5f, 1f, 0.7f, Mathf.Clamp01(notes[i].t)));
            if (cashT > 0) Label(W - 320, 70, 300, 24, "+" + cash + " кр", mid, new Color(1f, 0.85f, 0.3f, Mathf.Clamp01(cashT)));
            StoryPanel(W, H);
            if (savedT > 0) Label(W - 320, 96, 300, 24, "◆ СОХРАНЕНО", small, new Color(0.5f, 1f, 0.7f, Mathf.Clamp01(savedT)));
            if (ShowHelp)
                Label(30, H - 30, 1400, 24, Keys.Help(), small, new Color(0.6f, 0.9f, 1f, 0.5f));

            ExoPanel(W, H);
            if (pl.Dead)
            {
                R(0, 0, W, H, new Color(0.15f, 0, 0, 0.45f));
                Label(0, H / 2 - 60, W, 60, "ВЫ ПОГИБЛИ", center, new Color(1, 0.25f, 0.25f));
                Label(W / 2 - 200, H / 2 + 10, 400, 30, "F — очнуться в клинике Марты", mid, Color.white);
                if (Save.Exists) Label(W / 2 - 200, H / 2 + 42, 500, 30, "L — загрузить последнее сохранение", mid, new Color(1, 1, 1, 0.75f));
            }
        }
    }
}
