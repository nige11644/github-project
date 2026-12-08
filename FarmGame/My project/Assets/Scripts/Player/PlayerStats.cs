using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 汇总主角的属性加成：角色自带加成 + 被动道具（阶段 5 再加上局外强化）。
    /// 武器、移动、拾取都从这里读倍率。
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Tooltip("不带任何加成时的拾取半径（米）")]
        public float basePickupRadius = 2f;
        [Tooltip("冷却最多能减到原来的多少")]
        public float minCooldownMultiplier = 0.4f;

        readonly Dictionary<PassiveData, int> passiveLevels = new Dictionary<PassiveData, int>();
        readonly List<PassiveData> passiveOrder = new List<PassiveData>();
        readonly float[] totals = new float[System.Enum.GetValues(typeof(StatType)).Length];
        readonly float[] characterBonus = new float[System.Enum.GetValues(typeof(StatType)).Length];

        /// <summary>当前角色，选角后设置。</summary>
        public CharacterData Character { get; private set; }

        readonly float[] metaBonus = new float[System.Enum.GetValues(typeof(StatType)).Length];

        /// <summary>局外强化的加成（每局开始时设置）。</summary>
        public void SetMeta(float damage, float moveSpeed, float pickupRadius)
        {
            for (int i = 0; i < metaBonus.Length; i++) metaBonus[i] = 0f;
            metaBonus[(int)StatType.Damage] = damage;
            metaBonus[(int)StatType.MoveSpeed] = moveSpeed;
            metaBonus[(int)StatType.PickupRadius] = pickupRadius;
        }

        public void SetCharacter(CharacterData character)
        {
            Character = character;
            for (int i = 0; i < characterBonus.Length; i++) characterBonus[i] = 0f;
            if (character == null) return;
            characterBonus[(int)StatType.Damage] = character.damageBonus;
            characterBonus[(int)StatType.MoveSpeed] = character.moveSpeedBonus;
            characterBonus[(int)StatType.Cooldown] = character.cooldownBonus;
        }

        /// <summary>技能带来的临时伤害加成（如骑士大招后 +50%）。</summary>
        public float TempDamageBonus { get; set; }

        public float DamageMultiplier => 1f + Total(StatType.Damage) + TempDamageBonus;
        public float MoveSpeedMultiplier => 1f + Total(StatType.MoveSpeed);
        public float PickupRadius => basePickupRadius * (1f + Total(StatType.PickupRadius));
        public float CooldownMultiplier => Mathf.Max(minCooldownMultiplier, 1f - Total(StatType.Cooldown));
        public float Armor => Total(StatType.Armor);
        public int ExtraAmount => Mathf.RoundToInt(Total(StatType.Amount));

        /// <summary>已拥有的被动，按获得顺序。</summary>
        public IReadOnlyList<PassiveData> Passives => passiveOrder;

        public int GetLevel(PassiveData passive) =>
            passive != null && passiveLevels.TryGetValue(passive, out int level) ? level : 0;

        public void AddPassiveLevel(PassiveData passive)
        {
            if (passive == null) return;
            int level = GetLevel(passive);
            if (level >= passive.maxLevel) return;
            if (level == 0) passiveOrder.Add(passive);
            passiveLevels[passive] = level + 1;
            Recalculate();
        }

        public void ResetAll()
        {
            passiveLevels.Clear();
            passiveOrder.Clear();
            Recalculate();
        }

        float Total(StatType stat) => totals[(int)stat] + characterBonus[(int)stat] + metaBonus[(int)stat];

        void Recalculate()
        {
            for (int i = 0; i < totals.Length; i++) totals[i] = 0f;
            foreach (var pair in passiveLevels)
                totals[(int)pair.Key.stat] += pair.Key.valuePerLevel * pair.Value;
        }
    }
}
