using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>武器的攻击方式，决定用哪个脚本来实现。</summary>
    public enum WeaponKind
    {
        Projectile, // 射向最近敌人的飞弹
        Slash,      // 前方扇形挥砍
        Orbit,      // 绕身旋转
        Boomerang,  // 飞出去再飞回来
        Area,       // 脚下留一片持续伤害区域
        Strike,     // 随机劈中附近敌人
        Quake,      // 抡锤砸地，震伤身边一圈
    }

    /// <summary>
    /// 一把武器的数据：名字、攻击方式和 1–5 级的数值。
    /// 用菜单「CuteSurvivors → 导出默认数据」可以生成可编辑的 .asset 文件。
    /// </summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Weapon", fileName = "Weapon")]
    public class WeaponData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public WeaponKind kind;
        [Tooltip("原型阶段用来区分武器的颜色")]
        public Color color = Color.white;
        [Tooltip("第 1 级到最高级的数值，数组长度就是最高等级")]
        public WeaponLevel[] levels = Array.Empty<WeaponLevel>();

        [Tooltip("只有这些角色能在三选一里抽到；留空表示所有角色通用")]
        public List<CharacterData> exclusiveTo = new List<CharacterData>();

        public bool IsExclusive => exclusiveTo != null && exclusiveTo.Count > 0;

        /// <summary>这个角色能不能抽到这把武器。</summary>
        public bool AvailableTo(CharacterData character) =>
            !IsExclusive || (character != null && exclusiveTo.Contains(character));

        [Header("进化（满级 + 持有对应被动时，开宝箱进化）")]
        public PassiveData evolveWith;
        public WeaponData evolvesInto;

        public int MaxLevel => levels != null ? levels.Length : 0;

        public WeaponLevel GetLevel(int level)
        {
            if (MaxLevel == 0) return new WeaponLevel();
            return levels[Mathf.Clamp(level, 1, MaxLevel) - 1];
        }
    }

    /// <summary>武器某一级的数值。不同武器对字段的用法见各字段说明。</summary>
    [Serializable]
    public class WeaponLevel
    {
        [Tooltip("伤害；毒池是每秒伤害")]
        public float damage = 10f;
        [Tooltip("冷却秒数；飞斧是两轮之间的间隔")]
        public float cooldown = 1f;
        [Tooltip("数量：飞弹数、飞斧数、回旋镖数、雷数、毒池数；挥砍 ≥2 表示前后都砍")]
        public int amount = 1;
        [Tooltip("范围：挥砍半径、飞斧绕圈半径、回旋镖飞行距离、毒池半径")]
        public float area = 1f;
        [Tooltip("持续时间：飞斧旋转多久、毒池存在多久")]
        public float duration = 1f;
        [Tooltip("飞行速度：飞弹、回旋镖")]
        public float speed = 10f;
        [Tooltip("穿透：飞弹能多穿几只")]
        public int pierce = 0;
        [Tooltip("升到这一级时三选一卡片上显示的说明")]
        public string upgradeText = "";
    }
}
