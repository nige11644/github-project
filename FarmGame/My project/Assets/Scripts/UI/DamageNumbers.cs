using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 敌人头顶飘起的伤害数字。数字往上飘、渐渐变淡；大伤害用更大的黄色字。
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
            public int value;
            public float born;
            public bool big;
        }

        readonly List<Number> numbers = new List<Number>();
        GUIStyle normalStyle, bigStyle, shadowStyle, bigShadowStyle;

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void OnEnable() => GameManager.Restarted += numbers.Clear;
        void OnDisable() => GameManager.Restarted -= numbers.Clear;

        public static void Add(Vector3 worldPosition, float amount)
        {
            if (instance == null || amount < 0.5f) return;
            var list = instance.numbers;
            if (list.Count >= instance.maxNumbers) list.RemoveAt(0);
            worldPosition.x += Random.Range(-0.3f, 0.3f);
            list.Add(new Number
            {
                position = worldPosition,
                value = Mathf.RoundToInt(amount),
                born = Time.time,
                big = amount >= instance.bigHitThreshold,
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
                var rect = new Rect(screen.x - 50f, Screen.height - screen.y - 15f, 100f, 30f);
                string text = n.value.ToString();
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, n.big ? bigShadowStyle : shadowStyle);
                GUI.Label(rect, text, n.big ? bigStyle : normalStyle);
            }
            GUI.color = old;
        }

        void EnsureStyles()
        {
            if (normalStyle != null) return;
            normalStyle = Make(18, Color.white);
            bigStyle = Make(26, new Color(1f, 0.85f, 0.25f));
            shadowStyle = Make(18, new Color(0f, 0f, 0f, 0.8f));
            bigShadowStyle = Make(26, new Color(0f, 0f, 0f, 0.8f));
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
            return style;
        }
    }
}
