using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;


namespace Signal
{
    public enum Act { Fwd, Back, Left, Right, Sprint, Crouch, Jump, Use, Reload, Inspect, W1, W2, W3, W4, W5, Grenade, Stim, Dash, LeanL, LeanR, Scan, Chrono, Exo, ExoSwap, Antigrav, GravField, Map, Journal, Perks, Fire, Aim, Holster }

    // Переназначаемое управление: у каждого действия слот «клавиатура/мышь» и слот «геймпад».
    // Код слота клавиатуры: < 1000 — клавиша (Key), 1000+n — кнопка мыши (0 левая, 1 правая, 2 средняя, 3 «назад», 4 «вперёд»).
    // Код слота геймпада: GamepadButton + 1, 0 — не назначено. Хранится в PlayerPrefs ("key_<имя>", "pad_<имя>").
    // Навигация по меню, цифры скриптов деки и ответов в диалогах, Enter/Esc не переназначаются.
    public static class Keys
    {
        public static readonly string[] Name = {
            "Вперёд", "Назад", "Влево", "Вправо", "Бег / ручник", "Присесть / вниз", "Прыжок / вверх", "Действие, разговор, машина", "Перезарядка", "Осмотреть оружие",
            "Пистолет", "Пистолет-пулемёт", "Дробовик", "Винтовка", "Катана", "Граната", "Стимулятор", "Рывок", "Выглянуть влево (с прицелом)", "Выглянуть вправо (с прицелом)",
            "Сканер деки (держать)", "«Хронос»", "Надеть / снять «Атлант»", "Сменить корпус каркаса", "Антиграв (в каркасе)", "Гравиполе (в каркасе)", "Карта", "Журнал", "Атрибуты и навыки",
            "Огонь / удар", "Прицел / блок / волна", "Убрать / достать оружие" };
        public const int MOUSE = 1000;
        static readonly int[] Def = {
            (int)Key.W, (int)Key.S, (int)Key.A, (int)Key.D, (int)Key.LeftShift, (int)Key.LeftCtrl, (int)Key.Space, (int)Key.F, (int)Key.R, (int)Key.T,
            (int)Key.Digit1, (int)Key.Digit2, (int)Key.Digit3, (int)Key.Digit4, (int)Key.Digit5, (int)Key.G, (int)Key.X, (int)Key.Q, (int)Key.Q, (int)Key.E,
            (int)Key.Tab, (int)Key.Z, (int)Key.V, (int)Key.B, (int)Key.E, (int)Key.G, (int)Key.M, (int)Key.J, (int)Key.P,
            MOUSE + 0, MOUSE + 1, (int)Key.H };
        static int P(GamepadButton b) => (int)b + 1;
        static readonly int[] DefPad = {
            0, 0, 0, 0, P(GamepadButton.LeftStick), P(GamepadButton.East), P(GamepadButton.South), P(GamepadButton.North), P(GamepadButton.West), 0,
            P(GamepadButton.DpadUp), P(GamepadButton.DpadRight), P(GamepadButton.DpadDown), P(GamepadButton.DpadLeft), 0, P(GamepadButton.RightShoulder), 0, P(GamepadButton.LeftShoulder), 0, 0,
            P(GamepadButton.RightStick), 0, 0, 0, P(GamepadButton.North), P(GamepadButton.RightShoulder), P(GamepadButton.Select), 0, 0,
            P(GamepadButton.RightTrigger), P(GamepadButton.LeftTrigger), 0 };
        public static readonly int[] Cur = (int[])Def.Clone(), Pad = (int[])DefPad.Clone();
        public static int Count => Def.Length;

