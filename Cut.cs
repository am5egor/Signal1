using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Катсцены: камера плавно едет между двумя точками и смотрит между двумя точками, внизу — реплика.
    // FX_BLACK — чёрный экран с текстом, FX_FADEIN — проявление из чёрного, FX_GLITCH — помехи.
    public class Cut : MonoBehaviour
    {
        public static Cut I;
        public const int FX_BLACK = 1, FX_FADEIN = 2, FX_GLITCH = 4, FX_TITLE = 8;
        public struct Shot
        {
            public float dur; public Vector3 c0, l0, c1, l1; public string who, line; public int fx;
            public Shot(float d, Vector3 c0, Vector3 l0, Vector3 c1, Vector3 l1, string who, string line, int fx = 0)
            { dur = d; this.c0 = c0; this.l0 = l0; this.c1 = c1; this.l1 = l1; this.who = who; this.line = line; this.fx = fx; }
            public static Shot Black(float d, string who, string line, int fx = 0) => new Shot(d, Vector3.zero, Vector3.forward, Vector3.zero, Vector3.forward, who, line, fx | FX_BLACK);
        }
        public static bool Playing => I != null && I.shots != null;
        public Shot Cur => shots[idx];
        public float T => t;
        public int Index => idx;
        List<Shot> shots; int idx; float t;
        Action done; Action<int, float> tick;
        Camera cam;

        public void Setup()
        {
            I = this;
            var go = new GameObject("CutCamera");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500;
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            cam.enabled = false;
        }

        // tick(номер кадра-плана, время в плане) — для анимации участников сцены.
        public void Play(List<Shot> s, Action onDone, Action<int, float> onTick = null)
        {
            shots = s; idx = 0; t = 0; done = onDone; tick = onTick;
            Fx.I.ClearStrikes();
            Player.I.Cam.enabled = false;
            cam.enabled = true;
            Atmos.I.Focus(cam.transform);
            Apply();
        }
        public void Seek(int i, float time) { if (shots == null) return; idx = Mathf.Clamp(i, 0, shots.Count - 1); t = time; }

        void Apply()
        {
            var s = shots[idx];
            float u = Mathf.Clamp01(t / s.dur); u = u * u * (3 - 2 * u);
            Vector3 c = Vector3.Lerp(s.c0, s.c1, u), l = Vector3.Lerp(s.l0, s.l1, u);
            cam.transform.position = c;
            if ((l - c).sqrMagnitude > 1e-4f) cam.transform.rotation = Quaternion.LookRotation(l - c);
        }

        void Update()
        {
            if (shots == null || Menu.Paused) return;
            float dt = Mathf.Min(Rt.Dt, 0.05f);
            var kb = Keyboard.current;
            bool skip = kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            t += dt;
            tick?.Invoke(idx, t);
            if (t >= shots[idx].dur || skip)
            {
                idx++; t = 0;
                if (idx >= shots.Count) { Finish(); return; }
            }
            Apply();
        }
        void LateUpdate() { if (shots != null) Apply(); }
        void Finish()
        {
            shots = null;
            cam.enabled = false;
            Player.I.Cam.enabled = true;
            Atmos.I.Focus(Player.I.Cam.transform);
            var d = done; done = null; tick = null;
            d?.Invoke();
        }
    }
}
