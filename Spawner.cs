using System.Collections.Generic;
using UnityEngine;

namespace Signal
{
    // Банды по городу: склад «Ржавых» и подстанция «Гелиос» (как в C++), плюс уличные группы.
    // Перебитая уличная группа через пару минут появляется в другом квартале, подальше от игрока.
    public class Spawner : MonoBehaviour
    {
        Transform root;
        readonly Dictionary<int, float> deadT = new Dictionary<int, float>();
        int nextGroup = 100;

        public void Init() { if (root == null) root = new GameObject("Enemies").transform; }
        public void Setup()
        {
            Init();
            // склад «Ржавых», подстанция и башня появляются по сюжету (Story.SpawnStage)
            for (int k = 0; k < 9; k++) StreetGang(null);
        }

        public Enemy Sp(EType t, float x, float z, int g, float y = 0)
        {
            Init();
            Vector3 p = new Vector3(x, y, z);
            if (t != EType.Drone && t != EType.Cop && t != EType.Interceptor)
                for (int k = 0; k < 14 && Blocked(p); k++) p = new Vector3(x + Random.Range(-2.5f, 2.5f), y, z + Random.Range(-2.5f, 2.5f));
            return Enemy.Spawn(t, p, g, root);
        }
        static bool Blocked(Vector3 p)
        {
            return Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.45f, Enemy.WorldMask, QueryTriggerInteraction.Ignore);
        }

        // Группа на углу обычного квартала: двое «Ржавых», стрелок, иногда громила.
        void StreetGang(Vector3? avoid)
        {
            for (int tries = 0; tries < 40; tries++)
            {
                int i = Random.Range(0, City.NB), j = Random.Range(0, City.NB);
                if (City.blockKind(i, j) != 0) continue;
                if (i >= 3 && i <= 5 && j >= 3 && j <= 5) continue; // не у клиники, где начинает игрок
                float cx = i * City.PITCH + 8 + (Random.value < 0.5f ? 2.5f : 41.5f), cz = j * City.PITCH + 8 + Random.Range(6f, 38f);
                var c = new Vector3(cx, 0, cz);
                if (avoid.HasValue && (c - avoid.Value).sqrMagnitude < 150 * 150) continue;
                int g = nextGroup++;
                Sp(EType.Thug, cx, cz, g); Sp(EType.Thug, cx + 1.5f, cz + 2, g); Sp(EType.Gunner, cx - 1, cz + 3.5f, g);
                if (Random.value < 0.35f) Sp(EType.Brute, cx + 0.5f, cz - 2, g);
                return;
            }
        }

        void Update()
        {
            var groups = new HashSet<int>(); var alive = new HashSet<int>();
            foreach (var e in Enemy.All) { if (e.Group < 100) continue; groups.Add(e.Group); if (!e.Dead) alive.Add(e.Group); }
            foreach (var g in groups)
            {
                if (alive.Contains(g)) continue;
                if (!deadT.ContainsKey(g)) deadT[g] = 0;
                deadT[g] += Time.deltaTime;
                if (deadT[g] > 120)
                {
                    // тела убираются, группа появляется в другом месте
                    for (int k = Enemy.All.Count - 1; k >= 0; k--) if (Enemy.All[k].Group == g) Destroy(Enemy.All[k].gameObject);
                    deadT.Remove(g);
                    StreetGang(Player.I.transform.position);
                }
            }
        }
    }
}
