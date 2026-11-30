using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>在一段时间内把物体从一个大小缩放到另一个大小（先快后慢），用于烟雾、冲击波等特效。</summary>
    public class ScaleOverLife : MonoBehaviour
    {
        Vector3 from;
        Vector3 to;
        float startTime;
        float duration = 0.3f;

        public void Play(Vector3 fromScale, Vector3 toScale, float seconds)
        {
            from = fromScale;
            to = toScale;
            duration = Mathf.Max(0.01f, seconds);
            startTime = Time.time;
            transform.localScale = from;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - startTime) / duration);
            float eased = 1f - (1f - t) * (1f - t); // 先快后慢
            transform.localScale = Vector3.LerpUnclamped(from, to, eased);
        }
    }
}
