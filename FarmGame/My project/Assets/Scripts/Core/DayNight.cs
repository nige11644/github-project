using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 昼夜循环（第 10 阶段）：白天 3 分钟适合探索，夜晚 1 分钟骷髅成群钻出来。
    /// 夜里天色变暗发红、雾更浓更近；刷怪速度 ×2.2，魂火掉落翻倍。
    /// 只改现有的太阳光、环境光和雾（Atmosphere 里设置的那套），不新加模型。
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        public const float DaySeconds = 180f, NightSeconds = 60f;
        const float FadeSeconds = 5f;

        /// <summary>0 白天 ~ 1 深夜（平滑过渡）。</summary>
        public static float NightAmount { get; private set; }
        public static bool IsNight { get; private set; }
        /// <summary>当前阶段还剩几秒。</summary>
        public static float PhaseLeft { get; private set; }

        /// <summary>刷普通怪的速度倍率。</summary>
        public static float SpawnMultiplier => 1f + 1.2f * NightAmount;
        /// <summary>魂火掉落倍率。</summary>
        public static float SoulMultiplier => 1f + NightAmount;

        Light sun;
        bool captured;
        float sunIntensity;
        Color sunColor, sky, equator, ground, fog;
        float fogEnd;

        void OnEnable() => GameManager.Restarted += ResetCycle;
        void OnDisable() => GameManager.Restarted -= ResetCycle;

        void ResetCycle()
        {
            NightAmount = 0f;
            IsNight = false;
            PhaseLeft = DaySeconds;
            Apply();
        }

        void Capture()
        {
            if (captured) return;
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional) { sun = light; break; }
            if (sun == null) return;
            captured = true;
            sunIntensity = sun.intensity;
            sunColor = sun.color;
            sky = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            fogEnd = RenderSettings.fogEndDistance;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            Capture();
            if (!gm.IsPlaying) return;

            float t = gm.ElapsedTime % (DaySeconds + NightSeconds);
            bool night = t >= DaySeconds;
            PhaseLeft = night ? DaySeconds + NightSeconds - t : DaySeconds - t;

            if (night != IsNight)
            {
                IsNight = night;
                if (night)
                {
                    HUD.Toast("夜幕降临！骷髅成群出没，魂火掉落翻倍");
                    CameraFollow.Shake(0.15f, 0.4f);
                    Sfx.Emerge();
                }
                else
                {
                    HUD.Toast("天亮了，趁现在去探索地图");
                }
            }
            if (!night && PhaseLeft < 10f && PhaseLeft + Time.deltaTime >= 10f) HUD.Toast("还有 10 秒入夜……");

            NightAmount = Mathf.MoveTowards(NightAmount, night ? 1f : 0f, Time.deltaTime / FadeSeconds);
            Apply();
        }

        void Apply()
        {
            if (!captured) return;
            float k = NightAmount;
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * 0.62f, k); // 夜里别压太暗：怪和 Boss 要看得清
                sun.color = Color.Lerp(sunColor, new Color(0.85f, 0.6f, 0.8f), k);
            }
            Color tint = new Color(0.85f, 0.62f, 0.8f);
            RenderSettings.ambientSkyColor = Color.Lerp(sky, sky * tint * 0.95f, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(equator, equator * tint * 0.95f, k);
            RenderSettings.ambientGroundColor = Color.Lerp(ground, ground * 0.85f, k);
            RenderSettings.fogColor = Color.Lerp(fog, new Color(0.26f, 0.17f, 0.3f), k);
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd, fogEnd * 0.78f, k);
        }
    }
}
