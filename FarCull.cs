using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Оптимизация: тело из десятков примитивов дальше Far метров от камеры не рисуется (там его скрывает туман).
    // Выключаются только те части, что были видны, и при возврате включаются только они — скрытое кодом остаётся скрытым.
    public class FarCull : MonoBehaviour
    {
        public float Far = 125;
        readonly List<Renderer> off = new List<Renderer>();
        bool hidden;
        float t;

        void Start() { t = Random.value * 0.3f; } // проверки разнесены по кадрам

        void LateUpdate()
        {
            t -= Rt.Dt;
            if (t > 0) return;
            t = 0.3f;
            float d = (transform.position - Atmos.View).sqrMagnitude;
            bool hide = !Trailer.Active && Atmos.View != Vector3.zero && (hidden ? d > (Far - 10) * (Far - 10) : d > Far * Far);
            if (hide == hidden) return;
            hidden = hide;
            if (hide)
            {
                off.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; off.Add(r); }
            }
            else
            {
                foreach (var r in off) if (r) r.enabled = true;
                off.Clear();
            }
        }
    }
}
