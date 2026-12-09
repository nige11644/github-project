using System.Collections.Generic;

namespace CuteSurvivors
{
    /// <summary>
    /// 英雄天赋（第 10 阶段，参考 Ravenswatch）：每升 5 级三选一，改变 Q 技能和 R 大招的打法。
    /// 效果写在 HeroSkills 里（用 Has(id) 判断）。图标用的是 KayKit 模型（见 IconStudio 的图标 id）。
    /// </summary>
    public static class HeroTalents
    {
        public class Talent
        {
            public string id, heroId, name, description, iconId;
        }

        static Talent T(string hero, string id, string name, string description, string icon) =>
            new Talent { heroId = hero, id = id, name = name, description = description, iconId = icon };

        public static readonly Talent[] All =
        {
            // ---------------- 骑士：旋风斩 / 圣盾冲击 ----------------
            T("knight", "k_spin4", "第四圈", "旋风斩多转一圈", "slash"),
            T("knight", "k_wide", "横扫千军", "旋风斩范围 +35%", "item_edge"),
            T("knight", "k_wave", "剑气", "旋风斩每转一圈，向四周甩出 8 道剑气", "power_ring"),
            T("knight", "k_vortex", "漩涡", "旋风斩开始时，把 8 米内的敌人吸到身边", "item_thorns"),
            T("knight", "k_lifesteal", "嗜血旋风", "旋风斩每砍中一个敌人，回复 1 点生命", "item_fang"),
            T("knight", "k_aftershock", "余震", "圣盾冲击落地 0.8 秒后再震一次（60% 伤害）", "small_shield"),
            T("knight", "k_holy", "圣光庇护", "圣盾冲击后的增伤延长到 12 秒，并且 2 秒无敌", "candle"),
            T("knight", "k_cd", "战意", "旋风斩冷却 -30%", "hourglass"),

            // ---------------- 法师：冰霜新星 / 陨石雨 ----------------
            T("mage", "m_shards", "冰锥爆发", "冰霜新星最后一波，向四周射出 12 根冰锥", "magic_missile"),
            T("mage", "m_deepfreeze", "深寒", "冰霜新星的减速更强（80%），持续 5 秒", "lightning"),
            T("mage", "m_wave4", "第四波", "冰霜新星多一波，一直扩到 8 米", "arcane_barrage"),
            T("mage", "m_barrier", "寒冰护体", "放出冰霜新星后 2 秒无敌", "small_shield"),
            T("mage", "m_more", "流星如雨", "陨石雨的陨石从 14 颗增加到 22 颗", "multi_scroll"),
            T("mage", "m_big", "巨陨", "陨石范围 +40%，伤害 +30%", "item_rune"),
            T("mage", "m_embers", "余烬", "陨石落点燃烧 3 秒，持续伤害踩进来的敌人", "item_charm"),
            T("mage", "m_cd", "奥术专注", "冰霜新星冷却 -30%", "hourglass"),

            // ---------------- 游侠：回旋连环 / 千刃回旋 ----------------
            T("ranger", "r_ring", "八方回旋", "回旋连环改成一圈 10 把，朝四面八方扔出", "boomerang"),
            T("ranger", "r_far", "远投", "回旋镖飞行距离 +60%", "item_feather"),
            T("ranger", "r_double", "连跳", "回旋连环会连续后跳两次、扔出两轮", "swift_boots"),
            T("ranger", "r_heavy", "重镖", "回旋连环的回旋镖更大，伤害 +50%", "whetstone"),
            T("ranger", "r_more", "千刃齐飞", "千刃回旋的巨型回旋镖从 4 把增加到 7 把", "item_edge"),
            T("ranger", "r_long", "风暴不息", "千刃回旋持续 8 秒", "candle"),
            T("ranger", "r_wide", "锋刃风暴", "千刃回旋最远转到 9 米", "item_rune"),
            T("ranger", "r_cd", "灵巧", "回旋连环冷却 -30%", "hourglass"),
        };

        public static List<Talent> For(string heroId)
        {
            var list = new List<Talent>();
            foreach (var t in All) if (t.heroId == heroId) list.Add(t);
            return list;
        }

        public static Talent Find(string id)
        {
            foreach (var t in All) if (t.id == id) return t;
            return null;
        }
    }
}
