using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 一个可选角色：初始武器和属性加成。
    /// 角色专属武器在 WeaponData 的 exclusiveTo 里设置；没设的武器和全部被动所有角色通用。
    /// </summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Character", fileName = "Character")]
    public class CharacterData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        [Tooltip("原型阶段主角的颜色")]
        public Color color = new Color(0.3f, 0.6f, 1f);
        public WeaponData startingWeapon;

        [Header("属性加成（0.2 表示 +20%）")]
        public float healthBonus;
        public float damageBonus;
        public float moveSpeedBonus;
        [Tooltip("冷却缩短，0.1 表示冷却 -10%")]
        public float cooldownBonus;
        [Tooltip("选角界面上显示的特点，如「生命 +20%」")]
        public string traitText;

        [Header("解锁（都不填表示一开始就能用）")]
        [Tooltip("累计击杀多少只后解锁，0 表示不靠击杀解锁")]
        public int unlockKills;
        [Tooltip("打败一次骷髅王后解锁")]
        public bool unlockByWin;
    }
}