        public static void Load()
        {
            for (int i = 0; i < Def.Length; i++)
            {
                int k = PlayerPrefs.GetInt("key_" + (Act)i, Def[i]);
                Cur[i] = k >= MOUSE ? (k <= MOUSE + 4 ? k : Def[i]) : System.Enum.IsDefined(typeof(Key), k) && k != (int)Key.None ? k : Def[i];
                int p = PlayerPrefs.GetInt("pad_" + (Act)i, DefPad[i]);
                Pad[i] = p == 0 || System.Enum.IsDefined(typeof(GamepadButton), p - 1) ? p : DefPad[i];
            }
        }
        public static void Store()
        {
            for (int i = 0; i < Def.Length; i++) { PlayerPrefs.SetInt("key_" + (Act)i, Cur[i]); PlayerPrefs.SetInt("pad_" + (Act)i, Pad[i]); }
            PlayerPrefs.Save();
        }
        public static void Reset() { for (int i = 0; i < Def.Length; i++) { Cur[i] = Def[i]; Pad[i] = DefPad[i]; } Store(); }
        public static void Set(Act a, int code) { Cur[(int)a] = code; Store(); }
        public static void SetPad(Act a, int code) { Pad[(int)a] = code; Store(); }

        static ButtonControl Ctl(int code)
        {
            if (code >= MOUSE)
            {
                var ms = Mouse.current; if (ms == null) return null;
                switch (code - MOUSE) { case 0: return ms.leftButton; case 1: return ms.rightButton; case 2: return ms.middleButton; case 3: return ms.backButton; default: return ms.forwardButton; }
            }
            var kb = Keyboard.current; return kb == null || code <= 0 ? null : kb[(Key)code];
        }
        static ButtonControl PadCtl(int a) { var gp = Gamepad.current; int p = Pad[a]; return gp == null || p == 0 ? null : gp[(GamepadButton)(p - 1)]; }
        public static bool Down(Act a)
        {
            var c = Ctl(Cur[(int)a]); if (c != null && c.wasPressedThisFrame) return true;
            var g = PadCtl((int)a); return g != null && g.wasPressedThisFrame;
        }
        // «Присесть» по умолчанию на Ctrl, но C тоже работает, пока Ctrl не переназначен.
        public static bool Held(Act a)
        {
            var c = Ctl(Cur[(int)a]); if (c != null && c.isPressed) return true;
            var g = PadCtl((int)a); if (g != null && g.isPressed) return true;
            return a == Act.Crouch && Cur[(int)a] == Def[(int)a] && Keyboard.current != null && Keyboard.current.cKey.isPressed;
        }

        // Аналоговые стики геймпада: движение (левый) и обзор (правый), с мёртвой зоной.
        static Vector2 Dz(Vector2 v) { float m = v.magnitude; return m < 0.18f ? Vector2.zero : v * ((m - 0.18f) / (0.82f * m)); }
        public static Vector2 PadMove => Gamepad.current == null ? Vector2.zero : Dz(Gamepad.current.leftStick.ReadValue());
        public static Vector2 PadLook => Gamepad.current == null ? Vector2.zero : Dz(Gamepad.current.rightStick.ReadValue());
        // Направление ходьбы/руления: клавиши + левый стик, длина не больше 1.
        public static Vector2 Move()
        {
            var v = new Vector2((Held(Act.Right) ? 1 : 0) - (Held(Act.Left) ? 1 : 0), (Held(Act.Fwd) ? 1 : 0) - (Held(Act.Back) ? 1 : 0)) + PadMove;
            return v.sqrMagnitude > 1 ? v.normalized : v;
        }
        // Нажатие любой кнопки геймпада в этом кадре (для переназначения).
        public static int PadPressed()
        {
            var gp = Gamepad.current; if (gp == null) return 0;
            foreach (GamepadButton b in System.Enum.GetValues(typeof(GamepadButton)))
            {
                if (b == GamepadButton.Start) continue; // Start — пауза
                var c = gp[b]; if (c != null && c.wasPressedThisFrame) return P(b);
            }
            return 0;
        }
        public static int MousePressed()
        {
            var ms = Mouse.current; if (ms == null) return 0;
            for (int i = 0; i < 5; i++) if (Ctl(MOUSE + i).wasPressedThisFrame) return MOUSE + i;
            return 0;
        }

