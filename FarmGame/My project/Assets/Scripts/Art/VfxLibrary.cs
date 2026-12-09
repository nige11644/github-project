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
        [Tooltip("地裂（Free Slash VFX 的 Ground Crack），野蛮人锤子砸地用")]
        public Texture2D groundCrack;
        [Tooltip("经验魂晶 / 法师飞弹外圈的柔光（Kenney light_02）")]
        public Texture2D softGlow;
        [Tooltip("冲刺技能图标：一团旋风（Kenney twirl_02）")]
        public Texture2D dashIcon;

        [Header("现成刀光预制体（Free Slash VFX / Stylized Slash VFX，资源商店免费包）")]
        [Tooltip("普通挥砍（骑士剑）")]
        public GameObject slashPrefab;
        [Tooltip("火焰挥砍")]
        public GameObject slashFirePrefab;
        [Tooltip("雷电挥砍")]
        public GameObject slashElectricPrefab;
        [Tooltip("单次撞击（重击命中）")]
        public GameObject impactPrefab;
        [Tooltip("多重撞击（野蛮人跳砸落地）")]
        public GameObject multiImpactPrefab;
        [Tooltip("粗刀光：盗贼影袭（白黑）")]
        public GameObject heavySlashDark;
        [Tooltip("粗刀光：野蛮人狂暴（白红）")]
        public GameObject heavySlashRed;

        [Header("Cartoon FX Remaster Free（资源商店免费包）：法师的法术特效")]
        [Tooltip("魔法飞弹的发光核心（循环）")]
        public GameObject cfxMissile;
        [Tooltip("魔法飞弹命中")]
        public GameObject cfxMagicHit;
        [Tooltip("落雷劈中的电击爆点")]
        public GameObject cfxElectricHit;
        [Tooltip("冰霜新星：每圈冰刺炸开的冰花")]
        public GameObject cfxIceHit;
        [Tooltip("冰霜新星：脚下一圈旋转冰刃")]
        public GameObject cfxIceSpiral;
        [Tooltip("陨石落地的火焰爆炸")]
        public GameObject cfxFireExplosion;
        [Tooltip("施法时的魔法烟雾")]
        public GameObject cfxMagicPoof;
        [Tooltip("Boss：砸地的地面冲击")]
        public GameObject cfxGroundHit;
        [Tooltip("Boss：爆炸（猛击、狂暴、落点）")]
        public GameObject cfxExplosion;
        [Tooltip("Boss：巨龙朝前喷火")]
        public GameObject cfxFireBreath;
        [Tooltip("Boss：亡灵召唤时升起的灵魂")]
        public GameObject cfxSoulsEscape;
        [Tooltip("Boss：出场时浮现的骷髅头幽影")]
        public GameObject cfxSkullHead;
        [Tooltip("骑士旋风斩：一圈旋转的刀光（白色）")]
        public GameObject cfxSpinPlain;
        [Tooltip("剑气命中的十字刀痕")]
        public GameObject cfxSwordHit;
        [Tooltip("毒池：冒起来的毒雾")]
        public GameObject cfxPoisonCloud;
        [Tooltip("开宝箱的光芒")]
        public GameObject cfxLightHit;

        [Header("刀光朝向微调（看了预览截图后调）")]
        [Tooltip("Free Slash 刀光在「面朝 +Z」基础上再转多少度")]
        public Vector3 slashEuler = new Vector3(0f, 90f, 0f);
        [Tooltip("Free Slash 刀光：攻击半径 1 米对应的缩放")]
        public float slashScalePerMeter = 0.5f;
        [Tooltip("粗刀光（VFX Graph）在「面朝 +Z」基础上再转多少度")]
        public Vector3 heavyEuler = Vector3.zero;
        [Tooltip("粗刀光：攻击半径 1 米对应的缩放")]
        public float heavyScalePerMeter = 0.5f;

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
