using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 敌人头顶飘起的伤害数字。数字往上飘、渐渐变淡。
    /// 暴击按层数变色变大：普通白、暴击黄、超暴橙、三重暴击及以上红；大数字缩写成 K / M。
    /// 同屏最多显示 maxNumbers 个，超出时最早的先消失。
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        static DamageNumbers instance;

        public int maxNumbers = 80;
        public float lifetime = 0.7f;
        public float riseSpeed = 1.6f;
        [Tooltip("伤害达到多少算「大伤害」，用大号黄字")]
        public float bigHitThreshold = 30f;

        struct Number
        {
            public Vector3 position;
            public float value;
            public float born;
            public int tier;
        }

        readonly List<Number> numbers = new List<Number>();
        GUIStyle[] styles, shadows;
        static readonly Color[] TierColors =
        {
            Color.white,
            new Color(1f, 0.88f, 0.25f),
            new Color(1f, 0.55f, 0.15f),
            new Color(1f, 0.2f, 0.2f),
        };
        static readonly int[] TierSizes = { 18, 24, 29, 34 };

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void OnEnable() => GameManager.Restarted += numbers.Clear;
        void OnDisable() => GameManager.Restarted -= numbers.Clear;

        /// <param name="critTier">暴击层数：0 普通，1 暴击，2 超暴，3+ 更多。</param>
        public static void Add(Vector3 worldPosition, float amount, int critTier = 0)
        {
            if (instance == null || amount < 0.5f) return;
            var list = instance.numbers;
            if (list.Count >= instance.maxNumbers) list.RemoveAt(0);
            worldPosition.x += Random.Range(-0.3f, 0.3f);
            list.Add(new Number
            {
                position = worldPosition,
                value = amount,
                born = Time.time,
                tier = Mathf.Clamp(critTier, 0, TierColors.Length - 1),
            });
        }

        void Update()
        {
            // 在 Update 里清理过期的数字（OnGUI 一帧会调用好几次，不在那里改列表）。
            float now = Time.time;
            numbers.RemoveAll(n => now - n.born > lifetime);
        }

        void OnGUI()
        {
            if (numbers.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            EnsureStyles();

            GUI.depth = 10; // 画在其他界面下面
            float now = Time.time;
            Color old = GUI.color;
            foreach (var n in numbers)
            {
                float age = now - n.born;
                Vector3 world = n.position + Vector3.up * (1.3f + age * riseSpeed);
                Vector3 screen = cam.WorldToScreenPoint(world);
                if (screen.z < 0f) continue;

                float alpha = 1f - Mathf.Clamp01(age / lifetime);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                // 暴击数字出现时先放大再回落，更有冲击感
                int tier = n.tier;
                var rect = new Rect(screen.x - 70f, Screen.height - screen.y - 20f, 140f, 40f);
                string text = DamageStats.Format(n.value) + (tier >= 2 ? "!" : "");
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, shadows[tier]);
                GUI.Label(rect, text, styles[tier]);
            }
            GUI.color = old;
        }

        void EnsureStyles()
        {
            if (styles != null) return;
            styles = new GUIStyle[TierColors.Length];
            shadows = new GUIStyle[TierColors.Length];
            for (int i = 0; i < TierColors.Length; i++)
            {
                styles[i] = Make(TierSizes[i], TierColors[i]);
                shadows[i] = Make(TierSizes[i], new Color(0f, 0f, 0f, 0.8f));
            }
        }

        static GUIStyle Make(int size, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            style.normal.textColor = color;
            if (UiKit.Font != null) style.font = UiKit.Font; // 和界面用同一套字体
            return style;
        }
    }
}
