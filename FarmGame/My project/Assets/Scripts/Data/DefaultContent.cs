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

            var longbow = Weapon("longbow", "长弓", "朝最近的敌人放箭，箭能射穿一排敌人。", WeaponKind.Projectile,
                new Color(0.95f, 0.85f, 0.55f),
                L(14f, 1.1f, 1, 0f, 0f, 22f, 1, ""),
                L(14f, 1.1f, 2, 0f, 0f, 22f, 1, "多射 1 支"),
                L(20f, 1.1f, 2, 0f, 0f, 22f, 2, "伤害 +6，多穿透 1 只"),
                L(20f, 0.95f, 3, 0f, 0f, 24f, 2, "多射 1 支，射得更快"),
                L(28f, 0.85f, 3, 0f, 0f, 26f, 3, "伤害 +8，多穿透 1 只"));

            var knives = Weapon("throwing_knives", "飞刀", "快速连扔飞刀，单发伤害低但出手极快。", WeaponKind.Projectile,
                new Color(0.8f, 0.85f, 0.95f),
                L(6f, 0.45f, 1, 0f, 0f, 22f, 0, ""),
                L(6f, 0.45f, 2, 0f, 0f, 22f, 0, "多扔 1 把"),
                L(9f, 0.45f, 2, 0f, 0f, 24f, 0, "伤害 +3"),
                L(9f, 0.38f, 3, 0f, 0f, 24f, 1, "多扔 1 把，可穿透 1 只"),
                L(13f, 0.32f, 3, 0f, 0f, 26f, 1, "伤害 +4，扔得更快"));

            var quake = Weapon("quake_hammer", "战锤", "抡锤砸地，震伤身边一圈的敌人并把它们掀开。", WeaponKind.Quake,
                new Color(1f, 0.6f, 0.3f),
                L(22f, 1.6f, 1, 3.2f, 0f, 0f, 0, ""),
                L(22f, 1.6f, 1, 3.7f, 0f, 0f, 0, "范围变大"),
                L(30f, 1.6f, 1, 3.7f, 0f, 0f, 0, "伤害 +8"),
                L(30f, 1.3f, 1, 3.9f, 0f, 0f, 0, "砸得更快"),
                L(40f, 1.3f, 2, 4.3f, 0f, 0f, 0, "伤害 +10，范围变大，连砸两下"));

            db.weapons.AddRange(new[] { missile, slash, axes, boomerang, poison, lightning, longbow, knives, quake });
            db.startingWeapon = missile;

            db.passives.AddRange(new[] { ring, boots, magnet, hourglass, shield, scroll, eye, whetstone, clover });

            // ---------- 角色与专属武器（被动全部通用） ----------
            var knight = Character("knight", "骑士", "皮糙肉厚的近战勇者，贴身砍杀。", new Color(0.3f, 0.6f, 1f),
                slash, 0.2f, 0f, 0f, 0f, "生命 +20%");
            var mage = Character("mage", "法师", "远程施法，靠飞弹和落雷清场。", new Color(0.75f, 0.45f, 1f),
                missile, 0f, 0f, 0f, 0.1f, "冷却 -10%");
            var ranger = Character("ranger", "游侠", "百步穿杨的弓手，边跑边射。", new Color(0.35f, 0.85f, 0.45f),
                longbow, 0f, 0f, 0.1f, 0f, "移速 +10%");
            var barbarian = Character("barbarian", "野蛮人", "抡着战锤冲进骷髅堆，越打越凶。", new Color(0.95f, 0.45f, 0.3f),
                quake, 0.3f, 0f, -0.05f, 0f, "生命 +30%，移速 -5%");
            var rogueHero = Character("rogue", "盗贼", "来去无踪的刺客，飞刀加暗杀。", new Color(0.6f, 0.55f, 0.85f),
                knives, -0.1f, 0.15f, 0.05f, 0f, "伤害 +15%，生命 -10%");
            mage.unlockKills = 1000;
            ranger.unlockByWin = true;
            barbarian.unlockKills = 3000;
            rogueHero.unlockByWin = true;
            db.characters.AddRange(new[] { knight, mage, ranger, barbarian, rogueHero });

            slash.exclusiveTo.Add(knight);
            axes.exclusiveTo.Add(knight);
            missile.exclusiveTo.Add(mage);
            lightning.exclusiveTo.Add(mage);
            longbow.exclusiveTo.Add(ranger);
            poison.exclusiveTo.Add(ranger);
            quake.exclusiveTo.Add(barbarian);
            knives.exclusiveTo.Add(rogueHero);
            // 回旋镖不再是谁的专属，所有英雄都可能升级到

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
                2.1f, PrimitiveType.Sphere, new Vector3(3.6f, 3.6f, 3.6f), new Color(0.35f, 0.2f, 0.45f));
            // 体型放大（模型在 KayKit 设置里放到 4.4 倍，换双手巨剑、染黑紫色），亡灵召唤叫出小兵
            // 第二批：同样是 KayKit 四种骷髅骨架，换上没用过的武器和盾牌，配新的行为
            var archer = MakeEnemy("skeleton_archer", "骷髅弩手", EnemyBehavior.Ranged, 10f, 2f, 5f, 3,
                0.45f, PrimitiveType.Capsule, new Vector3(0.7f, 0.5f, 0.7f), new Color(0.8f, 0.7f, 0.4f));
            archer.preferredDistance = 10f;
            archer.shootInterval = 2.2f;
            archer.projectileDamage = 7f;
            archer.projectileSpeed = 12f;

            var guard = MakeEnemy("skeleton_guard", "骷髅盾卫", EnemyBehavior.Chaser, 90f, 1.05f, 10f, 8,
                0.75f, PrimitiveType.Cube, new Vector3(1.3f, 1.3f, 1.3f), new Color(0.45f, 0.5f, 0.6f));
            guard.knockbackResistance = 0.85f;
            guard.tint = new Color(0.75f, 0.85f, 1f);

            var charger = MakeEnemy("skeleton_charger", "骷髅狂战士", EnemyBehavior.Charger, 22f, 2.2f, 9f, 4,
                0.55f, PrimitiveType.Sphere, new Vector3(1.1f, 1.1f, 1.1f), new Color(0.85f, 0.3f, 0.25f));
            charger.dashInterval = 4.5f;
            charger.dashDuration = 0.45f;
            charger.dashSpeedMultiplier = 4.5f;
            charger.tint = new Color(1f, 0.75f, 0.7f);

            var bomber = MakeEnemy("skeleton_bomber", "自爆骷髅", EnemyBehavior.Exploder, 8f, 3.3f, 8f, 2,
                0.4f, PrimitiveType.Sphere, new Vector3(0.8f, 0.8f, 0.8f), new Color(1f, 0.5f, 0.2f));
            bomber.tint = new Color(1f, 0.6f, 0.45f);

            var necromancer = MakeEnemy("skeleton_necromancer", "骷髅召唤师", EnemyBehavior.Summoner, 35f, 1.6f, 6f, 10,
                0.55f, PrimitiveType.Cylinder, new Vector3(0.9f, 0.7f, 0.9f), new Color(0.5f, 0.3f, 0.8f));
            necromancer.preferredDistance = 9f;
            necromancer.shootInterval = 7f;
            necromancer.summon = minion;
            necromancer.summonCount = 4;
            necromancer.tint = new Color(0.8f, 0.65f, 1f);

            // ---------- 第三批：Quaternius 怪物（CC0），和骷髅轮流登场，每个阶段面孔不一样 ----------
            // 没跑「设置 KayKit 模型和动画」时没有模型，会先用几何体代替
            var slime = MakeEnemy("monster_slime", "史莱姆", EnemyBehavior.Chaser, 7f, 2.2f, 4f, 1,
                0.45f, PrimitiveType.Sphere, new Vector3(0.9f, 0.7f, 0.9f), new Color(0.45f, 0.85f, 0.35f));
            var mushnub = MakeEnemy("monster_mushnub", "蘑菇仔", EnemyBehavior.Chaser, 5f, 3.2f, 3f, 1,
                0.38f, PrimitiveType.Capsule, new Vector3(0.6f, 0.4f, 0.6f), new Color(0.55f, 0.75f, 0.95f));
            var spiky = MakeEnemy("monster_spiky", "毒刺史莱姆", EnemyBehavior.Chaser, 18f, 1.8f, 7f, 3,
                0.5f, PrimitiveType.Sphere, new Vector3(1f, 0.8f, 1f), new Color(0.3f, 0.6f, 0.3f));
            var witch = MakeEnemy("monster_witch", "巫师团子", EnemyBehavior.Ranged, 14f, 1.9f, 5f, 4,
                0.45f, PrimitiveType.Cylinder, new Vector3(0.8f, 0.5f, 0.8f), new Color(0.5f, 0.35f, 0.75f));
            witch.preferredDistance = 8f;
            witch.shootInterval = 2.6f;
            witch.projectileDamage = 6f;
            witch.projectileSpeed = 8f;
            var ghost = MakeEnemy("monster_ghost", "幽灵", EnemyBehavior.Chaser, 12f, 3f, 6f, 2,
                0.45f, PrimitiveType.Capsule, new Vector3(0.8f, 0.6f, 0.8f), new Color(0.85f, 0.9f, 1f));
            var ghostSkull = MakeEnemy("monster_ghost_skull", "骷髅幽灵", EnemyBehavior.Exploder, 10f, 3.4f, 9f, 2,
                0.45f, PrimitiveType.Sphere, new Vector3(0.8f, 0.8f, 0.8f), new Color(0.9f, 0.85f, 0.75f));
            var imp = MakeEnemy("monster_imp", "小恶魔", EnemyBehavior.Charger, 20f, 2.6f, 8f, 4,
                0.5f, PrimitiveType.Sphere, new Vector3(0.9f, 0.9f, 0.9f), new Color(0.6f, 0.3f, 0.7f));
            imp.dashInterval = 4f;
            imp.dashDuration = 0.4f;
            imp.dashSpeedMultiplier = 4.5f;
            var orc = MakeEnemy("monster_orc_skull", "骷髅兽人", EnemyBehavior.Chaser, 80f, 1.3f, 11f, 8,
                0.75f, PrimitiveType.Cube, new Vector3(1.3f, 1.3f, 1.3f), new Color(0.45f, 0.6f, 0.35f));
            orc.knockbackResistance = 0.7f;
            var demon = MakeEnemy("monster_blue_demon", "蓝恶魔", EnemyBehavior.Chaser, 130f, 1.5f, 14f, 12,
                0.85f, PrimitiveType.Cube, new Vector3(1.5f, 1.5f, 1.5f), new Color(0.85f, 0.2f, 0.2f));
            demon.knockbackResistance = 0.8f;
            var mushKing = MakeEnemy("monster_mushroom_king", "蘑菇王", EnemyBehavior.Summoner, 60f, 1.4f, 8f, 14,
                0.85f, PrimitiveType.Cylinder, new Vector3(1.4f, 1f, 1.4f), new Color(0.55f, 0.7f, 0.95f));
            mushKing.preferredDistance = 8f;
            mushKing.shootInterval = 6f;
            mushKing.summon = mushnub;
            mushKing.summonCount = 5;
            // 三个 Boss：第 4 分钟恶魔领主、第 7 分钟暗影巨龙（中期，掉宝箱），第 10 分钟骷髅王（最终，通关）
            var demonLord = MakeEnemy("boss_demon_lord", "恶魔领主", EnemyBehavior.Boss, 1200f, 1.6f, 16f, 150,
                2f, PrimitiveType.Sphere, new Vector3(3.6f, 3.6f, 3.6f), new Color(0.7f, 0.2f, 0.2f));
            demonLord.tint = new Color(0.75f, 0.4f, 0.4f);
            demonLord.summon = imp;
            demonLord.summonCount = 4;
            var shadowDragon = MakeEnemy("boss_shadow_dragon", "暗影巨龙", EnemyBehavior.Boss, 2000f, 1.9f, 18f, 250,
                2.2f, PrimitiveType.Sphere, new Vector3(4f, 4f, 4f), new Color(0.4f, 0.3f, 0.55f));
            shadowDragon.tint = new Color(0.55f, 0.45f, 0.75f);
            shadowDragon.summon = ghost;
            shadowDragon.summonCount = 5;
            boss.finalBoss = true;
            boss.tint = new Color(0.6f, 0.5f, 0.78f);

            var dragon = MakeEnemy("monster_dragon", "幼龙", EnemyBehavior.Charger, 60f, 2.2f, 12f, 20,
                0.9f, PrimitiveType.Sphere, new Vector3(1.6f, 1.6f, 1.6f), new Color(0.95f, 0.55f, 0.2f));
            dragon.dashInterval = 3.5f;
            dragon.dashDuration = 0.5f;
            dragon.dashSpeedMultiplier = 4f;

            db.enemies.AddRange(new[] { minion, rogue, warrior, skeletonMage, archer, guard, charger, bomber, necromancer, boss,
                                        slime, mushnub, spiky, witch, ghost, ghostSkull, imp, orc, demon, mushKing, dragon,
                                        demonLord, shadowDragon });

            // ---------- 刷怪时间表（一局 10 分钟） ----------
            var waves = ScriptableObject.CreateInstance<WaveTable>();
            waves.name = "WaveTable";
            // 0~2 分：史莱姆、蘑菇仔（软萌开场）→ 2~4 分：骷髅大军登场 → 4~6 分：幽灵、巫师、小恶魔
            // → 6~8 分：骷髅兽人、蘑菇王、盾卫 → 8~10 分：红恶魔压阵、全员混战 → 10 分以后：Boss 战
            waves.entries = new[]
            {
                Entry(0f, 1f, slime, 0.8f),       // 开局放慢，先熟悉操作
                Entry(1f, 3f, slime, 1.4f),
                Entry(3f, 10f, slime, 0.7f),
                Entry(0.5f, 3f, mushnub, 0.5f),
                Entry(3f, 6f, mushnub, 0.9f),
                Entry(2f, 5f, minion, 1.2f),
                Entry(5f, 8f, minion, 2f),
                Entry(8f, 10f, minion, 2.5f),
                Entry(10f, 999f, minion, 1.5f),   // Boss 战期间的杂兵
                Entry(2f, 5f, rogue, 0.4f),
                Entry(5f, 10f, rogue, 1f),
                Entry(2.5f, 10f, spiky, 0.35f),
                Entry(1.5f, 10f, bomber, 0.2f),
                Entry(5f, 10f, bomber, 0.35f),
                Entry(2.5f, 10f, archer, 0.25f),
                Entry(3.5f, 10f, ghost, 0.5f),
                Entry(4.5f, 10f, ghostSkull, 0.25f),
                Entry(4f, 10f, witch, 0.3f),
                Entry(5f, 10f, imp, 0.3f),
                Entry(3.5f, 10f, charger, 0.15f),
                Entry(6f, 10f, warrior, 0.6f),
                Entry(6f, 10f, orc, 0.3f),
                Entry(5.5f, 10f, guard, 0.15f),
                Entry(7.5f, 10f, demon, 0.2f),
                Entry(7f, 10f, skeletonMage, 0.35f),
                Entry(6.5f, 10f, necromancer, 0.06f),
                Entry(5f, 10f, mushKing, 0.05f),
                Entry(10f, 999f, archer, 0.4f),
                Entry(10f, 999f, bomber, 0.6f),
                Entry(10f, 999f, ghost, 0.6f),
            };
            waves.events = new[]
            {
                MakeEvent(2f, WaveEventKind.Ring, slime, 30),
                MakeEvent(3f, WaveEventKind.Swarm, bomber, 15),
                MakeEvent(4f, WaveEventKind.Ring, minion, 30),
                MakeEvent(5f, WaveEventKind.Swarm, ghost, 30),
                MakeEvent(6f, WaveEventKind.Swarm, rogue, 25),
                MakeEvent(7f, WaveEventKind.Ring, guard, 10),
                MakeEvent(8f, WaveEventKind.Ring, orc, 12),
                MakeEvent(8.5f, WaveEventKind.Ring, archer, 16),
                MakeEvent(9f, WaveEventKind.Swarm, imp, 20),
            };
            waves.eliteEnemy = dragon; // 每隔几分钟一只金色幼龙，掉宝箱
            waves.midBosses = new[]
            {
                new MidBoss { minute = 4f, enemy = demonLord },
                new MidBoss { minute = 7f, enemy = shadowDragon },
            };
            boss.summon = minion;
            boss.summonCount = 5;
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
