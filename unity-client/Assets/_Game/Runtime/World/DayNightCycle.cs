using UnityEngine;

namespace Lunhui
{
    public sealed class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }
        public string ClockLabel { get; private set; } = "辰时 · 晴";
        /// <summary>夜色浓度 0..1，由光照关键帧插值得到；后处理与玩法（敌人攻击/掉落）都读它。</summary>
        public float NightAmount { get; private set; }
        public bool IsNight => NightAmount >= .5f;
        public bool IsRaining => raining;

        private const float DaySeconds = 480f;
        private const float RainFadeSeconds = 3f;
        private const float RainRate = 1000f;
        private static readonly int SkyTint = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColor = Shader.PropertyToID("_GroundColor");
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");
        private static readonly int TintColor = Shader.PropertyToID("_TintColor");
        private static readonly int MaterialColor = Shader.PropertyToID("_Color");
        private static readonly string[] ClearLabels = { "子时 · 晴", "丑时 · 晴", "寅时 · 晴", "卯时 · 晴", "辰时 · 晴", "巳时 · 晴", "午时 · 晴", "未时 · 晴", "申时 · 晴", "酉时 · 晴", "戌时 · 晴", "亥时 · 晴" };
        private static readonly string[] RainLabels = { "子时 · 雨", "丑时 · 雨", "寅时 · 雨", "卯时 · 雨", "辰时 · 雨", "巳时 · 雨", "午时 · 雨", "未时 · 雨", "申时 · 雨", "酉时 · 雨", "戌时 · 雨", "亥时 · 雨" };

        private struct Lighting
        {
            public Color sky, equator, ground, fog, light, skyTint, skyGround;
            public float density, intensity, exposure;
        }

        private static readonly Lighting Night = new Lighting
        {
            sky = new Color(.12f, .17f, .28f), equator = new Color(.08f, .12f, .19f), ground = new Color(.05f, .07f, .11f),
            fog = new Color(.10f, .15f, .24f), density = .017f, light = new Color(.45f, .55f, .8f), intensity = .12f,
            skyTint = new Color(.16f, .22f, .39f), skyGround = new Color(.09f, .12f, .18f), exposure = .25f
        };
        private static readonly Lighting Dawn = new Lighting
        {
            sky = new Color(.77f, .57f, .61f), equator = new Color(.68f, .49f, .46f), ground = new Color(.32f, .28f, .29f),
            fog = new Color(.84f, .65f, .61f), density = .016f, light = new Color(1f, .71f, .56f), intensity = .57f,
            skyTint = new Color(.83f, .60f, .63f), skyGround = new Color(.69f, .49f, .42f), exposure = .82f
        };
        private static readonly Lighting Day = new Lighting
        {
            sky = new Color(.57f, .7f, .7f), equator = new Color(.52f, .62f, .5f), ground = new Color(.38f, .37f, .29f),
            fog = new Color(.65f, .76f, .7f), density = .012f, light = new Color(1f, .92f, .76f), intensity = 1.15f,
            skyTint = new Color(.58f, .7f, .68f), skyGround = new Color(.67f, .72f, .59f), exposure = 1.14f
        };
        private static readonly Lighting Dusk = new Lighting
        {
            sky = new Color(.79f, .47f, .35f), equator = new Color(.69f, .38f, .29f), ground = new Color(.32f, .24f, .20f),
            fog = new Color(.81f, .48f, .34f), density = .015f, light = new Color(1f, .55f, .29f), intensity = .65f,
            skyTint = new Color(.87f, .52f, .36f), skyGround = new Color(.66f, .36f, .25f), exposure = .83f
        };
        private static readonly float[] Times = { 0f, .20f, .22f, .30f, .62f, .72f, .80f, 1f };
        private static readonly Lighting[] Frames = { Night, Night, Dawn, Day, Day, Dusk, Night, Night };
        private static readonly float[] Nightness = { 1f, 1f, 0f, 0f, 0f, 0f, 1f, 1f };

        private Light sun;
        private Material skybox, rainMaterial, fireflyMaterial;
        private bool hasSkyTint, hasGroundColor, hasExposure;
        private Transform cameraTransform, rainTransform, fireflyTransform;
        private ParticleSystem rain, fireflies;
        private ParticleSystem.EmissionModule rainEmission;
        private float dayTime = DaySeconds * 7f / 24f;
        private float rollRemaining, rainRemaining, rainStrength;
        private bool raining, firefliesOn;
        private int lastMinute = -1;

        public static DayNightCycle Create(Transform worldRoot)
        {
            if (Instance != null && Instance.transform.parent == worldRoot) return Instance;
            var owner = new GameObject("Day Night Cycle");
            owner.transform.SetParent(worldRoot, false);
            var cycle = owner.AddComponent<DayNightCycle>();
            Instance = cycle;
            cycle.Initialize();
            return cycle;
        }

        private void Initialize()
        {
            sun = RenderSettings.sun;
            skybox = RenderSettings.skybox;
            hasSkyTint = skybox != null && skybox.HasProperty(SkyTint);
            hasGroundColor = skybox != null && skybox.HasProperty(GroundColor);
            hasExposure = skybox != null && skybox.HasProperty(Exposure);
            var camera = Camera.main;
            cameraTransform = camera != null ? camera.transform : transform;
            rollRemaining = Random.Range(60f, 120f);
            BuildRain();
            BuildFireflies();
            FollowCamera();
            ApplyLighting(dayTime / DaySeconds);
            RefreshClock();
        }

        private static Material MakeParticleMaterial(string shaderName, Color tint)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) return null;
            var material = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            if (material.HasProperty(TintColor)) material.SetColor(TintColor, tint);
            else if (material.HasProperty(MaterialColor)) material.color = tint;
            return material;
        }

        private ParticleSystem MakeParticles(string objectName, Material material, out Transform emitter)
        {
            var owner = new GameObject(objectName);
            emitter = owner.transform;
            emitter.SetParent(transform, false);
            var system = owner.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.startSpeed = 0f;
            var renderer = owner.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = material != null;
            return system;
        }

        private void BuildRain()
        {
            rainMaterial = MakeParticleMaterial("Legacy Shaders/Particles/Alpha Blended", new Color(.75f, .82f, .9f, .35f));
            rain = MakeParticles("Drizzle", rainMaterial, out rainTransform);
            var main = rain.main;
            main.maxParticles = 1400;
            main.startLifetime = 1.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(.022f, .038f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 26f);
            var velocity = rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .65f;
            velocity.y = -12f;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .022f;
            renderer.lengthScale = 1.6f;
            rainEmission = rain.emission;
            rainEmission.rateOverTime = 0f;
        }

        private void BuildFireflies()
        {
            fireflyMaterial = MakeParticleMaterial("Legacy Shaders/Particles/Additive", new Color(.7f, 1f, .65f, .8f));
            fireflies = MakeParticles("Fireflies", fireflyMaterial, out fireflyTransform);
            var main = fireflies.main;
            main.maxParticles = 40;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.045f, .085f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var shape = fireflies.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 10f;
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var noise = fireflies.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = .45f;
            noise.frequency = .35f;
            noise.scrollSpeed = .18f;
            var emission = fireflies.emission;
            emission.rateOverTime = 8f;
        }

        private void Update()
        {
            if (Instance != this) return;
            float dt = Time.unscaledDeltaTime;
            dayTime = Mathf.Repeat(dayTime + dt, DaySeconds);
            TickWeather(dt);
            float phase = dayTime / DaySeconds;
            ApplyLighting(phase);
            bool night = IsNight;
            if (night != firefliesOn)
            {
                firefliesOn = night;
                if (night) fireflies.Play(false);
                else fireflies.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            RefreshClock();
        }

        private void TickWeather(float dt)
        {
            if (raining)
            {
                rainRemaining -= dt;
                if (rainRemaining <= 0f) raining = false;
            }
            rollRemaining -= dt;
            if (rollRemaining <= 0f)
            {
                raining = Random.value < .28f;
                rainRemaining = raining ? Random.Range(40f, 80f) : 0f;
                rollRemaining = Random.Range(Mathf.Max(60f, rainRemaining + RainFadeSeconds), 120f);
                if (raining && !rain.isPlaying) rain.Play(false);
            }
            float strength = Mathf.MoveTowards(rainStrength, raining ? 1f : 0f, dt / RainFadeSeconds);
            if (strength == rainStrength) return;
            rainStrength = strength;
            rainEmission.rateOverTime = RainRate * strength;
            if (strength == 0f) rain.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void ApplyLighting(float phase)
        {
            int next = 1;
            while (next < Times.Length - 1 && phase > Times[next]) next++;
            float blend = Mathf.InverseLerp(Times[next - 1], Times[next], phase);
            ref readonly Lighting a = ref Frames[next - 1];
            ref readonly Lighting b = ref Frames[next];
            NightAmount = Mathf.Lerp(Nightness[next - 1], Nightness[next], blend);
            ScreenFx.NightFactor = NightAmount;
            RenderSettings.ambientSkyColor = Color.Lerp(a.sky, b.sky, blend);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.equator, b.equator, blend);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ground, b.ground, blend);
            Color fog = Color.Lerp(a.fog, b.fog, blend);
            Color coolFog = new Color(fog.r * .72f, fog.g * .86f, fog.b * .95f + .035f);
            RenderSettings.fogColor = Color.Lerp(fog, coolFog, rainStrength);
            RenderSettings.fogDensity = Mathf.Lerp(a.density, b.density, blend) * (1f + .9f * rainStrength);
            if (sun != null)
            {
                float altitude = -43f * Mathf.Cos(phase * 2f * Mathf.PI);
                sun.transform.rotation = Quaternion.Euler(Mathf.Abs(altitude), -33f, 0f);
                sun.color = Color.Lerp(a.light, b.light, blend);
                sun.intensity = Mathf.Lerp(a.intensity, b.intensity, blend) * Mathf.Lerp(1f, .55f, rainStrength);
            }
            if (skybox == null) return;
            if (hasSkyTint) skybox.SetColor(SkyTint, Color.Lerp(a.skyTint, b.skyTint, blend));
            if (hasGroundColor) skybox.SetColor(GroundColor, Color.Lerp(a.skyGround, b.skyGround, blend));
            if (hasExposure) skybox.SetFloat(Exposure, Mathf.Lerp(a.exposure, b.exposure, blend));
        }

        private void RefreshClock()
        {
            int minute = Mathf.FloorToInt(dayTime * (1440f / DaySeconds));
            if (minute == lastMinute) return;
            lastMinute = minute;
            int index = ((minute / 60 + 1) / 2) % 12;
            ClockLabel = raining ? RainLabels[index] : ClearLabels[index];
        }

        private void LateUpdate()
        {
            if (Instance == this) FollowCamera();
        }

        private void FollowCamera()
        {
            if (cameraTransform == null) return;
            Vector3 position = cameraTransform.position;
            rainTransform.position = position + Vector3.up * 8f;
            fireflyTransform.position = position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (rain != null) Destroy(rain.gameObject);
            if (fireflies != null) Destroy(fireflies.gameObject);
            if (rainMaterial != null) Destroy(rainMaterial);
            if (fireflyMaterial != null) Destroy(fireflyMaterial);
        }
    }
}
