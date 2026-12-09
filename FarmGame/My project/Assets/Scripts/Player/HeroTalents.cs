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

            // ---------------- 游侠：后跳齐射 / 箭雨 ----------------
            T("ranger", "r_multi", "多重射击", "后跳齐射从 7 支箭增加到 11 支，扇面更宽", "fw_arrow"),
            T("ranger", "r_pierce", "穿甲箭", "后跳齐射的箭多穿透 3 只敌人", "fw_spear"),
            T("ranger", "r_far", "远射", "后跳齐射的箭飞行距离 +60%，伤害 +25%", "fw_bow"),
            T("ranger", "r_double", "连跳", "后跳齐射会连续后跳两次、射出两轮", "swift_boots"),
            T("ranger", "r_rain_long", "暴雨", "箭雨持续 7 秒", "candle"),
            T("ranger", "r_rain_wide", "漫天箭雨", "箭雨范围 +50%", "item_feather"),
            T("ranger", "r_rain_follow", "随身箭雨", "箭雨跟着你移动", "hawk_eye"),
            T("ranger", "r_cd", "灵巧", "后跳齐射冷却 -30%", "hourglass"),

            // ---------------- 野蛮人：跳砸 / 狂暴 ----------------
            T("barbarian", "b_far", "飞跃", "跳砸跳得更远（8 米）", "swift_boots"),
            T("barbarian", "b_wide", "地裂", "跳砸范围 +40%", "fw_hammer"),
            T("barbarian", "b_double", "二连砸", "跳砸落地 0.5 秒后再砸一次（70% 伤害）", "fw_hammer_b"),
            T("barbarian", "b_takeoff", "起跳震波", "起跳时也震一下脚下的敌人", "small_shield"),
            T("barbarian", "b_rage_long", "怒火不熄", "狂暴持续 12 秒", "candle"),
            T("barbarian", "b_rage_heal", "嗜血", "狂暴期间每击杀一个敌人回复 3 点生命", "item_fang"),
            T("barbarian", "b_rage_guard", "无畏", "进入狂暴时 3 秒无敌，并把身边的敌人震开", "fw_shield"),
            T("barbarian", "b_cd", "战吼", "跳砸冷却 -30%", "hourglass"),

            // ---------------- 盗贼：烟雾弹 / 影袭 ----------------
            T("rogue", "g_big", "浓烟", "烟雾弹范围 +50%", "item_rune"),
            T("rogue", "g_long", "毒雾", "烟雾弹的毒雾持续 4 秒", "poison_pool"),
            T("rogue", "g_vanish", "隐匿", "烟雾弹的无敌时间延长到 3 秒", "skull"),
            T("rogue", "g_knives", "刀雨", "烟雾弹炸开时向四周扔出 10 把飞刀", "fw_dagger"),
            T("rogue", "g_more", "连环影袭", "影袭的连斩次数从 8 次增加到 14 次", "fw_sword_b"),
            T("rogue", "g_deadly", "致命", "影袭伤害 +50%", "whetstone"),
            T("rogue", "g_drain", "吸取", "影袭每斩回复 2 点生命", "item_charm"),
            T("rogue", "g_cd", "迅捷", "烟雾弹冷却 -30%", "hourglass"),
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
