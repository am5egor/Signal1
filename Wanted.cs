using UnityEngine;

namespace Signal
{
    // Розыск (перенос wantedUpdate / shipUpdate / spawnSquad из game.h): убийство прохожего поднимает уровень,
    // за игроком летят патрульные дроны «Гелиоса»; на третьем уровне транспорт высаживает отряд ОКВ.
    // Если скрыться из виду, розыск спадает; уничтоженный отряд закрывает розыск с наградой.
    public class Wanted : MonoBehaviour
    {
        public static Wanted I;
        public int Level, Squad;           // Squad: 0 нет, 1 транспорт в пути, 2 отряд на месте
        float t, copT, interT;
        int shipPh; float shipT, shipYaw;  // транспорт: 1 подлёт, 2 посадка, 3 высадка, 4 уход
        Vector3 shipP, shipLand, shipExit;
        Transform ship; AudioSource snd;
        Spawner sp;
        GUIStyle mid;
        public const int GCop = 99, GElite = 98;
        public Vector3? ForceLand; // тесты
        public int ShipPhase => shipPh;

        public void Setup(Spawner s)
        {
            I = this; sp = s;
            ship = Boss.BuildShip(transform, out _);
            ship.gameObject.SetActive(false);
        }

        public void Add()
        {
            Level = Mathf.Min(3, Level + 1); t = 0;
            Hud.I.Note("РОЗЫСК: патруль «Гелиоса» уже в пути");
            Sfx.I.Play(Sfx.I.alarm, 0.5f);
        }
        public void CopKilled() { if (Level > 0 && Level < 3) { Level++; t = 0; } }
        public void Clear()
        {
            Level = 0; Squad = 0; t = 0;
            for (int k = Enemy.All.Count - 1; k >= 0; k--) { var e = Enemy.All[k]; if (e.T == EType.Cop || e.T == EType.Interceptor || (e.T == EType.Elite && !e.Dead)) Destroy(e.gameObject); }
            if (shipPh >= 1 && shipPh <= 3) { shipPh = 4; shipT = 0; }
        }

        Vector3 FindLanding()
        {
            if (ForceLand.HasValue) return ForceLand.Value;
            Vector3 pp = Player.I.transform.position;
            for (int k = 0; k < 80; k++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(18f, 32f);
                var p = new Vector3(Mathf.Clamp(pp.x + Mathf.Sin(a) * r, 6, 594), 0, Mathf.Clamp(pp.z + Mathf.Cos(a) * r, 6, 594));
                if (!Physics.CheckCapsule(p + Vector3.up * 6, p + Vector3.up * 120, 5, Enemy.WorldMask, QueryTriggerInteraction.Ignore)) return p;
            }
            return new Vector3(Mathf.Round(pp.x / City.PITCH) * City.PITCH, 0, Mathf.Round(pp.z / City.PITCH) * City.PITCH); // ближайший перекрёсток
        }
        // Четверо оперативников выпрыгивают из транспорта.
        void SpawnSquad(Vector3 c)
        {
            Vector3 pp = Player.I.transform.position;
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.57f + 0.785f + Random.Range(-0.3f, 0.3f), r = Random.Range(3.5f, 5.5f);
                var e = sp.Sp(EType.Elite, Mathf.Clamp(c.x + Mathf.Sin(a) * r, 2, 598), Mathf.Clamp(c.z + Mathf.Cos(a) * r, 2, 598), GElite);
                if (k == 0) { e.Name = "Командир ОКВ"; e.Hp = e.MaxHp = e.MaxHp * 1.5f; }
                e.Yaw = Mathf.Atan2(pp.x - e.transform.position.x, pp.z - e.transform.position.z) * Mathf.Rad2Deg;
                e.Alert(pp);
                Fx.I.Sparks(e.transform.position + Vector3.up * 0.3f, Vector3.up, 20);
            }
            Sfx.I.At(Sfx.I.boom, c, 0.8f, 0.8f, 10); Sfx.I.Play(Sfx.I.alarm, 0.7f, 0.6f);
            Player.I.Shake(0.35f);
        }

