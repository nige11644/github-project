using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 第一版的默认武器、被动、敌人和刷怪表（对应开发文档第 4 节）。
    /// 想在 Inspector 里改数值：菜单「CuteSurvivors → 导出默认数据」生成 .asset 文件，
    /// 再把 Assets/Data/ContentDatabase 拖到 GameBootstrap 的 Content 栏。
    /// </summary>
    public static class DefaultContent
    {
        public static ContentDatabase Create()
        {
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            db.name = "ContentDatabase";

            // ---------- 被动 ----------
            var ring = Passive("power_ring", "力量戒指", "伤害 +10%", StatType.Damage, 0.10f, 5, new Color(1f, 0.4f, 0.35f));
            var boots = Passive("swift_boots", "疾风靴", "移速 +8%", StatType.MoveSpeed, 0.08f, 5, new Color(0.5f, 0.9f, 1f));
            var magnet = Passive("magnet", "磁石", "拾取范围 +25%", StatType.PickupRadius, 0.25f, 5, new Color(0.7f, 0.5f, 1f));
            var hourglass = Passive("hourglass", "沙漏", "冷却 -8%", StatType.Cooldown, 0.08f, 5, new Color(1f, 0.85f, 0.4f));
            var shield = Passive("small_shield", "小盾牌", "每次受伤 -1", StatType.Armor, 1f, 5, new Color(0.6f, 0.65f, 0.75f));
            var scroll = Passive("multi_scroll", "多重卷轴", "投射物 +1", StatType.Amount, 1f, 2, new Color(0.95f, 0.9f, 0.75f));
            var eye = Passive("hawk_eye", "鹰眼", "暴击率 +8%", StatType.CritChance, 0.08f, 5, new Color(1f, 0.95f, 0.45f));
            var whetstone = Passive("whetstone", "磨刀石", "暴击伤害 +30%", StatType.CritDamage, 0.3f, 5, new Color(1f, 0.55f, 0.3f));
            var clover = Passive("clover", "四叶草", "幸运 +20%（更容易出稀有升级）", StatType.Luck, 0.2f, 5, new Color(0.45f, 0.95f, 0.5f));

            // ---------- 武器 ----------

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

            db.passives.AddRange(new[] { ring, boots, magnet, hourglass, shield, scroll, eye, whetstone, clover });

            // ---------- 角色与专属武器（被动全部通用） ----------
            var knight = Character("knight", "骑士", "皮糙肉厚的近战勇者，贴身砍杀。", new Color(0.3f, 0.6f, 1f),
                slash, 0.2f, 0f, 0f, 0f, "生命 +20%");
            var mage = Character("mage", "法师", "远程施法，靠飞弹和落雷清场。", new Color(0.75f, 0.45f, 1f),
                missile, 0f, 0f, 0f, 0.1f, "冷却 -10%");
            var ranger = Character("ranger", "游侠", "灵活的游击手，边跑边打。", new Color(0.35f, 0.85f, 0.45f),
                boomerang, 0f, 0f, 0.1f, 0f, "移速 +10%");
            mage.unlockKills = 1000;
            ranger.unlockByWin = true;
            db.characters.AddRange(new[] { knight, mage, ranger });

            slash.exclusiveTo.Add(knight);
            axes.exclusiveTo.Add(knight);
            missile.exclusiveTo.Add(mage);
            lightning.exclusiveTo.Add(mage);
            boomerang.exclusiveTo.Add(ranger);
            poison.exclusiveTo.Add(ranger);

            // ---------- 进化 ----------
            var arcane = Weapon("arcane_barrage", "奥术弹幕", "魔法飞弹的进化：几乎不停的连发，还能穿透。", WeaponKind.Projectile,
                new Color(0.75f, 0.55f, 1f),
                L(20f, 0.3f, 3, 0f, 0f, 18f, 2, "进化"));
            var storm = Weapon("guardian_storm", "守护风暴", "旋转飞斧的进化：飞斧永不停转，数量更多。", WeaponKind.Orbit,
                new Color(0.55f, 0.95f, 1f),
                L(18f, 0.1f, 6, 2.8f, 9999f, 0f, 0, "进化"));
            arcane.exclusiveTo.Add(mage);
            storm.exclusiveTo.Add(knight);
            missile.evolveWith = hourglass;
            missile.evolvesInto = arcane;
            axes.evolveWith = shield;
            axes.evolvesInto = storm;
            db.evolutions.AddRange(new[] { arcane, storm });

            // ---------- 敌人（全部是 KayKit 骷髅，原型先用几何体代替） ----------
            var minion = MakeEnemy("skeleton_minion", "骷髅小兵", EnemyBehavior.Chaser, 10f, 2f, 5f, 1,
                0.5f, PrimitiveType.Sphere, new Vector3(1f, 1f, 1f), new Color(0.9f, 0.35f, 0.35f));
            var rogue = MakeEnemy("skeleton_rogue", "骷髅盗贼", EnemyBehavior.Chaser, 6f, 3.5f, 4f, 1,
                0.4f, PrimitiveType.Capsule, new Vector3(0.7f, 0.45f, 0.7f), new Color(1f, 0.6f, 0.25f));
            var warrior = MakeEnemy("skeleton_warrior", "骷髅战士", EnemyBehavior.Chaser, 40f, 1.2f, 8f, 5,
                0.65f, PrimitiveType.Cube, new Vector3(1.2f, 1.2f, 1.2f), new Color(0.6f, 0.25f, 0.2f));
            var skeletonMage = MakeEnemy("skeleton_mage", "骷髅法师", EnemyBehavior.Ranged, 12f, 1.8f, 6f, 5,
                0.5f, PrimitiveType.Cylinder, new Vector3(0.8f, 0.6f, 0.8f), new Color(0.65f, 0.35f, 0.9f));
            var boss = MakeEnemy("skeleton_king", "骷髅王", EnemyBehavior.Boss, 3000f, 1.5f, 20f, 0,
                1.3f, PrimitiveType.Sphere, new Vector3(2.6f, 2.6f, 2.6f), new Color(0.35f, 0.2f, 0.45f));
            db.enemies.AddRange(new[] { minion, rogue, warrior, skeletonMage, boss });

            // ---------- 刷怪时间表（一局 10 分钟） ----------
            var waves = ScriptableObject.CreateInstance<WaveTable>();
            waves.name = "WaveTable";
            waves.entries = new[]
            {
                Entry(0f, 1f, minion, 0.6f),     // 开局放慢，先熟悉操作
                Entry(1f, 2f, minion, 1.0f),
                Entry(2f, 5f, minion, 1.6f),
                Entry(5f, 8f, minion, 3f),
                Entry(8f, 10f, minion, 4f),
                Entry(10f, 999f, minion, 2f),   // Boss 战期间的杂兵
                Entry(2f, 5f, rogue, 0.4f),
                Entry(5f, 10f, rogue, 1.5f),
                Entry(3f, 6f, warrior, 0.3f),
                Entry(6f, 10f, warrior, 1f),
                Entry(7f, 10f, skeletonMage, 0.5f),
            };
            waves.events = new[]
            {
                MakeEvent(4f, WaveEventKind.Ring, minion, 30),
                MakeEvent(6f, WaveEventKind.Swarm, rogue, 25),
                MakeEvent(8f, WaveEventKind.Ring, warrior, 20),
                MakeEvent(9f, WaveEventKind.Swarm, rogue, 35),
            };
            waves.eliteEnemy = warrior;
            waves.boss = boss;
            db.waves = waves;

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

        static CharacterData Character(string id, string name, string description, Color color, WeaponData start,
                                       float health, float damage, float moveSpeed, float cooldown, string trait)
        {
            var c = ScriptableObject.CreateInstance<CharacterData>();
            c.name = id;
            c.id = id;
            c.displayName = name;
            c.description = description;
            c.color = color;
            c.startingWeapon = start;
            c.healthBonus = health;
            c.damageBonus = damage;
            c.moveSpeedBonus = moveSpeed;
            c.cooldownBonus = cooldown;
            c.traitText = trait;
            return c;
        }

        static EnemyData MakeEnemy(string id, string name, EnemyBehavior behavior, float health, float speed, float damage,
                               int experience, float radius, PrimitiveType shape, Vector3 size, Color color)
        {
            var e = ScriptableObject.CreateInstance<EnemyData>();
            e.name = id;
            e.id = id;
            e.displayName = name;
            e.behavior = behavior;
            e.health = health;
            e.moveSpeed = speed;
            e.contactDamage = damage;
            e.experience = experience;
            e.radius = radius;
            e.shape = shape;
            e.size = size;
            e.color = color;
            return e;
        }

        static WaveEntry Entry(float start, float end, EnemyData enemy, float perSecond) =>
            new WaveEntry { startMinute = start, endMinute = end, enemy = enemy, spawnsPerSecond = perSecond };

        static WaveEvent MakeEvent(float minute, WaveEventKind kind, EnemyData enemy, int count) =>
            new WaveEvent { minute = minute, kind = kind, enemy = enemy, count = count };
    }
}
