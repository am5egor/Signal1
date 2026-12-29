using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Signal
{
    // Вибрация геймпада. Два мотора: low — тяжёлый низкочастотный (удары, взрывы), high — лёгкий высокочастотный (выстрелы, щелчки).
    // События добавляют короткие импульсы, которые затухают; двигатель машины даёт постоянный фон.
    // Работает с Xbox-совместимыми геймпадами, DualShock 4 и DualSense; сила — в настройках (0 — выключено).
    public static class Rumble
    {
        struct Pulse { public float lo, hi, t, dur; }
        static readonly List<Pulse> pulses = new List<Pulse>();
        static float engLo, engHi;           // фон, задаётся каждый кадр
        static float sentLo = -1, sentHi = -1; // что последним отправили, чтобы не слать одно и то же
        static Gamepad sentTo;
        public static float OutLo, OutHi;     // текущая сила моторов (для тестов)
        static bool hooked;

        public static void Add(float lo, float hi, float dur)
        {
            if (Cfg.Vibration <= 0 || dur <= 0) return;
            if (pulses.Count > 24) pulses.RemoveAt(0);
            pulses.Add(new Pulse { lo = Mathf.Clamp01(lo), hi = Mathf.Clamp01(hi), t = dur, dur = dur });
        }
        // фон (двигатель): вызывать каждый кадр, пока он нужен
        public static void Engine(float lo, float hi) { engLo = Mathf.Max(engLo, lo); engHi = Mathf.Max(engHi, hi); }

        public static void Update(float dt, bool paused)
        {
            if (!hooked) { hooked = true; Application.quitting += Stop; Application.focusChanged += f => { if (!f) Stop(); }; }
            float lo = 0, hi = 0;
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i]; p.t -= dt;
                if (p.t <= 0) { pulses.RemoveAt(i); continue; }
                pulses[i] = p;
                float k = p.t / p.dur; k *= k; // быстрый удар и плавное затухание
                lo = Mathf.Max(lo, p.lo * k); hi = Mathf.Max(hi, p.hi * k);
            }
            lo = Mathf.Max(lo, engLo); hi = Mathf.Max(hi, engHi);
            engLo = engHi = 0;
            // в паузе, в меню и когда играют клавиатурой геймпад молчит
            if (paused || !Keys.UsingPad || Cfg.Vibration <= 0 || !Application.isFocused) { lo = hi = 0; if (paused) pulses.Clear(); }
            OutLo = Mathf.Clamp01(lo * Cfg.Vibration); OutHi = Mathf.Clamp01(hi * Cfg.Vibration);
            var gp = Gamepad.current;
            if (gp != sentTo) { if (sentTo != null && sentTo.added) sentTo.ResetHaptics(); sentTo = gp; sentLo = sentHi = -1; }
            if (gp == null) return;
            if (Mathf.Abs(OutLo - sentLo) < 0.01f && Mathf.Abs(OutHi - sentHi) < 0.01f) return;
            sentLo = OutLo; sentHi = OutHi;
            if (OutLo <= 0 && OutHi <= 0) gp.ResetHaptics(); else gp.SetMotorSpeeds(OutLo, OutHi);
        }
        public static void Stop()
        {
            pulses.Clear(); engLo = engHi = 0; OutLo = OutHi = 0; sentLo = sentHi = -1;
            foreach (var g in Gamepad.all) g.ResetHaptics();
        }
    }
}
