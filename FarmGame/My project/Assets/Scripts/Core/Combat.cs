using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 暴击：暴击率可以超过 100%（学自 Megabonk 的「超暴」）。
    /// 例如暴击率 160%：必定暴击 1 次，另有 60% 几率再暴击一次；每一层都再乘一次暴击倍率。
    /// 层数决定伤害数字的颜色：0 白、1 黄、2 橙、3+ 红。
    /// </summary>
    public static class Crit
    {
        public static float Roll(float amount, out int tier)
        {
            tier = 0;
            var stats = PlayerStats.Current;
            if (stats == null) return amount;

            float chance = Mathf.Max(0f, stats.CritChance);
            tier = Mathf.FloorToInt(chance);
            if (Random.value < chance - tier) tier++;
            tier = Mathf.Min(tier, 5);
            if (tier > 0) amount *= Mathf.Pow(Mathf.Max(1f, stats.CritMultiplier), tier);
            return amount;
        }
    }

    /// <summary>这一局每个伤害来源（武器、技能、道具）一共打了多少伤害，结算界面显示。</summary>
    public static class DamageStats
    {
        public struct Entry
        {
            public string source;
            public float damage;
        }

        static readonly Dictionary<string, float> totals = new Dictionary<string, float>();
        static bool hooked;

        public static float Total { get; private set; }

        public static void Record(string source, float damage)
        {
            if (!hooked)
            {
                hooked = true;
                GameManager.Restarted += Clear;
            }
            if (string.IsNullOrEmpty(source)) source = "其他";
            totals.TryGetValue(source, out float current);
            totals[source] = current + damage;
            Total += damage;
        }

        public static void Clear()
        {
            totals.Clear();
            Total = 0f;
        }

        /// <summary>按伤害从高到低排好的前 count 项。</summary>
        public static List<Entry> Top(int count)
        {
            var list = new List<Entry>();
            foreach (var pair in totals) list.Add(new Entry { source = pair.Key, damage = pair.Value });
            list.Sort((a, b) => b.damage.CompareTo(a.damage));
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        /// <summary>大数字缩写：1234 → 1.2K，2500000 → 2.5M。</summary>
        public static string Format(float value)
        {
            if (value >= 1e9f) return (value / 1e9f).ToString(value >= 1e10f ? "0" : "0.#") + "B";
            if (value >= 1e6f) return (value / 1e6f).ToString(value >= 1e7f ? "0" : "0.#") + "M";
            if (value >= 1e4f) return (value / 1e3f).ToString(value >= 1e5f ? "0" : "0.#") + "K";
            return Mathf.RoundToInt(value).ToString();
        }
    }
}
