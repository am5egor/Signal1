using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Гонка Савы по кругу: десять колец на перекрёстках, время идёт с первого кольца, рекорд хранится.
    // Открывается после «Последнего рейса»; любая машина или мотоцикл.
    public class Race : MonoBehaviour
    {
        public static Race I;
        static readonly Vector3[] CP = {
            new Vector3(360, 0, 300), new Vector3(480, 0, 300), new Vector3(480, 0, 180), new Vector3(360, 0, 120), new Vector3(240, 0, 120),
            new Vector3(120, 0, 180), new Vector3(120, 0, 300), new Vector3(180, 0, 420), new Vector3(300, 0, 480), new Vector3(300, 0, 360) };
        public bool On; public int Next; public float T, Countdown;
        public float Best => PlayerPrefs.GetFloat("race_best", 0);
        readonly List<Transform> rings = new List<Transform>();
        Material lit, dim;
        GUIStyle big, mid;

        public void Setup()
        {
            I = this;
            lit = Mats.Neon(new Color32(255, 220, 60, 255), 30); dim = Mats.Neon(new Color32(255, 220, 60, 255), 3);
            for (int k = 0; k < CP.Length; k++)
            {
                var r = new GameObject("RaceRing").transform; r.SetParent(transform, false); r.position = CP[k] + Vector3.up * 4.5f;
                Vector3 to = CP[(k + 1) % CP.Length] - CP[k]; r.rotation = Quaternion.LookRotation(to.WithY(0));
                for (int s = 0; s < 24; s++)
                {
                    float a = s * Mathf.PI * 2 / 24;
                    var seg = Body.Part(r, lit, new Vector3(Mathf.Cos(a) * 5, Mathf.Sin(a) * 4, 0), new Vector3(1.4f, 0.25f, 0.25f));
                    seg.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90);
                }
                r.gameObject.SetActive(false);
                rings.Add(r);
            }
        }
        public bool Available => Quests.I != null && Quests.I.Q[Quests.SAVA] == 3;
        public void Start3()
        {
            if (Cars.I.Driving == null) { Hud.I.Note("Сава: «Сначала сядь за руль, сынок»"); return; }
            On = true; Next = 0; T = 0; Countdown = 3;
            Hud.I.Note("ГОНКА: десять колец по городу. Время пойдёт на первом кольце");
            Sfx.I.Play(Sfx.I.alarm, 0.4f, 1.4f);
        }
        void Stop(string why) { On = false; foreach (var r in rings) r.gameObject.SetActive(false); if (why != null) Hud.I.Note(why); }

        void Update()
        {
            if (!On || Menu.Paused || Cut.Playing) return;
            var car = Cars.I.Driving;
            if (car == null) { Stop("Гонка прервана: ты вышел из машины"); return; }
            if (Countdown > 0) { Countdown -= Rt.Dt; if (Countdown <= 0) Sfx.I.Play(Sfx.I.pickup, 0.6f, 1.2f); }
            else if (Next > 0) T += Rt.Dt;
            for (int k = 0; k < rings.Count; k++)
            {
                bool show = k == Next || k == (Next + 1) % rings.Count;
                rings[k].gameObject.SetActive(show && Next < rings.Count);
                foreach (var mr in rings[k].GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = k == Next ? lit : dim;
            }
            if (Countdown <= 0 && Next < CP.Length && new Vector2(car.P.x - CP[Next].x, car.P.z - CP[Next].z).magnitude < 9 && car.P.y < 16)
            {
                Next++;
                Sfx.I.Play(Sfx.I.ui, 0.7f, 1.0f + Next * 0.05f);
                if (Next >= CP.Length)
                {
                    float best = Best; bool rec = best <= 0 || T < best;
                    if (rec) { PlayerPrefs.SetFloat("race_best", T); PlayerPrefs.Save(); }
                    int pay = 400 + (rec ? 600 : 0);
                    Story.I.Money += pay; Story.I.XpGain(rec ? 200 : 80);
                    Stop("ФИНИШ: " + T.ToString("0.0") + " с" + (rec ? " — НОВЫЙ РЕКОРД!" : " (рекорд " + best.ToString("0.0") + " с)") + " +" + pay + " кр");
                    Sfx.I.Play(Sfx.I.pickup, 0.8f, 0.7f);
                }
            }
        }
        public Vector3? Target => On && Next < CP.Length ? CP[Next] : (Vector3?)null;

        void OnGUI()
        {
            if (!On || Menu.Blocking || Cut.Playing) return;
            if (big == null) { big = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; mid = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold }; }
            float W = Screen.width, H = Screen.height;
            if (Countdown > 0) { big.normal.textColor = new Color(1f, 0.85f, 0.25f); GUI.Label(new Rect(0, H / 2 - 120, W, 60), Mathf.CeilToInt(Countdown).ToString(), big); }
            mid.normal.textColor = new Color(1f, 0.85f, 0.25f);
            GUI.Label(new Rect(W / 2 - 160, 96, 600, 30), "ГОНКА  " + T.ToString("0.0") + " с  ·  кольцо " + Mathf.Min(Next + 1, CP.Length) + "/" + CP.Length + (Best > 0 ? "  ·  рекорд " + Best.ToString("0.0") : ""), mid);
        }
        public void TestStart() { Countdown = 0; On = true; Next = 1; T = 12.3f; }
    }
}
