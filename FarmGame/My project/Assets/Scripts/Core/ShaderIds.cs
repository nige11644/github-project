using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>常用 Shader 属性 ID，避免每次用字符串查找。</summary>
    public static class ShaderIds
    {
        /// <summary>URP Lit 的主颜色。</summary>
        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    }
}