        static float Ang(float to, float from) => Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        void ShipUpdate(float dt)
        {
            if (shipPh == 0) { ship.gameObject.SetActive(false); if (snd) snd.Stop(); return; }
            ship.gameObject.SetActive(true);
            if (snd == null) { snd = Sfx.I.Loop(Sfx.I.hover, ship, 1, 25); snd.pitch = 0.45f; }
            if (!snd.isPlaying) snd.Play();
            shipT += dt;
            var p = shipP;
            if (shipPh == 1) // заход на высоте над крышами
            {
                Vector3 to = shipLand - p; to.y = 0;
                float d = to.magnitude;
                if (d > 0.1f) shipYaw += Mathf.Clamp(Ang(Mathf.Atan2(to.x, to.z), shipYaw), -dt * 1.5f, dt * 1.5f);
                float s = Mathf.Min(46, d * 1.2f + 6);
                if (d > 0.5f) p += to * (Mathf.Min(s * dt, d) / d);
                p.y += (95 - p.y) * Mathf.Min(1, dt * 1.5f);
                if (d < 1.5f) { shipPh = 2; shipT = 0; }
            }
            else if (shipPh == 2) // вертикальная посадка с торможением у земли
            {
                p.y -= Mathf.Max(4, Mathf.Min(26, p.y * 0.9f)) * dt;
                if (p.y <= 2.2f)
                {
                    p.y = 2.2f; shipPh = 3; shipT = 0;
                    Sfx.I.At(Sfx.I.boom, p, 0.8f, 0.6f, 10); Player.I.Shake(0.3f);
                    Fx.I.Explode(new Vector3(p.x, 0.3f, p.z), 0.1f, 0, false, false);
                }
            }
            else if (shipPh == 3) // аппарель открыта, отряд выпрыгивает
            {
                if (shipT > 0.7f && Squad == 1) { Squad = 2; SpawnSquad(new Vector3(p.x, 0, p.z)); }
                if (shipT > 2.4f) { shipPh = 4; shipT = 0; }
            }
            else if (shipPh == 4) // взлёт и уход за город
            {
                p.y += Mathf.Min(30, 4 + shipT * 12) * dt;
                if (p.y > 60)
                {
                    Vector3 to = shipExit - p; to.y = 0;
                    if (to.magnitude > 1) { shipYaw += Mathf.Clamp(Ang(Mathf.Atan2(to.x, to.z), shipYaw), -dt * 1.2f, dt * 1.2f); p += new Vector3(Mathf.Sin(shipYaw), 0, Mathf.Cos(shipYaw)) * 48 * dt; }
                }
                if (shipT > 14) shipPh = 0;
            }
            shipP = p;
            ship.position = p;
            ship.rotation = Quaternion.Euler(shipPh == 1 ? 6 : 0, shipYaw * Mathf.Rad2Deg, 0);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Menu.Paused || Cut.Playing) return;
            ShipUpdate(dt);
            var pl = Player.I;
            if (pl == null || pl.Dead) return;
            if (Level <= 0) { Squad = 0; if (shipPh >= 1 && shipPh <= 2) { shipPh = 4; shipT = 0; } return; }
            int cops = 0, elite = 0, inter = 0; bool seen = false;
            foreach (var e in Enemy.All)
            {
                if (e.Dead) continue;
                if (e.T == EType.Cop) { cops++; if (SeesPlayer(e)) seen = true; }
                if (e.T == EType.Interceptor) { inter++; if (SeesPlayer(e)) seen = true; }
                if (e.T == EType.Elite) { elite++; if (SeesPlayer(e)) seen = true; }
            }
            Vector3 pp = Cars.I.Driving != null ? Cars.I.Driving.P : pl.transform.position;
            copT -= dt;
            if (cops < Level * 2 && copT <= 0)
            {
                copT = 4;
                float a = Random.Range(0, Mathf.PI * 2);
                var c = sp.Sp(EType.Cop, Mathf.Clamp(pp.x + Mathf.Sin(a) * 45, 0, 600), Mathf.Clamp(pp.z + Mathf.Cos(a) * 45, 0, 600), GCop, 9);
                c.Alert(pp);
            }
            // погоня: если игрок за рулём, за ним вылетают перехватчики — по одному на уровень розыска
            interT -= dt;
            if (Cars.I.Driving != null && inter < Level && interT <= 0)
            {
                interT = 7;
                Vector3 back = Cars.I.Driving.Vel.sqrMagnitude > 4 ? -Cars.I.Driving.Vel.normalized : Random.insideUnitSphere.WithY(0).normalized;
                var ic = sp.Sp(EType.Interceptor, Mathf.Clamp(pp.x + back.x * 90, 5, 595), Mathf.Clamp(pp.z + back.z * 90, 5, 595), GCop, 30);
                Hud.I.Note("ПОГОНЯ: за тобой вылетел перехватчик «Гелиоса»");
            }
            // максимальный розыск: на вызов летит транспорт отдела крайнего взыскания
            if (Level >= 3 && Squad == 0)
            {
                Squad = 1;
                shipLand = FindLanding();
                float a = Random.Range(0, Mathf.PI * 2);
                shipP = new Vector3(shipLand.x + Mathf.Sin(a) * 230, 110, shipLand.z + Mathf.Cos(a) * 230);
                shipExit = new Vector3(shipLand.x - Mathf.Sin(a) * 400, 0, shipLand.z - Mathf.Cos(a) * 400);
                shipYaw = Mathf.Atan2(-Mathf.Sin(a), -Mathf.Cos(a));
                shipPh = 1; shipT = 0;
                Hud.I.Note("МАКСИМАЛЬНЫЙ РОЗЫСК: на вызов вылетел транспорт ОКВ. Они не берут должников живыми");
                Sfx.I.Play(Sfx.I.alarm, 0.7f, 0.8f);
            }
            if (Squad == 2 && elite == 0) // отряд уничтожен — розыск закрыт
            {
                Level = 0; Squad = 0;
                for (int k = Enemy.All.Count - 1; k >= 0; k--) if (Enemy.All[k].T == EType.Cop) Destroy(Enemy.All[k].gameObject);
                var st = Story.I;
                if (st) { st.Rep++; st.Money += 1500; st.XpGain(400); }
                Hud.I.Note("ОТРЯД ОКВ УНИЧТОЖЕН: розыск закрыт, +1500 кр, репутация +1");
                Sfx.I.Play(Sfx.I.pickup, 0.8f, 0.5f);
                return;
            }
            // оружие убрано — на первом уровне розыска полиция теряет интерес и не «освежает» розыск, а сам он спадает быстрее
            bool calm = pl.Holstered && Level == 1;
            if (seen && !calm) t = 0; else t += dt * (pl.Holstered ? 1.6f : 1);
            if (Squad == 1) t = 0; // пока транспорт летит, розыск не спадает
            if (t > (Squad == 2 ? 40 : 16)) { Clear(); Hud.I.Note("Розыск снят"); }
        }
        static bool SeesPlayer(Enemy e)
        {
            var pl = Player.I;
            return e.State == 2 && Vector3.Distance(e.transform.position, pl.transform.position) < e.D.range + 15 &&
                   !Physics.Linecast(e.Eye, pl.Eye, Enemy.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void OnGUI()
        {
            if (Level <= 0 || Menu.Blocking || Cut.Playing || Player.I == null) return;
            var st = Story.I; if (st != null && (st.InDialog || st.InShop)) return;
            if (mid == null) mid = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            float x = 30, y = 74;
            bool blink = Squad > 0 && Mathf.Sin(Time.unscaledTime * 8) > 0;
            for (int i = 0; i < 3; i++)
            {
                var c = i < Level ? (blink ? new Color(1, 1, 1) : new Color(1f, 0.25f, 0.2f)) : new Color(1, 1, 1, 0.2f);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45, new Vector2(x + 8 + i * 24, y + 10));
                var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x + 2 + i * 24, y + 4, 12, 12), Texture2D.whiteTexture); GUI.color = o;
                GUI.matrix = m;
            }
            string s = Squad == 1 ? "ТРАНСПОРТ ОКВ В ПУТИ" : Squad == 2 ? "ОТРЯД ОКВ" : "РОЗЫСК";
            mid.normal.textColor = new Color(0, 0, 0, 0.7f); GUI.Label(new Rect(x + 81, y + 1, 400, 24), s, mid);
            mid.normal.textColor = new Color(1f, 0.3f, 0.25f); GUI.Label(new Rect(x + 80, y, 400, 24), s, mid);
        }
    }
}
