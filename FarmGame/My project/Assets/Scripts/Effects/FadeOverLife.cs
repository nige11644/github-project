using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>在一段时间内把发光特效从指定颜色淡出到透明（刀光、光环用）。</summary>
    public class FadeOverLife : MonoBehaviour
    {
        Renderer target;
        MaterialPropertyBlock block;
        Color color = Color.white;
        float startTime;
        float duration = 0.2f;

        // 对象池取出时还没激活就会调用 Play，所以这里懒加载，不依赖 Awake。
        void EnsureInit()
        {
            if (block != null) return;
            target = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        public void Play(Color startColor, float seconds)
        {
            color = startColor;
            duration = Mathf.Max(0.01f, seconds);
            startTime = Time.time;
            Apply(1f);
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - startTime) / duration);
            Apply(1f - t * t);
        }

        void Apply(float alpha)
        {
            EnsureInit();
            if (target == null) return;
            Color c = color;
            c.a *= alpha;
            target.GetPropertyBlock(block);
            block.SetColor(ShaderIds.BaseColor, c);
            target.SetPropertyBlock(block);
        }
    }
}