        // Короткое имя для подсказок: клавиатура/мышь, а если играют геймпадом — кнопка геймпада.
        public static bool UsingPad;
        public static string N(Act a) => UsingPad && Pad[(int)a] != 0 ? PadName(Pad[(int)a]) : CodeName(Cur[(int)a]);
        public static string NPad(Act a) => Pad[(int)a] == 0 ? "—" : PadName(Pad[(int)a]);
        public static string NKey(Act a) => CodeName(Cur[(int)a]);
        public static string CodeName(int code)
        {
            if (code >= MOUSE) { string[] m = { "ЛКМ", "ПКМ", "СКМ", "Мышь 4", "Мышь 5" }; return m[Mathf.Clamp(code - MOUSE, 0, 4)]; }
            var k = (Key)code;
            switch (k)
            {
                case Key.Space: return "Пробел";
                case Key.LeftShift: case Key.RightShift: return "Shift";
                case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                case Key.LeftAlt: case Key.RightAlt: return "Alt";
                case Key.Tab: return "Tab";
                case Key.Backquote: return "`";
                case Key.CapsLock: return "Caps";
                case Key.Enter: return "Enter";
                case Key.Backspace: return "Backspace";
            }
            if (k >= Key.Digit1 && k <= Key.Digit9) return ((int)(k - Key.Digit1) + 1).ToString();
            if (k == Key.Digit0) return "0";
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return "Num" + (int)(k - Key.Numpad0);
            return k.ToString();
        }
        // Геймпады PlayStation (DualShock 3, DualShock 4, DualSense) Input System распознаёт сам — они такие же Gamepad.
        // Отличаются только надписи на кнопках: показываем их, если сейчас играют таким геймпадом.
        public enum PadStyle { Xbox, PS3, PS4, PS5 }
        public static PadStyle Style
        {
            get
            {
                var gp = Gamepad.current;
                if (gp is UnityEngine.InputSystem.DualShock.DualSenseGamepadHID) return PadStyle.PS5;
                if (gp is UnityEngine.InputSystem.DualShock.DualShock3GamepadHID) return PadStyle.PS3;
                if (gp is UnityEngine.InputSystem.DualShock.DualShockGamepad) return PadStyle.PS4;
                return PadStyle.Xbox;
            }
        }
        public static string PadA => PadName(P(GamepadButton.South));
        public static string PadB => PadName(P(GamepadButton.East));
        static string PsName(GamepadButton b, PadStyle st)
        {
            switch (b)
            {
                case GamepadButton.South: return "Крест"; case GamepadButton.East: return "Круг"; case GamepadButton.West: return "Квадрат"; case GamepadButton.North: return "Треугольник";
                case GamepadButton.LeftShoulder: return "L1"; case GamepadButton.RightShoulder: return "R1";
                case GamepadButton.LeftTrigger: return "L2"; case GamepadButton.RightTrigger: return "R2";
                case GamepadButton.LeftStick: return "L3"; case GamepadButton.RightStick: return "R3";
                case GamepadButton.Select: return st == PadStyle.PS3 ? "Select" : st == PadStyle.PS4 ? "Share" : "Create";
                case GamepadButton.Start: return st == PadStyle.PS3 ? "Start" : "Options";
            }
            return null;
        }
        public static string PadName(int p)
        {
            var b = (GamepadButton)(p - 1); var st = Style;
            if (st != PadStyle.Xbox) { var ps = PsName(b, st); if (ps != null) return ps; }
            switch (b)
            {
                case GamepadButton.South: return "A"; case GamepadButton.East: return "B"; case GamepadButton.West: return "X"; case GamepadButton.North: return "Y";
                case GamepadButton.LeftShoulder: return "LB"; case GamepadButton.RightShoulder: return "RB";
                case GamepadButton.LeftTrigger: return "LT"; case GamepadButton.RightTrigger: return "RT";
                case GamepadButton.LeftStick: return "L3"; case GamepadButton.RightStick: return "R3";
                case GamepadButton.Select: return "Back"; case GamepadButton.Start: return "Start";
                case GamepadButton.DpadUp: return "D↑"; case GamepadButton.DpadDown: return "D↓"; case GamepadButton.DpadLeft: return "D←"; case GamepadButton.DpadRight: return "D→";
            }
            return ((GamepadButton)(p - 1)).ToString();
        }
        // Следим, чем играют сейчас, чтобы подсказки показывали нужные кнопки.
        public static void Track()
        {
            var gp = Gamepad.current;
            if (gp != null && (PadMove != Vector2.zero || PadLook != Vector2.zero || PadPressed() != 0)) UsingPad = true;
            else if ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4)) UsingPad = false;
        }
        // Подсказки вида «F — говорить» показывают текущую клавишу действия.
        public static string F(string s) => s != null && s.StartsWith("F — ") ? N(Act.Use) + s.Substring(1) : s;
        static string Wasd => UsingPad ? "Левый стик" : N(Act.Fwd) + N(Act.Left) + N(Act.Back) + N(Act.Right);
        public static string Help() =>
            Wasd + " · " + N(Act.Sprint) + " бег · " + N(Act.Crouch) + " присесть · " + N(Act.Jump) + " прыжок · " + N(Act.Fire) + " огонь · " + N(Act.Aim) + " прицел (катана — блок) · " + N(Act.Aim) + "+" + N(Act.LeanL) + "/" + N(Act.LeanR) + " выглянуть · " +
            N(Act.W1) + "–" + N(Act.W5) + " оружие · " + N(Act.Holster) + " убрать · " + N(Act.Reload) + " перезарядка · " + N(Act.Inspect) + " осмотр · " + N(Act.Stim) + " стим · " + N(Act.Grenade) + " граната · " + N(Act.Scan) + " сканер · " +
            N(Act.Dash) + " рывок · " + N(Act.Chrono) + " «Хронос» · " + N(Act.Exo) + " каркас · " + N(Act.Use) + " действие · " + N(Act.Perks) + " атрибуты · Esc меню";
        public static string Journal() =>
            Wasd + " — ходьба · " + N(Act.Sprint) + " — бег · " + N(Act.Crouch) + " — присесть · " + N(Act.Jump) + " — прыжок (у уступа — подтянуться)\n" +
            N(Act.Fire) + " — огонь · " + N(Act.Aim) + " — прицел · " + N(Act.W1) + "–" + N(Act.W4) + " — оружие · " + N(Act.Holster) + " — убрать оружие · " + N(Act.Reload) + " — перезарядка · " + N(Act.Inspect) + " — осмотреть оружие · " + N(Act.Stim) + " — стимулятор\n" +
            N(Act.Dash) + " — рывок · " + N(Act.Chrono) + " — «Хронос» (импланты) · " + N(Act.Grenade) + " — граната · " + N(Act.Use) + " за спиной ничего не подозревающего врага — бесшумно устранить\n" +
            N(Act.Scan) + " — сканер деки, 1–7 — скрипты · " + N(Act.Aim) + "+" + N(Act.LeanL) + "/" + N(Act.LeanR) + " — выглянуть · " + N(Act.W5) + " — катана (" + N(Act.Aim) + " — блок)\n" +
            N(Act.Use) + " — действие, разговор, машина · " + N(Act.Exo) + " — «Атлант» · " + N(Act.ExoSwap) + " — сменить корпус\n" +
            "В каркасе: " + N(Act.Aim) + " волна · " + N(Act.Antigrav) + " антиграв · " + N(Act.GravField) + " гравиполе\n" +
            N(Act.Map) + " — карта · " + N(Act.Journal) + " — журнал · " + N(Act.Perks) + " — атрибуты и навыки (6–9) · Esc — пауза\nКлавиши, кнопки мыши и геймпада меняются в Настройки → Управление и клавиши.";
        // Клавиши, которые нельзя назначить: они заняты меню.
        public static bool Reserved(Key k) => k == Key.Escape || k == Key.Enter || k == Key.NumpadEnter;
    }
}
