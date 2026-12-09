using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 特效贴图清单（Kenney Particle Pack，CC0）。
    /// 打开项目时编辑器自动从 Assets/Art/Kenney 里挑好贴图，生成 Assets/Resources/VfxLibrary.asset。
    /// 运行时找不到它（或某张贴图为空）就退回代码画的圆点/圆环，不会报错。
    /// </summary>
    public class VfxLibrary : ScriptableObject
    {
        [Tooltip("命中火花、爆点光点：四角星")]
        public Texture2D spark;
        [Tooltip("冲击环、预警外圈：发光圆环")]
        public Texture2D ring;
        [Tooltip("施法时脚下的魔法阵")]
        public Texture2D magicCircle;
        [Tooltip("地面焦痕")]
        public Texture2D scorch;
        [Tooltip("撞击瞬间的星形爆光")]
        public Texture2D impact;
        [Tooltip("挥砍刀光（月牙）")]
        public Texture2D slash;
        [Tooltip("落雷地面电光")]
        public Texture2D electric;
        [Tooltip("烟尘")]
        public Texture2D smoke;
        [Tooltip("打中敌人的四角星光")]
        public Texture2D hitStar;
        [Tooltip("近战挥砍时地上的月牙刀光")]
        public Texture2D slashArc;
        [Tooltip("爪痕 / 连斩")]
        public Texture2D scratch;
        [Tooltip("从天劈下的竖直闪电")]
        public Texture2D bolt;
        [Tooltip("远程出手的火舌")]
        public Texture2D muzzle;

        static VfxLibrary cached;
        static bool loaded;

        public static VfxLibrary Load()
        {
            if (!loaded)
            {
                cached = Resources.Load<VfxLibrary>("VfxLibrary");
                loaded = true;
            }
            return cached;
        }
    }
}
