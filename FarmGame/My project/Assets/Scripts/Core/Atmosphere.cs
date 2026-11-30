using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CuteSurvivors
{
    /// <summary>
    /// 场景氛围：地牢灯光（冷色月光 + 暖色火把）、雾、后期（泛光、暗角、调色）、飘浮的灰尘、主角身边的暖光。
    /// 火把光会轻微闪烁。全部在运行时用代码设置，不改场景文件。
    /// </summary>
    public class Atmosphere : MonoBehaviour
    {
        public static readonly Color FogColor = new Color(0.12f, 0.1f, 0.14f);
        public static readonly Color TorchColor = new Color(1f, 0.62f, 0.3f);

        struct Flicker
        {
            public Light light;
            public float baseIntensity;
            public float seed;
        }

        static readonly List<Flicker> torches = new List<Flicker>();
        static Atmosphere instance;

        /// <summary>设置整体光照、雾和后期，并在主角身上加暖光和灰尘。</summary>
        public static void Setup(Transform player, bool dungeonMood)
        {
            if (instance == null) instance = new GameObject("Atmosphere").AddComponent<Atmosphere>();

            if (dungeonMood)
            {
                SetupSun();
                SetupAmbientAndFog();
            }
            SetupPostProcessing();
            if (player != null)
            {
                AddPlayerLight(player);
                AddDust(player);
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            torches.Clear();
        }

        // ---------------- 光照 ----------------

        static void SetupSun()
        {
            Light sun = null;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) { sun = light; break; }
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // 偏冷的月光，让火把的暖光更显眼。
            sun.color = new Color(0.72f, 0.78f, 1f);
            sun.intensity = 0.75f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        }

        static void SetupAmbientAndFog()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.37f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.26f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.11f, 0.11f);

            // 屏幕远端（画面上方）渐渐隐入暗雾，有纵深感。
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 50f;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = FogColor;
            }
        }

        static void SetupPostProcessing()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            var go = new GameObject("PostFX");
            go.transform.SetParent(instance.transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50; // 盖过场景里自带的 Global Volume

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.05f, 0.02f, 0.06f));

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.2f);
            color.contrast.Override(15f);
            color.saturation.Override(12f);

            // 暗部偏紫蓝、亮部偏暖，卡通又不平。
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.45f, 0.42f, 0.62f));
            split.highlights.Override(new Color(0.65f, 0.55f, 0.42f));
            split.balance.Override(-10f);
        }

        static void AddPlayerLight(Transform player)
        {
            var go = new GameObject("HeroLight");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.85f, 0.65f);
            light.range = 9f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;
        }

        // ---------------- 火把 ----------------

        /// <summary>在 parent 下加一盏会闪烁的点光源，embers 为 true 时再冒些火星。</summary>
        public static Light AddTorchLight(Transform parent, Vector3 worldPosition, Color color, float range,
                                          float intensity, bool embers)
        {
            var go = new GameObject("TorchLight");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            torches.Add(new Flicker { light = light, baseIntensity = intensity, seed = Random.value * 100f });

            if (embers) AddEmbers(go.transform, color);
            return light;
        }

        static void AddEmbers(Transform parent, Color color)
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new Color(color.r, color.g * 0.8f, color.b * 0.5f, 1f);
            main.maxParticles = 30;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.12f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.8f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Vfx.GlowMaterial;
            ps.Play();
        }

        // ---------------- 灰尘 ----------------

        static void AddDust(Transform player)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, 1.5f, 2f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new Color(1f, 0.9f, 0.7f, 0.35f);
            main.maxParticles = 250;

            var emission = ps.emission;
            emission.rateOverTime = 30f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 3f, 24f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.3f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Vfx.GlowMaterial;
            ps.Play();
        }

        // ---------------- 闪烁 ----------------

        void Update()
        {
            float t = Time.time * 7f;
            for (int i = torches.Count - 1; i >= 0; i--)
            {
                Flicker f = torches[i];
                if (f.light == null) { torches.RemoveAt(i); continue; }
                float n = Mathf.PerlinNoise(t, f.seed);
                f.light.intensity = f.baseIntensity * (0.8f + 0.35f * n);
            }
        }
    }
}
