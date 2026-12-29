using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace Signal
{
    // Настройки (хранятся в PlayerPrefs).
    public static class Cfg
    {
        public static float Master = 0.9f, Music = 0.6f, Effects = 1f, Sens = 1f, Fov = 72, Vibration = 0.75f;
        public static bool InvertY, Fullscreen = true, Help = true, AimToggle, CrouchToggle;
        public static int Diff = 1, Quality = -1, Preset = 2;
        public static readonly string[] PresetName = { "низкие", "средние", "высокие" };
        public static readonly string[] DiffName = { "Лёгкая", "Нормальная", "Сложная" };
        public static readonly float[] DiffMul = { 0.55f, 1f, 1.5f };
        public static void Load()
        {
            Master = PlayerPrefs.GetFloat("master", Master); Music = PlayerPrefs.GetFloat("music", Music); Effects = PlayerPrefs.GetFloat("fx", Effects);
            Sens = PlayerPrefs.GetFloat("sens", Sens); Fov = PlayerPrefs.GetFloat("fov", Fov);
            InvertY = PlayerPrefs.GetInt("invy", 0) == 1; Fullscreen = PlayerPrefs.GetInt("full", 1) == 1; Help = PlayerPrefs.GetInt("help", 1) == 1; AimToggle = PlayerPrefs.GetInt("aimtog", 0) == 1; Vibration = PlayerPrefs.GetFloat("vib", Vibration); CrouchToggle = PlayerPrefs.GetInt("crouchtog", 0) == 1;
            Diff = PlayerPrefs.GetInt("diff", Diff); Preset = PlayerPrefs.GetInt("preset", Preset); Quality = PlayerPrefs.GetInt("quality", QualitySettings.GetQualityLevel());
            Keys.Load();
        }
        public static void Store()
        {
            PlayerPrefs.SetFloat("master", Master); PlayerPrefs.SetFloat("music", Music); PlayerPrefs.SetFloat("fx", Effects);
            PlayerPrefs.SetFloat("sens", Sens); PlayerPrefs.SetFloat("fov", Fov);
            PlayerPrefs.SetInt("invy", InvertY ? 1 : 0); PlayerPrefs.SetInt("full", Fullscreen ? 1 : 0); PlayerPrefs.SetInt("help", Help ? 1 : 0); PlayerPrefs.SetInt("aimtog", AimToggle ? 1 : 0); PlayerPrefs.SetFloat("vib", Vibration); PlayerPrefs.SetInt("crouchtog", CrouchToggle ? 1 : 0);
            PlayerPrefs.SetInt("diff", Diff); PlayerPrefs.SetInt("quality", Quality); PlayerPrefs.SetInt("preset", Preset);
            PlayerPrefs.Save();
        }
        public static void Apply(bool screen)
        {
            AudioListener.volume = Master;
            if (Sfx.I != null) { Sfx.I.Volume = Effects; Sfx.I.SetMusic(Music); }
            if (Hud.I != null) Hud.I.ShowHelp = Help;
            if (Atmos.I != null) Atmos.I.ApplyPreset(Preset);
            if (People.I != null) People.I.SetCrowd(Preset == 0 ? 0.4f : Preset == 1 ? 0.7f : 1f);
            if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality) QualitySettings.SetQualityLevel(Quality, true);
            if (screen)
            {
                if (Fullscreen && Screen.fullScreenMode != FullScreenMode.FullScreenWindow) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                else if (!Fullscreen && Screen.fullScreenMode != FullScreenMode.Windowed) Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            }
        }
    }

    // Главное меню (с пролётом камеры над городом), пауза, настройки, карта, журнал.
    public class Menu : MonoBehaviour
    {
        public static Menu I;
        public enum Mode { None, Main, Pause, Settings, Map, Journal, Confirm, Controls, Choose }
        public Mode M = Mode.None;
        Mode back;
        int sel;
        Camera cam;
        float t;
        GUIStyle title, item, small, mid, wrap;
        Action confirmYes; string confirmText;
        public static bool Blocking => I != null && I.M != Mode.None;
        public static bool Paused => I != null && I.M != Mode.None && I.M != Mode.Main && I.back != Mode.Main;

        public void Setup()
        {
            I = this;
            var go = new GameObject("MenuCamera"); go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500;
            go.AddComponent<HDAdditionalCameraData>().antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            cam.enabled = false;
        }

        public void ShowMain()
        {
            M = Mode.Main; back = Mode.Main; sel = 0;
            Player.I.Cam.enabled = false; cam.enabled = true;
            Atmos.I.Focus(cam.transform);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        void LeaveMain()
        {
            M = Mode.None; cam.enabled = false; Player.I.Cam.enabled = true; Atmos.I.Focus(Player.I.Cam.transform);
            Player.I.Locked = true;
        }
        public void Pause()
        {
            M = Mode.Pause; back = Mode.Pause; sel = 0;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        public void Resume()
        {
            M = Mode.None; AudioListener.pause = false;
            Player.I.Locked = true;
        }
        public void Open(Mode m) { back = M == Mode.None ? Mode.None : (M == Mode.Main ? Mode.Main : Mode.Pause); M = m; sel = 0; if (back != Mode.Main) AudioListener.pause = m != Mode.Map && m != Mode.Journal; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        void Back()
        {
            if (back == Mode.None) { Resume(); return; }
            M = back; sel = 0;
            if (back == Mode.Pause) AudioListener.pause = true;
        }

        // ---------- пункты меню ----------
        struct It { public string text; public Action act; public bool off; public It(string t, Action a, bool o = false) { text = t; act = a; off = o; } }
        List<It> Items()
        {
            var l = new List<It>();
            switch (M)
            {
                case Mode.Main:
                    l.Add(new It(Save.Exists ? "Продолжить" : "Продолжить — нет сохранения", () => { if (Save.Read()) LeaveMain(); }, !Save.Exists));
                    l.Add(new It("Новая игра", () => { if (Save.Exists) Ask("Начать заново? Сохранение будет перезаписано при первом автосохранении.", () => { M = Mode.Choose; sel = 0; }); else { M = Mode.Choose; sel = 0; } }));
                    l.Add(new It("Настройки", () => Open(Mode.Settings)));
                    l.Add(new It("Выход", Application.Quit));
                    break;
                case Mode.Pause:
                    l.Add(new It("Продолжить", Resume));
                    l.Add(new It("Сохранить игру", () => { if (Save.Write()) Hud.I.Note("Игра сохранена"); else Hud.I.Note("Сейчас сохраниться нельзя"); Resume(); }));
                    l.Add(new It("Загрузить сохранение", () => Ask("Загрузить последнее сохранение? Несохранённый прогресс пропадёт.", () => { PlayerPrefs.SetInt("autoload", 1); PlayerPrefs.Save(); Reload(); }), !Save.Exists));
                    l.Add(new It("Карта (M)", () => Open(Mode.Map)));
                    l.Add(new It("Журнал (J)", () => Open(Mode.Journal)));
                    l.Add(new It("Настройки", () => Open(Mode.Settings)));
                    l.Add(new It("Главное меню", () => Ask("Выйти в главное меню? Несохранённый прогресс пропадёт.", Reload)));
                    l.Add(new It("Выйти из игры", () => Ask("Выйти из игры? Несохранённый прогресс пропадёт.", Application.Quit)));
                    break;
                case Mode.Settings:
                    l.Add(new It("Общая громкость: " + Pct(Cfg.Master), null));
                    l.Add(new It("Музыка: " + Pct(Cfg.Music), null));
                    l.Add(new It("Эффекты: " + Pct(Cfg.Effects), null));
                    l.Add(new It("Чувствительность мыши: " + Cfg.Sens.ToString("0.0"), null));
                    l.Add(new It("Инверсия мыши по вертикали: " + (Cfg.InvertY ? "да" : "нет"), null));
                    l.Add(new It("Поле зрения: " + Mathf.RoundToInt(Cfg.Fov) + "°", null));
                    l.Add(new It("Сложность: " + Cfg.DiffName[Cfg.Diff], null));
                    l.Add(new It("Экран: " + (Cfg.Fullscreen ? "во весь экран" : "в окне"), null));
                    l.Add(new It("Качество графики: " + (Cfg.Quality >= 0 && Cfg.Quality < QualitySettings.names.Length ? QualitySettings.names[Cfg.Quality] : "—"), null));
                    l.Add(new It("Эффекты и толпа: " + Cfg.PresetName[Cfg.Preset] + (Cfg.Preset == 0 ? " (без объёмного тумана, 40% прохожих)" : Cfg.Preset == 1 ? " (70% прохожих)" : ""), null));
                    l.Add(new It("Подсказки управления: " + (Cfg.Help ? "показывать" : "скрыть"), null));
                    l.Add(new It("Прицел: " + (Cfg.AimToggle ? "нажать — включить, ещё раз — выключить" : "удерживать"), null));
                    l.Add(new It("Присесть: " + (Cfg.CrouchToggle ? "нажать — включить, ещё раз — выключить" : "удерживать"), null));
                    l.Add(new It("Вибрация геймпада: " + (Cfg.Vibration <= 0 ? "выключена" : Pct(Cfg.Vibration)), null));
                    l.Add(new It("Управление и клавиши…", () => { M = Mode.Controls; sel = 0; waitKey = -1; }));
                    l.Add(new It("Назад", () => { Cfg.Store(); Back(); }));
                    break;
                case Mode.Controls:
                    for (int i = 0; i < Keys.Count; i++)
                    {
                        int k = i;
                        l.Add(new It(Keys.Name[i] + ":  " + (waitKey == i ? "нажмите клавишу, кнопку мыши или геймпада…" : Keys.NKey((Act)i) + "   ·   " + Keys.NPad((Act)i)), () => { waitKey = k; waitT = 0.15f; }));
                    }
                    l.Add(new It("Сбросить по умолчанию", () => { Keys.Reset(); Hud.I?.Note("Клавиши сброшены"); }));
                    l.Add(new It("Назад", () => { M = Mode.Settings; sel = SETTINGS_ADJ; }));
                    break;
                case Mode.Choose: // выбор режима новой игры
                    l.Add(new It("Сын улиц — играть за Эхо", () => NewGame(false)));
                    l.Add(new It("Корпорат — играть за Молоха", () => NewGame(true)));
                    l.Add(new It("Назад", () => { M = Mode.Main; sel = 1; }));
                    break;
                case Mode.Confirm:
                    l.Add(new It("Да", () => { var a = confirmYes; M = back; a?.Invoke(); }));
                    l.Add(new It("Нет", () => { M = back; sel = 0; }));
                    break;
            }
            return l;
        }
        const int SETTINGS_ADJ = 14; // первые 14 пунктов настроек меняются стрелками
        int waitKey = -1;             // ждём клавишу для этого действия
        float waitT;                  // короткая пауза, чтобы клик по строке не стал новой кнопкой
        static string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
        void Ask(string text, Action yes) { confirmText = text; confirmYes = yes; back = M; M = Mode.Confirm; sel = 1; }
        void NewGame(bool corp) { LeaveMain(); Story.I.NewGame(true, corp); }
        public void TestChoose(int s) { M = Mode.Choose; sel = s; }
        static readonly string[] CHOOSE_DESC = {
            "Основной сюжет. Ты — Эхо: очнулся в подпольной клинике без памяти, её забрал «Гелиос Кредит» как залог. Друзья с нижних ярусов, банды, заказы и путь в архив башни.",
            "Ты — Молох, главный взыскатель «Гелиос Кредит». Тебя только что собрали в лаборатории. Пулемёт, ракетный залп, броня — и список должников. Задания выдаёт доктор Вейс.",
            "" };
        static void Reload() { AudioListener.pause = false; Time.timeScale = 1; SceneManager.LoadScene(0); }

        // Изменить значение настройки стрелками / кликом.
        void Adjust(int i, int dir)
        {
            switch (i)
            {
                case 0: Cfg.Master = Mathf.Clamp01(Mathf.Round((Cfg.Master + dir * 0.1f) * 10) / 10); break;
                case 1: Cfg.Music = Mathf.Clamp01(Mathf.Round((Cfg.Music + dir * 0.1f) * 10) / 10); break;
                case 2: Cfg.Effects = Mathf.Clamp01(Mathf.Round((Cfg.Effects + dir * 0.1f) * 10) / 10); break;
                case 3: Cfg.Sens = Mathf.Clamp(Mathf.Round((Cfg.Sens + dir * 0.1f) * 10) / 10, 0.2f, 3f); break;
                case 4: Cfg.InvertY = !Cfg.InvertY; break;
                case 5: Cfg.Fov = Mathf.Clamp(Cfg.Fov + dir * 2, 60, 100); break;
                case 6: Cfg.Diff = (Cfg.Diff + dir + 3) % 3; break;
                case 7: Cfg.Fullscreen = !Cfg.Fullscreen; break;
                case 8: { int n = QualitySettings.names.Length; Cfg.Quality = ((Cfg.Quality < 0 ? 0 : Cfg.Quality) + dir + n) % n; } break;
                case 9: Cfg.Preset = (Cfg.Preset + dir + 3) % 3; break;
                case 10: Cfg.Help = !Cfg.Help; break;
                case 11: Cfg.AimToggle = !Cfg.AimToggle; break;
                case 12: Cfg.CrouchToggle = !Cfg.CrouchToggle; break;
                case 13: Cfg.Vibration = Mathf.Clamp01(Mathf.Round((Cfg.Vibration + dir * 0.25f) * 4) / 4); Rumble.Add(0.7f, 0.7f, 0.3f); break; // пробный толчок
            }
            Sfx.I.Play(Sfx.I.ui, 0.5f, 1.2f);
            Cfg.Apply(i == 7);
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            t += udt;
            var kb = Keyboard.current;
            if (M == Mode.Main)
            {
                // медленный облёт города вокруг башни «Гелиоса»
                float a = t * 0.05f;
                Vector3 c = new Vector3(330, 0, 330);
                cam.transform.position = c + new Vector3(Mathf.Sin(a) * 260, 95 + Mathf.Sin(t * 0.13f) * 12, Mathf.Cos(a) * 260);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(470, 60, 470) - cam.transform.position);
            }
            Keys.Track();
            Rumble.Update(udt, M != Mode.None && M != Mode.Settings);
            if (kb == null) return;
            var gp = Gamepad.current;
            bool padUp = gp != null && gp.dpad.up.wasPressedThisFrame, padDown = gp != null && gp.dpad.down.wasPressedThisFrame;
            bool padLeft = gp != null && gp.dpad.left.wasPressedThisFrame, padRight = gp != null && gp.dpad.right.wasPressedThisFrame;
            bool padOk = gp != null && gp.buttonSouth.wasPressedThisFrame, padBack = gp != null && (gp.buttonEast.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
            bool gameplay = M == Mode.None && !Cut.Playing && Story.I != null && !Story.I.InDialog && !Story.I.InShop && Player.I != null && !Player.I.Dead;
            if (gameplay)
            {
                if (kb.escapeKey.wasPressedThisFrame || (gp != null && gp.startButton.wasPressedThisFrame)) { Pause(); return; }
                if (Keys.Down(Act.Map) || TouchPad(gp)) { Open(Mode.Map); return; }
                if (Keys.Down(Act.Journal)) { Open(Mode.Journal); return; }
                return;
            }
            if (M == Mode.None) return;
            if ((M == Mode.Map && (Keys.Down(Act.Map) || TouchPad(gp))) || (M == Mode.Journal && Keys.Down(Act.Journal))) { Back(); return; }
            if (M == Mode.Controls && waitKey >= 0)
            {
                // переназначение: первая нажатая клавиша или кнопка мыши — в слот клавиатуры, кнопка геймпада — в слот геймпада.
                // Esc или Start — отмена, Backspace — снять кнопку геймпада.
                waitT -= udt;
                if (kb.escapeKey.wasPressedThisFrame || (gp != null && gp.startButton.wasPressedThisFrame)) { waitKey = -1; return; }
                if (waitT > 0) return;
                if (kb.backspaceKey.wasPressedThisFrame) { Keys.SetPad((Act)waitKey, 0); waitKey = -1; Sfx.I.Play(Sfx.I.ui, 0.6f, 1.2f); return; }
                int pc = Keys.PadPressed();
                if (pc != 0) { Keys.SetPad((Act)waitKey, pc); waitKey = -1; Sfx.I.Play(Sfx.I.ui, 0.6f, 1.2f); return; }
                int mc = Keys.MousePressed();
                if (mc != 0) { Keys.Set((Act)waitKey, mc); waitKey = -1; Sfx.I.Play(Sfx.I.ui, 0.6f, 1.2f); return; }
                foreach (var kc in kb.allKeys)
                    if (kc != null && kc.wasPressedThisFrame && !Keys.Reserved(kc.keyCode))
                    {
                        Keys.Set((Act)waitKey, (int)kc.keyCode); waitKey = -1;
                        Sfx.I.Play(Sfx.I.ui, 0.6f, 1.2f);
                        break;
                    }
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame || padBack)
            {
                if (M == Mode.Pause) Resume();
                else if (M == Mode.Controls) { M = Mode.Settings; sel = SETTINGS_ADJ; }
                else if (M == Mode.Settings) { Cfg.Store(); Back(); }
                else if (M == Mode.Confirm) { M = back; sel = 0; }
                else if (M != Mode.Main) Back();
                return;
            }
            var items = Items();
            if (items.Count == 0) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || padUp) { sel = (sel + items.Count - 1) % items.Count; Sfx.I.Play(Sfx.I.ui, 0.4f); }
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || padDown) { sel = (sel + 1) % items.Count; Sfx.I.Play(Sfx.I.ui, 0.4f); }
            if (M == Mode.Settings && sel < SETTINGS_ADJ)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || padLeft) Adjust(sel, -1);
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || padRight || padOk) Adjust(sel, 1);
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || padOk) Activate(items, sel);
        }
        // нажатие на тачпад DualShock 4 / DualSense — карта, как принято на PlayStation
        static bool TouchPad(Gamepad gp) => gp is UnityEngine.InputSystem.DualShock.DualShockGamepad ds && ds.touchpadButton != null && ds.touchpadButton.wasPressedThisFrame;
        void Activate(List<It> items, int i)
        {
            if (i < 0 || i >= items.Count || items[i].off) { Sfx.I.Play(Sfx.I.deny, 0.4f); return; }
            Sfx.I.Play(Sfx.I.ui, 0.6f, 0.8f);
            items[i].act?.Invoke();
        }

        // ---------- рисование ----------
        static void R(float x, float y, float w, float h, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); GUI.color = o; }
        void L(float x, float y, float w, float h, string s, GUIStyle st, Color c)
        {
            var o = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, c.a * 0.7f); GUI.Label(new Rect(x + 2, y + 2, w, h), s, st);
            st.normal.textColor = c; GUI.Label(new Rect(x, y, w, h), s, st); st.normal.textColor = o;
        }
        void OnGUI()
        {
            if (M == Mode.None) return;
            GUI.depth = -10;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold };
                item = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                mid = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                wrap = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            }
            float W = Screen.width, H = Screen.height;
            if (M == Mode.Map) { DrawMap(W, H); return; }
            if (M == Mode.Journal) { DrawJournal(W, H); return; }
            // затемнение слева, заголовок, список пунктов
            R(0, 0, W, H, new Color(0, 0, 0, M == Mode.Main ? 0.25f : 0.55f));
            bool ctl = M == Mode.Controls;
            R(0, 0, ctl ? Mathf.Min(W, 1300) : 640, H, new Color(0.01f, 0.01f, 0.03f, ctl ? 0.8f : 0.65f));
            float jx = UnityEngine.Random.value < 0.04f ? UnityEngine.Random.Range(-6f, 6f) : 0;
            L(60 + jx - 3, 70, 900, 80, "ОСТАТОЧНЫЙ", title, new Color(0.2f, 0.9f, 1f, 0.5f));
            L(60 + jx + 3, 70, 900, 80, "ОСТАТОЧНЫЙ", title, new Color(1f, 0.2f, 0.45f, 0.5f));
            L(60 + jx, 70, 900, 80, "ОСТАТОЧНЫЙ", title, Color.white);
            L(60, 140, 900, 80, "СИГНАЛ", title, new Color(1f, 0.25f, 0.4f));
            string sub = M == Mode.Main ? "Меридиан. Город, построенный в долг." : M == Mode.Pause ? "ПАУЗА" : M == Mode.Settings ? "НАСТРОЙКИ" : ctl ? "УПРАВЛЕНИЕ" : M == Mode.Choose ? "ВЫБЕРИ ПУТЬ" : "";
            L(64, 222, 600, 30, sub, mid, new Color(0.7f, 0.9f, 1f, 0.8f));
            if (M == Mode.Confirm) L(64, 270, 520, 80, confirmText, wrap, new Color(1f, 0.85f, 0.4f));
            if (M == Mode.Choose && sel >= 0 && sel < CHOOSE_DESC.Length) L(64, 470, 540, 160, CHOOSE_DESC[sel], wrap, new Color(0.8f, 0.92f, 1f, 0.85f));
            var items = Items();
            int perCol = ctl ? (items.Count + 1) / 2 : 999;
            float y0 = M == Mode.Confirm ? 360 : M == Mode.Settings || ctl ? 262 : 290, step = ctl ? Mathf.Min(36, (H - 310) / perCol) : M == Mode.Settings ? Mathf.Min(38, (H - 330) / 16f) : 52;
            for (int i = 0; i < items.Count; i++)
            {
                var r = ctl ? new Rect(56 + (i / perCol) * 610, y0 + (i % perCol) * step, 580, step - 4) : new Rect(56, y0 + i * step, 560, step - 6);
                bool hover = r.Contains(Event.current.mousePosition);
                if (hover && Event.current.type == EventType.MouseMove) sel = i;
                if (hover) sel = i;
                bool on = i == sel;
                if (on) { R(r.x, r.y, r.width, r.height, new Color(1f, 0.25f, 0.4f, 0.18f)); R(r.x, r.y, 4, r.height, new Color(1f, 0.25f, 0.4f)); }
                var st = ctl || M == Mode.Settings ? (step < 30 ? small : mid) : item;
                bool waiting = ctl && i == waitKey;
                L(r.x + 18, r.y + (ctl || step < 30 ? 2 : 6), r.width, r.height + 10, items[i].text, st, items[i].off ? new Color(1, 1, 1, 0.3f) : waiting ? new Color(0.3f, 0.9f, 1f) : on ? new Color(1f, 0.9f, 0.5f) : Color.white);
                if (hover && Event.current.type == EventType.MouseDown)
                {
                    if (M == Mode.Settings && i < SETTINGS_ADJ) Adjust(i, Event.current.button == 1 ? -1 : 1);
                    else if (M == Mode.Controls && waitKey >= 0) { }
                    else Activate(items, i);
                    Event.current.Use();
                }
            }
            if (M == Mode.Main && Save.Exists) L(64, y0 + 4 * step + 10, 560, 24, "Сохранение: " + Save.Info, small, new Color(1, 1, 1, 0.5f));
            string hint = ctl ? (waitKey >= 0 ? "Нажмите клавишу, кнопку мыши или геймпада для «" + Keys.Name[waitKey] + "» · Backspace — убрать кнопку геймпада · Esc — отмена" : "Клик, Enter или " + Keys.PadA + " — переназначить · Esc или " + Keys.PadB + " — назад · слева клавиатура и мышь, справа геймпад · цифры скриптов деки и ответов не меняются") : M == Mode.Settings ? "W/S — выбор · A/D или клик — изменить (правый клик — назад) · Esc — назад" : "W/S или мышь — выбор · Enter или клик — подтвердить" + (M == Mode.Pause ? " · Esc — вернуться в игру" : "");
            L(64, H - 30, W - 100, 24, hint, small, new Color(1, 1, 1, 0.45f));
        }

        // Карта города: кварталы, особые места, метки заданий, игрок.
        void DrawMap(float W, float H)
        {
            R(0, 0, W, H, new Color(0.01f, 0.015f, 0.03f, 0.94f));
            float size = Mathf.Min(W - 420, H - 120), ox = 60, oy = (H - size) / 2, k = size / 600f;
            Func<Vector3, Vector2> P = v => new Vector2(ox + v.x * k, oy + v.z * k); // север (малые z) сверху — как в репликах и журнале
            R(ox - 4, oy - 4, size + 8, size + 8, new Color(0.3f, 0.9f, 1f, 0.35f));
            R(ox, oy, size, size, new Color(0.04f, 0.045f, 0.07f));
            string[] names = { "", "Клиника", "Бар", "Рынок", "Склад «Ржавых»", "Подстанция", "Башня «Гелиоса»", "", "", "", "" }; // склад «Гелиос-Арм» подписан меткой «Склад «Атланта»»
            for (int i = 0; i < City.NB; i++)
                for (int j = 0; j < City.NB; j++)
                {
                    int kind = City.blockKind(i, j);
                    var a = P(new Vector3(i * 60 + 8, 0, j * 60 + 8));
                    Color c = kind == 0 || kind >= 7 && kind <= 9 ? new Color(0.13f, 0.14f, 0.2f) : kind == 6 ? new Color(0.45f, 0.38f, 0.1f) : kind == 10 ? new Color(0.4f, 0.22f, 0.08f) : new Color(0.12f, 0.3f, 0.32f);
                    if (kind == 10 && Story.I.Stage < 2) c = new Color(0.13f, 0.14f, 0.2f); // склад «Атланта» открывается после разговора с Артуром
                    R(a.x, a.y, 44 * k, 44 * k, c);
                    string n = kind < names.Length ? names[kind] : "";
                    if (n != "") L(a.x + 3, a.y + 3, 44 * k, 20, n, small, new Color(1, 1, 1, 0.75f));
                }
            foreach (var m in Story.I.Markers())
            {
                var p = P(m.p);
                var mm = GUI.matrix; GUIUtility.RotateAroundPivot(45, p);
                R(p.x - 7, p.y - 7, 14, 14, Color.black); R(p.x - 5, p.y - 5, 10, 10, m.c);
                GUI.matrix = mm;
                L(p.x + 10, p.y - 10, 220, 20, m.name, small, m.c);
            }
            // игрок: стрелка по направлению взгляда
            var pl = Player.I; var pp = P(pl.transform.position);
            var mx = GUI.matrix; GUIUtility.RotateAroundPivot(180 - pl.Yaw, pp); // ось z карты направлена вниз
            R(pp.x - 2, pp.y - 12, 4, 16, new Color(1f, 0.3f, 0.45f)); R(pp.x - 7, pp.y - 2, 14, 6, new Color(1f, 0.3f, 0.45f));
            GUI.matrix = mx;
            R(pp.x - 3, pp.y - 3, 6, 6, Color.white);
            float lx = ox + size + 40;
            L(lx, oy, 340, 30, "КАРТА МЕРИДИАНА", item, new Color(0.3f, 0.9f, 1f));
            L(lx, oy + 44, 340, 24, "Задание: " + Story.I.Objective, wrap, new Color(1f, 0.85f, 0.3f));
            L(lx, oy + 110, 340, 22, "◆ жёлтый — задание", small, new Color(1f, 0.85f, 0.25f));
            if (Corp.On) L(lx, oy + 134, 340, 22, "◆ красный — контракты совета", small, new Color(1f, 0.3f, 0.25f));
            else L(lx, oy + 134, 340, 22, "◆ голубой — заказы Артура", small, new Color(0.3f, 0.9f, 1f));
            if (!Corp.On) L(lx, oy + 158, 340, 22, "◆ оранжевый — склад «Атланта»", small, new Color(1f, 0.6f, 0.15f));
            L(lx, oy + 182, 340, 22, "▲ розовый — ты", small, new Color(1f, 0.3f, 0.45f));
            L(lx, oy + size - 30, 340, 22, "M или Esc — закрыть", small, new Color(1, 1, 1, 0.5f));
        }

        // Журнал: что было, что сейчас, заказы, тайна, управление.
        void DrawJournal(float W, float H)
        {
            R(0, 0, W, H, new Color(0.01f, 0.015f, 0.03f, 0.94f));
            var st = Story.I;
            float x = 80, y = 60, w = W - 160;
            if (Corp.On && Corp.I != null) // журнал взыскателя: только его задания и управление
            {
                L(x, y, w, 40, "ЖУРНАЛ МОЛОХА", item, new Color(1f, 0.25f, 0.2f));
                L(x, y + 44, w, 26, "Сейчас: " + st.Objective, mid, new Color(1f, 0.85f, 0.3f));
                float cy0 = y + 90;
                L(x, cy0, w, 24, "ВЗЫСКАНИЯ", mid, new Color(1f, 0.4f, 0.3f)); cy0 += 28;
                int last = Mathf.Min(Corp.I.Stage, Corp.LOG.Length - 1), fit0 = Mathf.Max(3, (int)((H - cy0 - 180) / 50));
                for (int i = Mathf.Max(0, last + 1 - fit0); i <= last; i++) { L(x + 10, cy0, w * 0.55f, 52, "• " + Corp.LOG[i], wrap, i == Corp.I.Stage ? Color.white : new Color(1, 1, 1, 0.55f)); cy0 += 50; }
                cy0 += 10;
                L(x, cy0, w, 24, "КОНТРАКТЫ СОВЕТА", mid, new Color(1f, 0.3f, 0.8f)); cy0 += 28;
                bool anyC = false;
                for (int i = 0; i < Corp.I.Ctr.Length; i++)
                {
                    if (Corp.I.Ctr[i] == 0) continue; anyC = true;
                    bool done = Corp.I.Ctr[i] == 2;
                    L(x + 10, cy0, w * 0.55f, 26, (done ? "✓ " : "• ") + Corp.CTR_NAME[i] + (done ? " — выполнен" : " — в работе"), wrap, done ? new Color(0.5f, 1f, 0.6f) : Color.white); cy0 += 26;
                }
                if (!anyC) { L(x + 10, cy0, w * 0.55f, 26, Corp.I.Stage >= 3 ? "• Доктор Вейс держит для тебя контракты." : "• Контракты совета откроются после первого доклада доктору Вейс.", wrap, new Color(1, 1, 1, 0.55f)); }
                L(x + w * 0.6f, y + 90, w * 0.4f, 24, "УПРАВЛЕНИЕ", mid, new Color(0.3f, 0.9f, 1f));
                L(x + w * 0.6f + 10, y + 118, w * 0.38f, 300, Keys.Journal(), wrap, new Color(1, 1, 1, 0.8f));
                L(x, H - 50, 400, 24, "J или Esc — закрыть", small, new Color(1, 1, 1, 0.5f));
                return;
            }
            L(x, y, w, 40, "ЖУРНАЛ ЭХО", item, new Color(1f, 0.3f, 0.45f));
            L(x, y + 44, w, 26, "Сейчас: " + st.Objective, mid, new Color(1f, 0.85f, 0.3f));
            string[] log = {
                "Очнулся в клинике Марты «Зуб» без памяти: «Гелиос Кредит» изъял её как залог по просроченному кредиту.",
                "Марта отправила к фиксеру Артуру в бар «Последний такт». Он оказался твоим старым другом.",
                "Артур поручил вернуть контейнер с имплантами со склада банды «Ржавые».",
                "Контейнер у Артура. Он рассказал: память хранится в архиве «Гелиоса», ключ уходит через ретранслятор.",
                "Нужно взломать ретранслятор на северо-восточной подстанции.",
                "Ключ записан на деку. Вместе с ним вернулся обрывок памяти: крыша, дождь, чья-то ладонь.",
                "Марта поставила декодер. Путь в архив башни «Гелиос Кредит» открыт.",
                "В архиве ждёт Коллектор — главный взыскатель «Гелиоса».",
                "Коллектор уничтожен. Осталось подключиться к терминалу архива.",
                "Канал архива закрыт. Меридиан запомнил эту ночь.",
            };
            float yy = y + 90;
            L(x, yy, w, 24, "СЮЖЕТ · " + Story.ChapterName(st.Stage, Act2.I != null ? Act2.I.Act : 0), mid, new Color(0.3f, 0.9f, 1f)); yy += 28;
            // пройденное по порядку; на невысоком экране — последние записи, чтобы хватило места побочным заданиям
            var past = new List<string>();
            for (int i = 0; i <= Mathf.Min(st.Stage, 9); i++) past.Add(log[i]);
            if (st.Stage >= 9 && Act2.I != null) for (int i = 1; i <= Act2.I.Act; i++) past.Add(Act2.LOG[i]);
            int fit = Mathf.Max(3, (int)((H - yy - 260) / 50));
            for (int i = Mathf.Max(0, past.Count - fit); i < past.Count; i++) { L(x + 10, yy, w * 0.55f, 52, "• " + past[i], wrap, i == past.Count - 1 ? Color.white : new Color(1, 1, 1, 0.55f)); yy += 50; }
            if (Quests.I != null)
            {
                var side = Quests.I.Journal();
                yy += 10;
                L(x, yy, w, 24, "ПОБОЧНЫЕ ЗАДАНИЯ", mid, new Color(1f, 0.3f, 0.8f)); yy += 28;
                if (side.Count == 0) { L(x + 10, yy, w * 0.55f, 24, st.Stage < 2 ? "• Побочные истории откроются по ходу сюжета." : "• В городе есть люди, которым нужна помощь: белые метки на карте.", wrap, new Color(1, 1, 1, 0.55f)); yy += 26; }
                foreach (var s in side) { L(x + 10, yy, w * 0.55f, 26, (s.done ? "✓ " : "• ") + s.text, wrap, s.done ? new Color(0.5f, 1f, 0.6f) : Color.white); yy += 26; }
            }
            float cx = x + w * 0.6f, cy = y + 90;
            L(cx, cy, w * 0.4f, 24, "ЗАКАЗЫ АРТУРА", mid, new Color(0.3f, 0.9f, 1f)); cy += 28;
            string[] gn = { "Логово «Ржавых»", "Хирург", "Угнанный фургон" };
            for (int i = 0; i < 3; i++) { L(cx + 10, cy, w * 0.4f, 24, (st.Gig[i] == 2 ? "✓ " : "• ") + gn[i] + (st.Gig[i] == 2 ? " — выполнено" : st.Gig[i] == 1 ? " — в работе" : ""), wrap, st.Gig[i] == 2 ? new Color(0.5f, 1f, 0.6f) : Color.white); cy += 28; }
            cy += 14;
            L(cx, cy, w * 0.4f, 24, "ТАЙНЫ", mid, new Color(1f, 0.6f, 0.15f)); cy += 28;
            L(cx + 10, cy, w * 0.4f, 60, st.Stage < 2 ? "• Пока ничего." : st.Secret == 0 ? "• Артур говорил о странном маяке за рынком…" : st.Secret == 1 ? "• Маяк указал на склад «Гелиос-Арм» в северо-западном углу. Там законсервирован экзокаркас «Атлант»." : "✓ Экзокаркас «Атлант» твой." + (Exo.I.Owned2 ? " Корпус «Молох» — тоже." : ""), wrap, Color.white); cy += 70;
            L(cx, cy, w * 0.4f, 24, "УПРАВЛЕНИЕ", mid, new Color(0.3f, 0.9f, 1f)); cy += 28;
            L(cx + 10, cy, w * 0.38f, 300, Keys.Journal(), wrap, new Color(1, 1, 1, 0.8f));
            L(x, H - 50, 400, 24, "J или Esc — закрыть", small, new Color(1, 1, 1, 0.5f));
        }
    }
}
