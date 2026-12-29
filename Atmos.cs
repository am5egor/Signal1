using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Signal
{
    // Ночь, дождь, туман, пост-обработка и пул ближайших источников света.
    public class Atmos : MonoBehaviour
    {
        public static Atmos I;
        public float exposureEV = -1.5f;
        public float ExposureNow => exposure != null ? exposure.fixedExposure.value : -99; // тесты
        const float SKY_DAY_EV = 3.3f; // насколько ярче само небо в полдень: иначе при дневной экспозиции оно почти чёрное
        const float DAY_EV = 4.5f; // насколько темнее экспозиция в полдень (было 3 — днём кадр уходил в белое)
        // Время суток и погода. Час идёт по кругу: 1 игровой час = 90 реальных секунд.
        public float Hour = 23;
        public static float HourSpeed = 1f / 90f;
        public enum Weather { Downpour, Drizzle, Fog, Clear }
        public static readonly string[] WEATHER_NAME = { "ливень", "морось", "туман", "без осадков" };
        public Weather Now = Weather.Downpour, Next = Weather.Downpour;
        public bool LockWeather; // тесты
        float weatherT = 300, blend = 1, rainK = 1, fogK = 0;
        Fog fogC; Light sun; ScreenSpaceReflection ssrC; ScreenSpaceAmbientOcclusion aoC; ContactShadows contactC; int lampMax = LampLights, neonMax = NeonLights;
        int shadowLamps = 4; // ближайшие фонари отбрасывают тени (люди, машины, столбы)
        float ground = 1; // насколько мокрая земля: в дождь намокает за минуту, сохнет минут пять
        public static Vector3 View; // где сейчас камера, через которую смотрит игрок (для отсечения дальних тел)
        // Пресет: 0 — без объёмного тумана, отражений и AO, меньше источников света; 2 — всё включено.
        public void ApplyPreset(int q)
        {
            fogC.enableVolumetricFog.Override(q > 0);
            ssrC.enabled.Override(q > 0); // отражения неона в мокром асфальте
            aoC.intensity.Override(q == 0 ? 0 : 1.2f);
            contactC.enable.Override(q == 2);
            shadowLamps = q == 0 ? 0 : q == 1 ? 2 : 4;
            sun.shadows = q == 0 ? LightShadows.None : LightShadows.Soft;
            lampMax = q == 0 ? 14 : q == 1 ? 24 : LampLights; neonMax = q == 0 ? 10 : q == 1 ? 18 : NeonLights;
            UpdatePools(true);
        }
        public float DayK { get; private set; } // 0 ночь … 1 день
        static readonly float[] RAIN = { 1f, 0.22f, 0.04f, 0f }, FOGP = { 380, 260, 70, 520 };
        public void SetWeather(Weather w, bool instant) { Next = w; if (instant) { Now = w; blend = 1; rainK = RAIN[(int)w]; fogK = FOGP[(int)w]; ground = Mathf.Clamp01(rainK * 1.6f); } else blend = 0; }
        Exposure exposure;
        Vignette vig;
        ColorAdjustments grade;
        ChromaticAberration chrom;
        FilmGrain grain;
        float hurtK;
        GradientSky sky;
        bool wasIndoor;
        public float Wetness => wasIndoor ? 0 : Mathf.Clamp01(rainK * 1.2f); // насколько мокнет игрок под открытым небом
        Light bolt;
        float nextBolt = 12, boltT = -1, thunderIn = -1;
        // Красная виньетка при ранении и обесцвечивание при низком здоровье.
        public void Focus(Transform t) { cam = t; }
        public void Hurt(float d) { hurtK = Mathf.Min(1, hurtK + 0.25f + d * 0.02f); }
        Transform cam;
        ParticleSystem rain, splash;
        readonly List<Light> lampPool = new List<Light>(), neonPool = new List<Light>();
        float poolT;
        const int LampLights = 36, NeonLights = 28;

        public static Light MakeLight(Transform parent, LightType type, Color c, float lumen, float range)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = type;
            go.AddComponent<HDAdditionalLightData>();
            l.shadows = LightShadows.None;
            l.color = c;
            l.lightUnit = LightUnit.Lumen;
            l.intensity = lumen;
            l.range = range;
            return l;
        }

        public void Setup(Transform camera)
        {
            I = this;
            cam = camera;
            var vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 100;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            vol.sharedProfile = p;

            var env = p.Add<VisualEnvironment>(true);
            env.skyType.Override((int)SkyType.Gradient);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            sky = p.Add<GradientSky>(true);
            sky.top.Override(new Color(0.01f, 0.008f, 0.025f));
            sky.middle.Override(new Color(0.16f, 0.06f, 0.14f)); // засветка неба от города
            sky.bottom.Override(new Color(0.05f, 0.03f, 0.05f));
            sky.gradientDiffusion.Override(1.4f);
            sky.multiplier.Override(1.0f);

            exposure = p.Add<Exposure>(true);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(exposureEV);

            var fog = p.Add<Fog>(true); fogC = fog; fogK = 380;
            fog.enabled.Override(true);
            fog.meanFreePath.Override(380f);
            fog.baseHeight.Override(0f);
            fog.maximumHeight.Override(90f);
            fog.albedo.Override(new Color(0.78f, 0.74f, 0.86f));
            fog.enableVolumetricFog.Override(true);
            fog.depthExtent.Override(90f);
            fog.maxFogDistance.Override(2000f);
            fog.anisotropy.Override(0.4f); // свет фонарей рассеивается вперёд — ореолы в мороси, как в жизни

            var bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.75f);
            bloom.threshold.Override(0.6f);
            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var ssr = p.Add<ScreenSpaceReflection>(true); ssrC = ssr;
            ssr.enabled.Override(true);
            ssr.quality.Override(ScalableSettingLevelParameter.LevelCount); // свои настройки: отражает и не зеркальный мокрый асфальт
            ssr.minSmoothness = 0.6f; ssr.smoothnessFadeStart = 0.72f; ssr.rayMaxIterations = 48;
            var sh = p.Add<HDShadowSettings>(true);
            sh.maxShadowDistance.Override(140f); // тени дальше не нужны: там туман, а карта теней точнее вблизи
            sh.cascadeShadowSplitCount.Override(3);
            contactC = p.Add<ContactShadows>(true);
            contactC.enable.Override(true); contactC.length.Override(0.12f); contactC.maxDistance.Override(30f); contactC.fadeDistance.Override(8f);
            var ao = p.Add<ScreenSpaceAmbientOcclusion>(true); aoC = ao;
            ao.intensity.Override(1.2f);
            chrom = p.Add<ChromaticAberration>(true);
            chrom.intensity.Override(0.04f);
            vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.24f);
            vig.color.Override(Color.black);
            grain = p.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);
            grade = p.Add<ColorAdjustments>(true);
            grade.contrast.Override(8f);
            grade.saturation.Override(10f);

            for (int i = 0; i < LampLights; i++)
            {
                var l = MakeLight(transform, LightType.Spot, new Color(1f, 0.84f, 0.66f), 2600, 24);
                l.spotAngle = 120; l.innerSpotAngle = 60;
                l.transform.rotation = Quaternion.Euler(90, 0, 0);
                var hd = l.GetComponent<HDAdditionalLightData>();
                hd.fadeDistance = 95; hd.volumetricFadeDistance = 70; // дальние фонари гаснут плавно и не считаются
                hd.SetShadowResolutionOverride(true); hd.SetShadowResolution(512); hd.shadowFadeDistance = 40;
                lampPool.Add(l);
            }
            for (int i = 0; i < NeonLights; i++)
            {
                var l = MakeLight(transform, LightType.Point, Color.white, 450, 10);
                var hd = l.GetComponent<HDAdditionalLightData>();
                hd.volumetricDimmer = 0.3f; // неон не заливает туман в помещениях
                hd.fadeDistance = 75; hd.volumetricFadeDistance = 45;
                neonPool.Add(l);
            }

            sun = MakeLight(transform, LightType.Directional, new Color(0.85f, 0.88f, 1f), 0, 0);
            sun.lightUnit = LightUnit.Lux; sun.intensity = 0; sun.enabled = false;
            sun.shadows = LightShadows.Soft; // днём дома и прохожие отбрасывают тени
            sun.GetComponent<HDAdditionalLightData>().SetShadowResolutionOverride(true); sun.GetComponent<HDAdditionalLightData>().SetShadowResolution(2048);
            bolt = MakeLight(transform, LightType.Directional, new Color(0.75f, 0.8f, 1f), 0, 0);
            bolt.lightUnit = LightUnit.Lux; bolt.intensity = 0; bolt.transform.rotation = Quaternion.Euler(60, 30, 0); bolt.enabled = false;
            rain = MakeRain();
            splash = MakeSplash();
            UpdatePools(true);
        }

        ParticleSystem MakeRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = 1.3f; main.startSpeed = 0;
            main.startSize = 0.012f;
            main.maxParticles = 20000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 12000;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50, 1, 50);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.2f); vel.y = new ParticleSystem.MinMaxCurve(-24f); vel.z = new ParticleSystem.MinMaxCurve(0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f; r.lengthScale = 1;
            r.sharedMaterial = Mats.Rain;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }
        ParticleSystem MakeSplash()
        {
            var go = new GameObject("Splash");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 0.18f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = 1.2f;
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 1800;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24, 24, 0.01f); // после поворота — тонкий слой над землёй
            sh.rotation = new Vector3(-90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.Splash;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // Погода сменяется раз в 4–8 минут, плавно за 40 с; небо и солнце — по часу суток.
        void WeatherUpdate(float dt)
        {
            Hour = (Hour + dt * HourSpeed * 24f / 24f) % 24f;
            if (!LockWeather)
            {
                weatherT -= dt;
                if (weatherT <= 0) { weatherT = Random.Range(240f, 480f); var w = (Weather)Random.Range(0, 4); if (w != Now) { Hud.I?.Note("Погода: " + WEATHER_NAME[(int)w]); SetWeather(w, false); } }
            }
            if (blend < 1) { blend = Mathf.Min(1, blend + dt / 40f); if (blend >= 1) Now = Next; }
            rainK = Mathf.MoveTowards(rainK, RAIN[(int)Next], dt / 40f);
            fogK = Mathf.MoveTowards(fogK, FOGP[(int)Next], dt * 8);
            var em = rain.emission; em.rateOverTime = 12000 * rainK; var es = splash.emission; es.rateOverTime = 1800 * rainK;
            // день: солнце за облаками поднимается с 6 до 18, рассвет и закат по часу
            float h = Hour;
            float day = Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, h)) * Mathf.Clamp01(Mathf.InverseLerp(20f, 17f, h));
            // утро (≈5–9 ч) приглушено: свет набирает силу медленно, заря мягче
            float morning = Mathf.Clamp01(1 - Mathf.Abs(h - 7f) / 2.5f);
            day *= 1 - 0.7f * morning;
            float dayL = day; day = day * day; // небо и туман светлеют медленнее, чем растёт час
            float glow = Mathf.Clamp01(1 - Mathf.Abs(h - 6.3f) / 1.5f) * 0.3f + Mathf.Clamp01(1 - Mathf.Abs(h - 18.7f) / 1.5f); // заря
            float overcast = rainK > 0.5f || Next == Weather.Fog ? 0.6f : 1f;
            DayK = day * overcast;
            Color nTop = new Color(0.01f, 0.008f, 0.025f), nMid = new Color(0.16f, 0.06f, 0.14f), nBot = new Color(0.05f, 0.03f, 0.05f);
            Color dTop = new Color(0.32f, 0.38f, 0.5f), dMid = new Color(0.56f, 0.58f, 0.64f), dBot = new Color(0.34f, 0.34f, 0.38f);
            Color gMid = new Color(0.95f, 0.52f, 0.42f);
            sky.top.Override(Color.Lerp(nTop, dTop, day));
            sky.middle.Override(Color.Lerp(Color.Lerp(nMid, dMid, day), gMid, glow * 0.35f));
            sky.bottom.Override(Color.Lerp(nBot, dBot, day));
            if (boltT < 0) sky.exposure.Override(DayK * SKY_DAY_EV); // не multiplier: в этом режиме неба HDRP его не учитывает
            sun.enabled = day > 0.01f;
            // сила солнца с поправкой на экспозицию: на заре оно не ярче полудня (днём ≈900 лк при EV +1,5)
            sun.intensity = 170f * day * (Next == Weather.Fog ? 0.35f : overcast) * Mathf.Pow(2, exposureEV + DayK * DAY_EV); // было 318: солнце подсвечивало туман добела; в тумане оно ещё слабее // солнце видно так же, как раньше; кадр днём темнее (DAY_EV), чтобы небо, туман и фонари не засвечивали его
            float sa = Mathf.Lerp(10, 170, Mathf.InverseLerp(6, 18, h));
            sun.transform.rotation = Quaternion.Euler(Mathf.Sin(sa * Mathf.Deg2Rad) * 55 + 8, sa - 90, 0);
            sun.color = Color.Lerp(new Color(1f, 0.7f, 0.55f), new Color(0.88f, 0.9f, 1f), Mathf.Clamp01(day * 2 - glow));
            fogC.meanFreePath.Override(fogK * (1 + day * 0.6f));
            fogC.albedo.Override(Color.Lerp(new Color(0.78f, 0.74f, 0.86f), Next == Weather.Fog ? new Color(0.56f, 0.58f, 0.62f) : new Color(0.7f, 0.72f, 0.76f), day)); // днём туман серый, а не белый
        }
        public void TestBolt() { boltT = 0; } // тест 161
        public string Clock => ((int)Hour).ToString("00") + ":" + ((int)(Hour % 1 * 60)).ToString("00");

        List<Vector3> neonPts; // позиции неона один раз, а не копия списка каждые 0,25 с
        readonly List<int> idx = new List<int>(); readonly List<float> idxD = new List<float>();
        void UpdatePools(bool force)
        {
            Vector3 c = cam.position;
            if (neonPts == null || neonPts.Count != City.Neons.Count) neonPts = City.Neons.ConvertAll(n => n.p);
            Fill(lampPool, City.Lamps, c, lampMax);
            for (int k = 0; k < lampPool.Count; k++)
            {
                var l = lampPool[k]; if (!l.enabled) continue;
                l.transform.position = City.Lamps[idx[k]];
                var sh = k < shadowLamps ? LightShadows.Soft : LightShadows.None; // тени только у ближайших
                if (l.shadows != sh) l.shadows = sh;
            }
            Fill(neonPool, neonPts, c, neonMax);
            for (int k = 0; k < neonPool.Count; k++)
            {
                var l = neonPool[k]; if (!l.enabled) continue;
                var n = City.Neons[idx[k]];
                l.transform.position = n.p; l.color = n.c;
            }
        }
        // Включает в пуле столько источников, сколько ближайших точек; номера точек остаются в idx (по возрастанию расстояния).
        void Fill(List<Light> pool, List<Vector3> pts, Vector3 c, int max)
        {
            idx.Clear(); idxD.Clear();
            int need = Mathf.Min(max, pool.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                float d = (pts[i] - c).sqrMagnitude;
                if (d >= 140 * 140) continue;
                if (idx.Count == need && d >= idxD[need - 1]) continue;
                // вставка в отсортированный список из нескольких десятков ближайших — без сортировки всего города
                int at = idx.Count; while (at > 0 && idxD[at - 1] > d) at--;
                idx.Insert(at, i); idxD.Insert(at, d);
                if (idx.Count > need) { idx.RemoveAt(need); idxD.RemoveAt(need); }
            }
            for (int k = 0; k < pool.Count; k++) pool[k].enabled = k < idx.Count;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            View = cam.position;
            WeatherUpdate(Time.deltaTime);
            // земля намокает под дождём быстро, а сохнет медленно
            ground = Mathf.MoveTowards(ground, Mathf.Clamp01(rainK * 1.6f), Time.deltaTime * (rainK * 1.6f > ground ? 1 / 60f : 1 / 300f));
            Mats.Wet(ground);
            exposure.fixedExposure.Override(exposureEV + DayK * DAY_EV);
            hurtK = Mathf.Max(0, hurtK - Time.deltaTime * 1.2f);
            // молния: двойная вспышка неба, через 1–3 с раскат грома
            float udt = Rt.Dt;
            nextBolt -= udt;
            if (nextBolt <= 0) { nextBolt = Random.Range(25f, 60f); if (rainK > 0.6f) { boltT = 0; thunderIn = Random.Range(1f, 3f); } }
            if (boltT >= 0)
            {
                boltT += udt;
                float fl = (boltT < 0.07f || (boltT > 0.14f && boltT < 0.24f)) ? 1 : 0;
                sky.exposure.Override(DayK * SKY_DAY_EV + fl * 2.2f * (1 - DayK));
                bolt.enabled = fl > 0; bolt.intensity = fl * 6;
                if (boltT > 0.3f) { boltT = -1; bolt.enabled = false; }
            }
            if (thunderIn > 0) { thunderIn -= udt; if (thunderIn <= 0 && Sfx.I != null) Sfx.I.Play(Sfx.I.thunder, 0.9f, Random.Range(0.8f, 1.1f)); }
            var pl = Player.I;
            float low = pl ? Mathf.Clamp01(1 - pl.Hp / 35f) : 0;
            vig.color.Override(Color.Lerp(Color.black, new Color(0.6f, 0, 0), Mathf.Max(hurtK, low * 0.7f)));
            vig.intensity.Override(0.3f + hurtK * 0.25f + low * 0.15f);
            var x = Exo.I;
            float chrono = x != null && x.ChronoT > 0 ? 1 : 0;
            float glitch = x != null ? Mathf.Max(Mathf.Clamp01(x.GlitchT * 3), x.Worn && x.Over ? 0.7f + 0.3f * Mathf.PerlinNoise(Time.unscaledTime * 9, 0) : 0) : 0;
            grade.saturation.Override(10f - low * 70f - chrono * 35f);
            grade.colorFilter.Override(Color.Lerp(Color.white, new Color(0.75f, 0.88f, 1f), chrono));
            chrom.intensity.Override(0.04f + Mathf.Max(glitch, chrono * 0.5f) * 0.96f);
            grain.intensity.Override(0.12f + glitch * 0.7f);
            Vector3 c = cam.position;
            Vector3 fwd = cam.forward; fwd.y = 0;
            // под крышей дождя нет: капли не падают в комнату, шум дождя глуше
            bool indoor = Physics.Raycast(c + Vector3.up * 0.2f, Vector3.up, 40, 1, QueryTriggerInteraction.Ignore);
            if (indoor != wasIndoor)
            {
                wasIndoor = indoor;
                var em = rain.emission; em.enabled = !indoor; var es = splash.emission; es.enabled = !indoor;
                if (indoor) { rain.Clear(); splash.Clear(); }
            }
            if (Sfx.I != null) Sfx.I.Muffle(Cars.I != null && Cars.I.Driving != null ? 2500 : indoor ? 1500 : 22000, Cars.I != null && Cars.I.Driving != null && !indoor ? rainK : 0);
            if (Sfx.I != null && Sfx.I.rainSrc != null) Sfx.I.rainSrc.volume = Mathf.MoveTowards(Sfx.I.rainSrc.volume, (indoor ? 0.12f : 0.45f) * Mathf.Clamp01(rainK * 1.3f + 0.05f) * (Cars.I != null && Cars.I.Driving != null ? 0.5f : 1), Rt.Dt * 0.6f);
            rain.transform.position = c + fwd.normalized * 12 + Vector3.up * 16;
            splash.transform.position = new Vector3(c.x, 0.13f, c.z) + fwd.normalized * 8;
            poolT -= Rt.Dt;
            if (poolT <= 0) { poolT = 0.25f; UpdatePools(false); }
        }
    }
}
