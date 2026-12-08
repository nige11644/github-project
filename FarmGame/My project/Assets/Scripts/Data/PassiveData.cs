using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>被动道具影响的属性。</summary>
    public enum StatType
    {
        Damage,       // 伤害倍率 +x
        MoveSpeed,    // 移速倍率 +x
        PickupRadius, // 拾取半径倍率 +x
        Cooldown,     // 冷却 -x
        Armor,        // 每次受伤减少 x 点
        Amount,       // 投射物 +x
        CritChance,   // 暴击率 +x（0.05 = +5%，超过 100% 会「超暴」）
        CritDamage,   // 暴击伤害倍率 +x（基础 ×2）
        Luck,         // 幸运 +x：升级时更容易出稀有/史诗/传说
    }

    /// <summary>一个被动道具：每升一级，对某个属性加多少。</summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Passive", fileName = "Passive")]
    public class PassiveData : ScriptableObject
    {
        public string id;
        public string displayName;
        [Tooltip("三选一卡片上的一句话，如「伤害 +10%」")]
        public string description;
        public StatType stat;
        [Tooltip("每级加多少。倍率类填 0.1 表示 +10%；护甲、投射物填整数")]
        public float valuePerLevel = 0.1f;
        public int maxLevel = 5;
        public Color color = Color.white;
    }
}
