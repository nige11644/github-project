using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 第一版的默认武器和被动数值（对应开发文档第 4 节）。
    /// 想在 Inspector 里改数值：菜单「CuteSurvivors → 导出默认数据」生成 .asset 文件，
    /// 再把 Assets/Data/ContentDatabase 拖到 GameBootstrap 的 Content 栏。
    /// </summary>
    public static class DefaultContent
    {
        public static ContentDatabase Create()
        {
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            db.name = "ContentDatabase";

            var missile = Weapon("magic_missile", "魔法飞弹", "自动射向最近的敌人。", WeaponKind.Projectile,
                new Color(0.45f, 0.85f, 1f),
                //  伤害  冷却  数量 范围 持续 速度 穿透
                L(10f, 1.0f, 1, 0f, 0f, 14f, 0, ""),
                L(10f, 1.0f, 2, 0f, 0f, 14f, 0, "多发射 1 颗"),
                L(15f, 1.0f, 2, 0f, 0f, 14f, 0, "伤害 +5"),
                L(15f, 1.0f, 3, 0f, 0f, 14f, 0, "多发射 1 颗"),
                L(20f, 1.0f, 3, 0f, 0f, 14f, 1, "伤害 +5，可穿透 1 只"));

            var slash = Weapon("slash", "挥砍", "向前方扇形挥砍，打中范围内所有敌人。", WeaponKind.Slash,
                new Color(1f, 0.95f, 0.8f),
                L(15f, 1.2f, 1, 2.5f, 0f, 0f, 0, ""),
                L(15f, 1.2f, 1, 3.0f, 0f, 0f, 0, "范围变大"),
                L(15f, 1.2f, 2, 3.0f, 0f, 0f, 0, "前后都砍"),
                L(22f, 1.2f, 2, 3.0f, 0f, 0f, 0, "伤害 +7"),
                L(30f, 1.0f, 2, 3.5f, 0f, 0f, 0, "伤害 +8，范围变大，挥得更快"));

            var axes = Weapon("orbit_axes", "旋转飞斧", "飞斧绕着身体转，碰到敌人就砍。", WeaponKind.Orbit,
                new Color(0.75f, 0.75f, 0.8f),
                L(8f, 3f, 2, 2.2f, 3f, 0f, 0, ""),
                L(8f, 3f, 3, 2.2f, 3f, 0f, 0, "多 1 把飞斧"),
                L(11f, 3f, 3, 2.4f, 4f, 0f, 0, "伤害 +3，转得更久"),
                L(11f, 3f, 4, 2.4f, 4f, 0f, 0, "多 1 把飞斧"),
                L(15f, 2.5f, 5, 2.6f, 4f, 0f, 0, "伤害 +4，多 1 把飞斧"));

            var boomerang = Weapon("boomerang", "回旋镖", "飞出去再飞回来，一路穿透。", WeaponKind.Boomerang,
                new Color(1f, 0.7f, 0.3f),
                L(12f, 1.5f, 1, 7f, 0f, 11f, 0, ""),
                L(12f, 1.5f, 2, 7f, 0f, 11f, 0, "多扔 1 个"),
                L(16f, 1.5f, 2, 7f, 0f, 11f, 0, "伤害 +4"),
                L(16f, 1.5f, 2, 9f, 0f, 13f, 0, "飞得更远更快"),
                L(20f, 1.3f, 3, 9f, 0f, 13f, 0, "伤害 +4，多扔 1 个"));

            var poison = Weapon("poison_pool", "毒池", "在脚下留下一片毒池，持续伤害踩进来的敌人。", WeaponKind.Area,
                new Color(0.55f, 0.9f, 0.35f),
                L(5f, 4f, 1, 2.0f, 3f, 0f, 0, ""),
                L(5f, 4f, 1, 2.5f, 3f, 0f, 0, "范围变大"),
                L(8f, 4f, 1, 2.5f, 3f, 0f, 0, "每秒伤害 +3"),
                L(8f, 3.5f, 1, 2.5f, 4f, 0f, 0, "持续更久"),
                L(12f, 3.5f, 2, 3.0f, 4f, 0f, 0, "每秒伤害 +4，范围变大，多放 1 个"));

            var lightning = Weapon("lightning", "落雷", "随机劈中附近的敌人。", WeaponKind.Strike,
                new Color(1f, 0.95f, 0.35f),
                L(20f, 2.5f, 1, 14f, 0f, 0f, 0, ""),
                L(20f, 2.5f, 2, 14f, 0f, 0f, 0, "多劈 1 道"),
                L(30f, 2.5f, 2, 14f, 0f, 0f, 0, "伤害 +10"),
                L(30f, 2.2f, 3, 14f, 0f, 0f, 0, "多劈 1 道"),
                L(40f, 1.8f, 3, 14f, 0f, 0f, 0, "伤害 +10，劈得更快"));

            db.weapons.AddRange(new[] { missile, slash, axes, boomerang, poison, lightning });
            db.startingWeapon = missile;

            db.passives.Add(Passive("power_ring", "力量戒指", "伤害 +10%", StatType.Damage, 0.10f, 5, new Color(1f, 0.4f, 0.35f)));
            db.passives.Add(Passive("swift_boots", "疾风靴", "移速 +8%", StatType.MoveSpeed, 0.08f, 5, new Color(0.5f, 0.9f, 1f)));
            db.passives.Add(Passive("magnet", "磁石", "拾取范围 +25%", StatType.PickupRadius, 0.25f, 5, new Color(0.7f, 0.5f, 1f)));
            db.passives.Add(Passive("hourglass", "沙漏", "冷却 -8%", StatType.Cooldown, 0.08f, 5, new Color(1f, 0.85f, 0.4f)));
            db.passives.Add(Passive("small_shield", "小盾牌", "每次受伤 -1", StatType.Armor, 1f, 5, new Color(0.6f, 0.65f, 0.75f)));
            db.passives.Add(Passive("multi_scroll", "多重卷轴", "投射物 +1", StatType.Amount, 1f, 2, new Color(0.95f, 0.9f, 0.75f)));

            return db;
        }

        static WeaponData Weapon(string id, string name, string description, WeaponKind kind, Color color,
                                 params WeaponLevel[] levels)
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.name = id;
            w.id = id;
            w.displayName = name;
            w.description = description;
            w.kind = kind;
            w.color = color;
            w.levels = levels;
            return w;
        }

        static WeaponLevel L(float damage, float cooldown, int amount, float area, float duration, float speed,
                             int pierce, string text)
        {
            return new WeaponLevel
            {
                damage = damage,
                cooldown = cooldown,
                amount = amount,
                area = area,
                duration = duration,
                speed = speed,
                pierce = pierce,
                upgradeText = text,
            };
        }

        static PassiveData Passive(string id, string name, string description, StatType stat, float value,
                                   int maxLevel, Color color)
        {
            var p = ScriptableObject.CreateInstance<PassiveData>();
            p.name = id;
            p.id = id;
            p.displayName = name;
            p.description = description;
            p.stat = stat;
            p.valuePerLevel = value;
            p.maxLevel = maxLevel;
            p.color = color;
            return p;
        }
    }
}
