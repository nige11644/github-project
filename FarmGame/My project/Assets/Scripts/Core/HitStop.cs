using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 命中停顿：重击、大招、击杀精英、主角受伤时，让时间几乎停住几十毫秒，打击更「实」。
    /// 只在游戏进行中生效；期间如果进入暂停或升级面板，不会去改它们设的时间。
    /// </summary>
    public class HitStop : MonoBehaviour
    {
        static HitStop instance;
        float until;
        bool active;
        float cooldownUntil;

        /// <param name="seconds">停顿时长（真实时间），最多 0.15 秒。</param>
        /// <param name="timeScale">停顿期间的时间流速，0.05 表示几乎静止。</param>
        public static void Do(float seconds, float timeScale = 0.05f)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying) return;
            if (instance == null) instance = new GameObject("HitStop").AddComponent<HitStop>();

            float now = Time.unscaledTime;
            if (!instance.active && now < instance.cooldownUntil) return; // 连续触发时留点间隔，避免一直卡顿
            instance.until = Mathf.Max(instance.until, now + Mathf.Min(seconds, 0.15f));
            if (!instance.active)
            {
                instance.active = true;
                Time.timeScale = timeScale;
            }
        }

        void Update()
        {
            if (!active || Time.unscaledTime < until) return;
            active = false;
            cooldownUntil = Time.unscaledTime + 0.06f;
            var gm = GameManager.Instance;
            if (gm != null && gm.IsPlaying && Time.timeScale < 1f) Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
