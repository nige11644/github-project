using System.Collections.Generic;

namespace CuteSurvivors
{
    /// <summary>局外强化影响的属性。</summary>
    public enum MetaStat { Health, Damage, MoveSpeed, PickupRadius, Gold }

    /// <summary>一项局外强化：用金币永久提升，每局开始时生效。</summary>
    public class MetaUpgrade
    {
        public string id;
        public string displayName;
        public MetaStat stat;
        /// <summary>每级加多少（0.1 = +10%）。</summary>
        public float valuePerLevel;
        public int maxLevel = 5;
        public int baseCost = 100;

        /// <summary>从 level 级升到下一级要多少金币。</summary>
        public int CostForNext(int level) => baseCost * (level + 1);

        public string Describe(int level) => $"{StatName} +{valuePerLevel * level * 100f:0}%";

        public string StatName
        {
            get
            {
                switch (stat)
                {
                    case MetaStat.Health: return "生命";
                    case MetaStat.Damage: return "伤害";
                    case MetaStat.MoveSpeed: return "移速";
                    case MetaStat.PickupRadius: return "拾取范围";
                    default: return "金币获取";
                }
            }
        }
    }

    /// <summary>第一版的 5 项局外强化（对应开发文档 4.6）。</summary>
    public static class MetaUpgrades
    {
        public static readonly List<MetaUpgrade> All = new List<MetaUpgrade>
        {
            new MetaUpgrade { id = "meta_health", displayName = "强健体魄", stat = MetaStat.Health, valuePerLevel = 0.10f },
            new MetaUpgrade { id = "meta_damage", displayName = "锋利武器", stat = MetaStat.Damage, valuePerLevel = 0.05f },
            new MetaUpgrade { id = "meta_speed", displayName = "轻快步伐", stat = MetaStat.MoveSpeed, valuePerLevel = 0.04f },
            new MetaUpgrade { id = "meta_pickup", displayName = "吸引力", stat = MetaStat.PickupRadius, valuePerLevel = 0.15f },
            new MetaUpgrade { id = "meta_gold", displayName = "贪婪", stat = MetaStat.Gold, valuePerLevel = 0.10f },
        };

        /// <summary>某个属性的强化总加成（按存档里的等级算）。</summary>
        public static float Bonus(MetaStat stat)
        {
            var save = SaveManager.Instance;
            if (save == null) return 0f;
            float total = 0f;
            foreach (var m in All)
                if (m.stat == stat) total += m.valuePerLevel * save.GetMetaLevel(m.id);
            return total;
        }
    }
}
