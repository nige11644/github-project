using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors → 设置 KayKit 模型和动画」：
    /// 1. 设置动画文件的导入方式（通用骨骼、哪些动作循环）；
    /// 2. 生成勇者和骷髅的动画控制器；
    /// 3. 给角色挂上武器，存成预制体，并统一成同一比例；
    /// 4. 生成 Assets/Resources/ModelLibrary.asset，游戏运行时据此换上 KayKit 模型和地牢场景。
    /// 素材要先放在 Assets/Art/KayKit 下（Adventurers、Skeletons、Animations、Dungeon 四个文件夹）。
    /// 可以重复执行，每次都会重新生成。
    /// </summary>
    public static class KayKitSetup
    {
        const string Art = "Assets/Art/KayKit";
        const string Generated = "Assets/Art/Generated";
        const string LibraryPath = "Assets/Resources/ModelLibrary.asset";

        /// <summary>勇者统一成多高（米），其他模型按同一比例缩放。</summary>
        const float HeroHeight = 1.8f;

        static readonly string[] LoopingClips =
        {
            "Idle_A", "Idle_B", "Walking_A", "Walking_B", "Walking_C", "Running_A", "Running_B",
            "Skeletons_Idle", "Skeletons_Walking", "Melee_2H_Idle", "Melee_Unarmed_Idle", "Ranged_Bow_Idle",
            "Ranged_Bow_Aiming_Idle", "Cheering", "Melee_Blocking", "Ranged_Magic_Spellcasting",
            "Sneaking", "Running_HoldingBow",
            "Ranged_Magic_Spellcasting_Long",
        };

        [MenuItem("CuteSurvivors/设置 KayKit 模型和动画")]
        static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("请先停止运行",
                    "运行中重新生成动画控制器，会让场景里的角色丢失动画、站着不动。\n请先点停止按钮，再运行这个菜单。", "好的");
                return;
            }
            if (!AssetDatabase.IsValidFolder(Art))
            {
                EditorUtility.DisplayDialog("没找到素材", $"请先把 KayKit 素材放到 {Art} 下。", "好的");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("KayKit 设置", "设置导入方式…", 0.1f);
                EnsureFolder("Assets/Art", "Generated");
                EnsureFolder("Assets", "Resources");
                ConfigureImports();

                EditorUtility.DisplayProgressBar("KayKit 设置", "读取动画…", 0.3f);
                Dictionary<string, AnimationClip> clips = LoadClips($"{Art}/Animations");
                var missing = new List<string>();

                EditorUtility.DisplayProgressBar("KayKit 设置", "生成动画控制器…", 0.45f);
                AnimatorController hero = BuildHeroController(clips, missing);
                AnimatorController skeleton = BuildSkeletonController(clips, missing);

                EditorUtility.DisplayProgressBar("KayKit 设置", "生成角色预制体…", 0.6f);
                // 先量勇者原始身高，算出统一比例。
                float worldScale = HeroHeight / Mathf.Max(0.01f, MeasureHeight($"{Art}/Adventurers/Mage.fbx"));

                var library = LoadOrCreateLibrary();
                library.worldScale = worldScale;
                library.heroController = hero;
                // 选角色卡上的展示动作：骑士举盾、法师施法、游侠欢呼
                library.knightShowcase = Clip(clips, missing, "Melee_Blocking", "Melee_2H_Idle");
                library.mageShowcase = Clip(clips, missing, "Ranged_Magic_Spellcasting", "Ranged_Magic_Spellcasting_Long");
                library.rangerShowcase = Clip(clips, missing, "Cheering", "Melee_Unarmed_Idle");
                library.barbarianShowcase = Clip(clips, missing, "Melee_2H_Idle", "Melee_Unarmed_Idle");
                library.rogueShowcase = Clip(clips, missing, "Sneaking", "Melee_Unarmed_Idle");
                // 选角色卡上的轮播动作：待机 + 招牌动作（第一个是鼠标悬停时做的）
                library.showcaseSets.Clear();
                void Showcase(string id, string idle, params string[] actions)
                {
                    var list = new List<AnimationClip>();
                    foreach (string a in actions)
                    {
                        var clip = Clip(clips, missing, a);
                        if (clip != null) list.Add(clip);
                    }
                    library.showcaseSets.Add(new ModelLibrary.ShowcaseSet
                    {
                        heroId = id, idle = Clip(clips, missing, idle, "Idle_A"), actions = list.ToArray(),
                    });
                }
                Showcase("knight", "Idle_B", "Melee_1H_Attack_Jump_Chop", "Melee_1H_Attack_Slice_Horizontal", "Melee_Block_Attack", "Cheering");
                Showcase("mage", "Idle_B", "Ranged_Magic_Summon", "Ranged_Magic_Shoot", "Ranged_Magic_Raise", "Waving");
                Showcase("ranger", "Ranged_Bow_Idle", "Ranged_Bow_Release", "Dodge_Backward", "Ranged_Bow_Release_Up", "Cheering");
                Showcase("barbarian", "Melee_2H_Idle", "Melee_2H_Attack_Spin", "Melee_2H_Attack_Chop", "Melee_2H_Attack_Slice", "Cheering");
                Showcase("rogue", "Melee_Unarmed_Idle", "Melee_Dualwield_Attack_Slice", "Melee_Dualwield_Attack_Stab", "Throw", "Dodge_Right");
                // 游侠拿弓：游戏里的待机和跑步换成拿弓的版本
                library.rangerIdle = Clip(clips, missing, "Ranged_Bow_Idle", "Ranged_Bow_Aiming_Idle");
                library.rangerRun = Clip(clips, missing, "Running_HoldingBow", "Running_A");
                library.skeletonController = skeleton;
                library.characters.Clear();

                AddCharacter(library, "hero_knight", "Adventurers/Knight.fbx", hero, worldScale, 1f,
                             "Adventurers/Accessories/sword_1handed.fbx", "Adventurers/Accessories/shield_round.fbx");
                AddCharacter(library, "hero_mage", "Adventurers/Mage.fbx", hero, worldScale, 1f,
                             "Adventurers/Accessories/staff.fbx", null);
                // 游侠：左手拿弓（Attach 里会把弓绕长轴翻半圈，弓弦朝向身体）
                AddCharacter(library, "hero_ranger", "Adventurers/Ranger.fbx", hero, worldScale, 1f,
                             null, "Adventurers/Accessories/bow_withString.fbx");
                // 新英雄：野蛮人双手战锤（奇幻武器包），盗贼双持匕首
                AddCharacter(library, "hero_barbarian", "Adventurers/Barbarian.fbx", hero, worldScale, 1.05f,
                             AssetDatabase.IsValidFolder($"{Art}/FantasyWeapons") ? "FantasyWeapons/hammer_A.fbx" : "Adventurers/Accessories/axe_2handed.fbx", null);
                AddCharacter(library, "hero_rogue", "Adventurers/Rogue_Hooded.fbx", hero, worldScale, 0.95f,
                             "Adventurers/Accessories/dagger.fbx", "Adventurers/Accessories/dagger.fbx");

                AddCharacter(library, "skeleton_minion", "Skeletons/Skeleton_Minion.fbx", skeleton, worldScale, 0.9f,
                             "Skeletons/Accessories/Skeleton_Blade.fbx", null);
                AddCharacter(library, "skeleton_rogue", "Skeletons/Skeleton_Rogue.fbx", skeleton, worldScale, 0.85f,
                             "Skeletons/Accessories/Skeleton_Blade.fbx", "Skeletons/Accessories/Skeleton_Blade.fbx");
                AddCharacter(library, "skeleton_warrior", "Skeletons/Skeleton_Warrior.fbx", skeleton, worldScale, 1.1f,
                             "Skeletons/Accessories/Skeleton_Axe.fbx", "Skeletons/Accessories/Skeleton_Shield_Small_A.fbx");
                AddCharacter(library, "skeleton_mage", "Skeletons/Skeleton_Mage.fbx", skeleton, worldScale, 0.95f,
                             "Skeletons/Accessories/Skeleton_Staff.fbx", null);
                // 第二批兵种：同样四种骨架，换上没用过的武器（弩、大盾、斧头、烟雾弹、法书）
                AddCharacter(library, "skeleton_archer", "Skeletons/Skeleton_Rogue.fbx", skeleton, worldScale, 0.9f,
                             "Skeletons/Accessories/Skeleton_Crossbow.fbx", null);
                AddCharacter(library, "skeleton_guard", "Skeletons/Skeleton_Warrior.fbx", skeleton, worldScale, 1.25f,
                             "Skeletons/Accessories/Skeleton_Blade.fbx", "Skeletons/Accessories/Skeleton_Shield_Large_A.fbx");
                AddCharacter(library, "skeleton_charger", "Skeletons/Skeleton_Minion.fbx", skeleton, worldScale, 1.05f,
                             "Skeletons/Accessories/Skeleton_Axe.fbx", "Skeletons/Accessories/Skeleton_Shield_Small_B.fbx");
                AddCharacter(library, "skeleton_bomber", "Skeletons/Skeleton_Minion.fbx", skeleton, worldScale, 0.8f,
                             "Adventurers/Accessories/smokebomb.fbx", "Adventurers/Accessories/smokebomb.fbx");
                AddCharacter(library, "skeleton_necromancer", "Skeletons/Skeleton_Mage.fbx", skeleton, worldScale, 1.1f,
                             "Skeletons/Accessories/Skeleton_Staff.fbx", "Adventurers/Accessories/spellbook_open.fbx");
                // 骷髅王：放大到 4.4 倍、双手巨剑（颜色在 EnemyData.tint 里染成黑紫色）
                AddCharacter(library, "skeleton_king", "Skeletons/Skeleton_Warrior.fbx", skeleton, worldScale, 4.4f,
                             "Adventurers/Accessories/sword_2handed_color.fbx", null);
                // Quaternius 怪物包（史莱姆、幽灵、恶魔、龙……），没放进项目就自动跳过
                MonsterSetup.AddAll(library);

                EditorUtility.DisplayProgressBar("KayKit 设置", "整理地牢模型…", 0.85f);
                library.floorTiles = LoadModels("Dungeon", "floor_tile_large");
                library.dungeonParts = LoadModels("Dungeon",
                    "floor_tile_large", "floor_dirt_large", "floor_dirt_large_rocky", "floor_tile_large_rocks", "floor_tile_big_grate",
                    "wall_cracked", "wall_arched", "wall_window_closed",
                    "pillar", "pillar_decorated", "column", "rubble_large", "rubble_half",
                    "candle", "candle_lit", "candle_thin_lit", "candle_triple", "candle_melted",
                    "torch_lit", "barrel_large", "barrel_small", "barrel_small_stack", "crates_stacked", "box_stacked",
                    "box_small", "keg_decorated",
                    "table_long_decorated_A", "table_long_tablecloth_decorated_A", "chair", "stool",
                    "trunk_large_A", "coin_stack_large", "coin_stack_medium", "coin_stack_small", "coin", "sword_shield_broken",
                    "barrier", "barrier_column", "barrier_half",
                    "bottle_A_brown", "bottle_B_green", "bottle_C_brown", "plate_small",
                    // 第二批：残墙、旗子、家具、仓储、军械、地刺
                    "wall_half", "wall_broken", "floor_tile_big_spikes",
                    "banner_patternA_red", "banner_patternB_blue", "banner_thin_red", "banner_triple_red", "banner_shield_red",
                    "table_medium_broken", "shelf_small_candles", "shelves", "shelf_large",
                    "box_large", "box_small_decorated", "barrel_large_decorated", "trunk_medium_A", "trunk_small_B",
                    "sword_shield", "sword_shield_gold", "keg", "bottle_A_labeled_green", "plate_stack");
                library.wall = LoadModel("Dungeon/wall");
                // 墓地（KayKit Halloween Bits）：有就用墓地场景，没有就继续用地牢
                library.graveyardParts = AssetDatabase.IsValidFolder($"{Art}/Halloween")
                    ? LoadModels("Halloween",
                        "floor_dirt", "floor_dirt_small", "floor_dirt_grave", "path_A", "path_B", "path_C", "path_D",
                        "fence", "fence_broken", "fence_gate", "fence_pillar", "fence_pillar_broken", "fence_seperate", "fence_seperate_broken",
                        "arch", "arch_gate", "crypt", "shrine", "shrine_candles", "pillar", "plaque", "plaque_candles",
                        "grave_A", "grave_A_destroyed", "grave_B", "gravemarker_A", "gravemarker_B", "gravestone",
                        "coffin", "coffin_decorated", "bench", "bench_decorated",
                        "lantern_standing", "lantern_hanging", "post", "post_lantern", "post_skull",
                        "candle", "candle_melted", "candle_thin", "candle_triple", "skull", "skull_candle",
                        "bone_A", "bone_B", "bone_C", "ribcage",
                        "pumpkin_orange", "pumpkin_orange_jackolantern", "pumpkin_orange_small",
                        "pumpkin_yellow", "pumpkin_yellow_jackolantern", "pumpkin_yellow_small",
                        "tree_dead_large", "tree_dead_large_decorated", "tree_dead_medium", "tree_dead_small",
                        "tree_pine_orange_large", "tree_pine_orange_medium", "tree_pine_orange_small",
                        "tree_pine_yellow_large", "tree_pine_yellow_medium", "tree_pine_yellow_small")
                    : new List<GameObject>();
                // 森林包（KayKit Forest Nature）：枯树、石头、灌木，大地图外圈用
                if (AssetDatabase.IsValidFolder($"{Art}/Forest"))
                    library.graveyardParts.AddRange(LoadModels("Forest",
                        "Tree_Bare_1_A_Color1", "Tree_Bare_1_B_Color1", "Tree_Bare_1_C_Color1",
                        "Tree_Bare_2_A_Color1", "Tree_Bare_2_B_Color1", "Tree_Bare_2_C_Color1",
                        "Rock_1_A_Color1", "Rock_1_D_Color1", "Rock_1_H_Color1", "Rock_2_A_Color1", "Rock_2_C_Color1",
                        "Rock_3_A_Color1", "Rock_3_E_Color1", "Rock_3_K_Color1",
                        "Bush_1_A_Color1", "Bush_2_B_Color1", "Bush_4_C_Color1"));
                // 地图地点用的中世纪零件（KayKit Medieval Hexagon：市集摊位、帐篷、货箱……），和墓地零件放在一起查找
                if (AssetDatabase.IsValidFolder($"{Art}/Medieval"))
                    library.graveyardParts.AddRange(LoadModels("Medieval",
                        "building_market_green", "building_market_red", "tent", "crate_open", "crate_A_big", "crate_long_A",
                        "sack", "barrel", "wheelbarrow", "weaponrack", "flag_green"));
                library.props = LoadModels("Dungeon",
                    "barrel_large", "barrel_small", "barrel_small_stack", "box_large", "box_small", "box_stacked",
                    "crates_stacked", "keg", "pillar", "column", "rubble_large", "rubble_half", "torch_lit",
                    "table_small", "stool", "candle_triple", "sword_shield_broken", "trunk_small_A");
                library.chest = LoadModel("Dungeon/chest_gold") ?? LoadModel("Dungeon/chest");
                library.food = LoadModel("Dungeon/plate_food_A");
                // 经验掉落：南瓜头——小的黄南瓜灯，中、大是橙南瓜灯（按大小区分）
                library.gemSmall = LoadModel("Halloween/pumpkin_yellow_jackolantern") ?? LoadModel("Halloween/pumpkin_orange_small");
                library.gemMedium = LoadModel("Halloween/pumpkin_orange_jackolantern") ?? LoadModel("Halloween/pumpkin_orange");
                library.gemLarge = LoadModel("Halloween/pumpkin_orange_jackolantern") ?? LoadModel("Halloween/pumpkin_orange");
                library.axe = LoadModel("Adventurers/Accessories/axe_1handed");
                library.icons = BuildIcons();

                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssets();
                Selection.activeObject = library;

                string report = $"已生成 {library.characters.Count} 个角色预制体和模型库。\n统一比例：{worldScale:0.###}";
                if (missing.Count > 0) report += "\n\n这些动画没找到（不影响运行）：\n" + string.Join("、", missing.Distinct());
                EditorUtility.DisplayDialog("KayKit 设置完成", report + "\n\n现在点 ▶ 就能看到新模型。", "好的");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ---------------- 导入设置 ----------------

        static void ConfigureImports()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Art }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;

                bool changed = false;
                bool isAnimationFile = path.Contains("/Animations/");
                bool isCharacter = path.Contains("/Adventurers/") && !path.Contains("/Accessories/")
                                || path.Contains("/Skeletons/") && !path.Contains("/Accessories/");

                if ((isAnimationFile || isCharacter) && importer.animationType != ModelImporterAnimationType.Generic)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }

                // 地牢模型运行时要合并网格（StaticBatching），需要开启读写。
                if ((path.Contains("/Dungeon/") || path.Contains("/Halloween/") || path.Contains("/Forest/")) && !importer.isReadable)
                {
                    importer.isReadable = true;
                    changed = true;
                }

                if (isAnimationFile)
                {
                    ModelImporterClipAnimation[] clips = importer.clipAnimations;
                    if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
                    foreach (var clip in clips)
                    {
                        bool loop = LoopingClips.Contains(clip.name);
                        if (clip.loopTime != loop)
                        {
                            clip.loopTime = loop;
                            changed = true;
                        }
                    }
                    importer.clipAnimations = clips;
                }

                if (changed) importer.SaveAndReimport();
            }
        }

        static Dictionary<string, AnimationClip> LoadClips(string folder)
        {
            var result = new Dictionary<string, AnimationClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && !result.ContainsKey(clip.name))
                        result[clip.name] = clip;
                }
            }
            return result;
        }

        // ---------------- 动画控制器 ----------------

        /// <summary>勇者：待机 / 跑（Speed 参数切换），受击（Hit），倒下（Die）。</summary>
        static AnimatorController BuildHeroController(Dictionary<string, AnimationClip> clips, List<string> missing)
        {
            var controller = NewController($"{Generated}/Hero.controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            // 动作整体快慢倍率（PlayerVisual.actionSpeed 实时设置，可在 Inspector 里边玩边调）
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = ActionSpeed,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            var sm = controller.layers[0].stateMachine;

            var idle = AddState(sm, "Idle", Clip(clips, missing, "Idle_A"));
            var run = AddState(sm, "Run", Clip(clips, missing, "Running_A"));
            var hit = AddState(sm, "Hit", Clip(clips, missing, "Hit_A"));
            var die = AddState(sm, "Die", Clip(clips, missing, "Death_A"));
            sm.defaultState = idle;

            Link(idle, run, 0.1f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            Link(run, idle, 0.1f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            var toHit = sm.AddAnyStateTransition(hit);
            toHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            toHit.duration = 0.05f;
            toHit.canTransitionToSelf = false;
            var hitBack = hit.AddTransition(idle);
            hitBack.hasExitTime = true;
            hitBack.exitTime = 0.7f;
            hitBack.duration = 0.1f;

            var toDie = sm.AddAnyStateTransition(die);
            toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDie.duration = 0.1f;
            toDie.canTransitionToSelf = false;

            // 技能动作：全身动作，放在基础层，播完回待机（再由 Speed 切回跑步）。
            AddSkill(controller, sm, idle, "Dash", Clip(clips, missing, "Dodge_Forward", "Running_A"), 2.8f, 0.1f);
            AddSkill(controller, sm, idle, "Backstep", Clip(clips, missing, "Dodge_Backward", "Dodge_Forward"), 2.6f, 0.1f);
            AddSkill(controller, sm, idle, "Spin", Clip(clips, missing, "Melee_2H_Attack_Spinning", "Melee_2H_Attack_Spin"), 2f, 0.15f);
            AddSkill(controller, sm, idle, "Leap", Clip(clips, missing, "Melee_1H_Attack_Jump_Chop", "Melee_2H_Attack_Chop"), 1.8f, 0.2f);
            AddSkill(controller, sm, idle, "Nova", Clip(clips, missing, "Ranged_Magic_Raise", "Ranged_Magic_Shoot"), 2f, 0.25f);
            AddSkill(controller, sm, idle, "Summon", Clip(clips, missing, "Ranged_Magic_Summon", "Ranged_Magic_Spellcasting"), 1.6f, 0.2f);
            AddSkill(controller, sm, idle, "ShootUp", Clip(clips, missing, "Ranged_Bow_Release_Up", "Ranged_Bow_Draw_Up"), 1.8f, 0.3f);

            AddAttackLayer(controller, clips, missing);
            return controller;
        }

        /// <summary>
        /// 攻击层：只控制上半身（脊椎以上），这样边跑边砍腿不会停。
        /// 每种动作一个触发器：Slash 挥砍、Shoot 施法射击、Raise 举手召雷、Throw 投掷。
        /// </summary>
        static void AddAttackLayer(AnimatorController controller, Dictionary<string, AnimationClip> clips, List<string> missing)
        {
            // 平时权重 0，出手时由 PlayerVisual 拉到 1 再淡出
            var (sm, empty) = NewAttackLayer(controller, $"{Art}/Adventurers/Mage.fbx", "HeroUpperBody", 0f);

            AddAttack(controller, sm, empty, "Slash", Clip(clips, missing, "Melee_1H_Attack_Slice_Horizontal", "Melee_1H_Attack_Chop"), 2.4f, 0.3f, true);
            AddAttack(controller, sm, empty, "Shoot", Clip(clips, missing, "Ranged_Magic_Shoot", "Ranged_Magic_Spellcasting"), 2.2f, 0.3f, true);
            AddAttack(controller, sm, empty, "Raise", Clip(clips, missing, "Ranged_Magic_Raise", "Ranged_Magic_Shoot"), 2.2f, 0.3f, true);
            AddAttack(controller, sm, empty, "Throw", Clip(clips, missing, "Throw", "Melee_1H_Attack_Chop"), 2.2f, 0.3f, true);
        }

        /// <summary>建一个只管上半身的攻击层，返回它的状态机和「空」状态。</summary>
        static (AnimatorStateMachine, AnimatorState) NewAttackLayer(AnimatorController controller, string modelPath,
                                                                   string maskName, float weight)
        {
            var sm = new AnimatorStateMachine { name = "Attack", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "Attack",
                defaultWeight = weight,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = BuildUpperBodyMask(modelPath, maskName),
                stateMachine = sm,
            });

            var empty = sm.AddState("Empty"); // 没有动作 = 不覆盖下层
            empty.writeDefaultValues = false;  // 否则空状态会把上半身写回 T 字姿势
            sm.defaultState = empty;
            return (sm, empty);
        }

        const string ActionSpeed = "ActionSpeed";

        /// <param name="offset">从动作的哪里开始播（0~1）。跳过开头的蓄力，按键瞬间就是出手，不会「慢半拍」。</param>
        static void AddSkill(AnimatorController controller, AnimatorStateMachine sm, AnimatorState idle,
                             string trigger, AnimationClip clip, float speed, float offset)
        {
            controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            var state = sm.AddState(trigger);
            state.motion = clip;
            state.speed = speed;
            state.speedParameterActive = true;
            state.speedParameter = ActionSpeed;

            var to = sm.AddAnyStateTransition(state);
            to.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            to.duration = 0f;          // 瞬间切过去，不做过渡
            to.offset = offset;
            to.canTransitionToSelf = true;

            var back = state.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.75f;
            back.duration = 0.1f;
        }

        static void AddAttack(AnimatorController controller, AnimatorStateMachine sm, AnimatorState empty,
                              string trigger, AnimationClip clip, float speed, float offset, bool useActionSpeed)
        {
            controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            var state = sm.AddState(trigger);
            state.motion = clip;
            state.speed = speed;
            state.writeDefaultValues = false;
            if (useActionSpeed)
            {
                state.speedParameterActive = true;
                state.speedParameter = ActionSpeed;
            }

            var to = sm.AddAnyStateTransition(state);
            to.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            to.duration = offset > 0f ? 0f : 0.05f;
            to.offset = offset;
            to.canTransitionToSelf = true;

            var back = state.AddTransition(empty);
            back.hasExitTime = true;
            back.exitTime = 0.8f;
            back.duration = 0.12f;
        }

        /// <summary>
        /// 在模型骨骼里找到脊椎（spine），把脊椎及以下的子骨骼（胸、手臂、头）标为受攻击层控制，其余（髋、腿）不受。
        /// 找不到脊椎就返回 null，攻击动作会覆盖全身。
        /// </summary>
        static AvatarMask BuildUpperBodyMask(string modelPath, string maskName)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return null;

            Transform spine = model.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.ToLowerInvariant().Contains("spine"));
            if (spine == null)
            {
                Debug.LogWarning("[KayKit 设置] 没找到脊椎骨骼，攻击动作将覆盖全身。");
                return null;
            }

            string path = $"{Generated}/{maskName}.mask";
            var all = model.GetComponentsInChildren<Transform>(true);
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            bool isNew = mask == null;
            if (isNew) mask = new AvatarMask();
            mask.transformCount = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(all[i], model.transform));
                mask.SetTransformActive(i, all[i] == spine || all[i].IsChildOf(spine));
            }
            if (isNew) AssetDatabase.CreateAsset(mask, path);
            else EditorUtility.SetDirty(mask);
            return mask;
        }

        /// <summary>骷髅：默认走路；Cast 施法（骷髅法师射击）；Dash 冲锋（Boss）。</summary>
        static AnimatorController BuildSkeletonController(Dictionary<string, AnimationClip> clips, List<string> missing)
        {
            var controller = NewController($"{Generated}/Skeleton.controller");
            controller.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dash", AnimatorControllerParameterType.Bool);
            var sm = controller.layers[0].stateMachine;

            var walk = AddState(sm, "Walk", Clip(clips, missing, "Skeletons_Walking", "Walking_A"));
            var cast = AddState(sm, "Cast", Clip(clips, missing, "Ranged_Magic_Shoot", "Ranged_Magic_Spellcasting"));
            var dash = AddState(sm, "Dash", Clip(clips, missing, "Running_A"));
            AddState(sm, "Idle", Clip(clips, missing, "Skeletons_Idle", "Idle_A"));
            sm.defaultState = walk;

            // 从地里爬出来：生成时直接 Play 这个状态，播完自动转走路
            var spawn = AddState(sm, "Spawn", Clip(clips, missing, "Skeletons_Spawn_Ground", "Skeletons_Awaken_Standing"));
            spawn.speed = 1.8f;
            var spawnDone = spawn.AddTransition(walk);
            spawnDone.hasExitTime = true;
            spawnDone.exitTime = 0.9f;
            spawnDone.duration = 0.12f;

            Link(walk, cast, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, "Cast");
            var castBack = cast.AddTransition(walk);
            castBack.hasExitTime = true;
            castBack.exitTime = 0.85f;
            castBack.duration = 0.1f;

            Link(walk, dash, 0.1f).AddCondition(AnimatorConditionMode.If, 0f, "Dash");
            Link(dash, walk, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Dash");

            // 攻击层：贴近主角时挥一下（普通骷髅单手砍，骷髅王双手重劈），腿照样走。
            var (attackSm, empty) = NewAttackLayer(controller, $"{Art}/Skeletons/Skeleton_Minion.fbx", "SkeletonUpperBody", 1f);
            AddAttack(controller, attackSm, empty, "Attack", Clip(clips, missing, "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Diagonal"), 1.3f, 0f, false);
            AddAttack(controller, attackSm, empty, "Smash", Clip(clips, missing, "Melee_2H_Attack_Chop", "Melee_1H_Attack_Chop"), 1.1f, 0f, false);

            return controller;
        }

        /// <summary>
        /// 已有控制器就清空重建内容，不删文件：删掉再新建会让已加载的预制体还指着旧对象，运行时角色就没有动画。
        /// </summary>
        static AnimatorController NewController(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPath(path);

            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
                if (sub != null && sub != controller) Object.DestroyImmediate(sub, true);
            controller.layers = new AnimatorControllerLayer[0];
            controller.parameters = new AnimatorControllerParameter[0];
            controller.AddLayer("Base Layer");
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion)
        {
            var state = sm.AddState(name);
            state.motion = motion;
            return state;
        }

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
        }

        static AnimationClip Clip(Dictionary<string, AnimationClip> clips, List<string> missing, params string[] names)
        {
            foreach (string name in names)
                if (clips.TryGetValue(name, out var clip)) return clip;
            missing.Add(names[0]);
            return null;
        }

        // ---------------- 角色预制体 ----------------

        /// <summary>基于通用控制器做一个替换了某个动作的版本（其余状态、参数完全一样）。</summary>
        static AnimatorOverrideController BuildOverride(string path, AnimatorController baseController,
                                                        Dictionary<string, AnimationClip> clips, string from, params string[] to)
        {
            if (baseController == null || !clips.TryGetValue(from, out var original)) return null;
            AnimationClip replacement = null;
            foreach (var name in to)
                if (clips.TryGetValue(name, out replacement)) break;
            if (replacement == null)
            {
                Debug.LogWarning($"[KayKit 设置] 没找到动作 {string.Join(" / ", to)}，{path} 不生成");
                return null;
            }

            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(overrides, path);
            }
            else overrides.runtimeAnimatorController = baseController;
            overrides[original] = replacement;
            EditorUtility.SetDirty(overrides);
            return overrides;
        }

        static void AddCharacter(ModelLibrary library, string id, string modelPath, AnimatorController controller,
                                 float worldScale, float relativeScale, string rightHand, string leftHand,
                                 RuntimeAnimatorController ownController = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{modelPath}");
            if (model == null)
            {
                Debug.LogWarning($"[KayKit 设置] 没找到 {Art}/{modelPath}，跳过 {id}");
                return;
            }

            var root = new GameObject(id);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(root.transform, false);

            Attach(instance.transform, "handslot.r", rightHand);
            Attach(instance.transform, "handslot.l", leftHand);

            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = ownController != null ? ownController : controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            string path = $"{Generated}/{id}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            library.characters.Add(new ModelLibrary.Entry
            {
                id = id,
                prefab = prefab,
                scale = worldScale * relativeScale,
                yaw = 0f,
                controller = ownController,
            });
        }

        static void Attach(Transform character, string slotName, string itemPath)
        {
            if (string.IsNullOrEmpty(itemPath)) return;
            Transform slot = FindDeep(character, slotName);
            var item = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{itemPath}");
            if (slot == null || item == null)
            {
                Debug.LogWarning($"[KayKit 设置] 挂武器失败：{slotName} / {itemPath}");
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(item);
            instance.transform.SetParent(slot, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // 弓：KayKit 的弓直接挂上去是弓弦朝外、弓背朝向身体（拿反了）。
            // 用「预览游侠拿弓」截图对比过 4 种朝向：绕「第二根轴」转半圈（方案 C）才是弓弦朝身体、弓背朝前。
            // （原来绕最长轴转半圈的写法和不转看起来一样，等于没改。）
            if (itemPath.ToLowerInvariant().Contains("bow"))
            {
                Vector3 longAxis = LongestAxis(instance.transform);
                Vector3 second = longAxis == Vector3.right ? Vector3.up : Vector3.right;
                instance.transform.localRotation = Quaternion.AngleAxis(180f, second);
            }
        }

        /// <summary>物体网格在它自己局部坐标里最长的那根轴。</summary>
        internal static Vector3 LongestAxis(Transform root)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Bounds b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = toRoot.MultiplyPoint3x4(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            Vector3 size = bounds.size;
            if (size.x >= size.y && size.x >= size.z) return Vector3.right;
            return size.y >= size.z ? Vector3.up : Vector3.forward;
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        static float MeasureHeight(string modelPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return HeroHeight;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var renderers = instance.GetComponentsInChildren<Renderer>();
            float height = HeroHeight;
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                height = bounds.size.y;
            }
            Object.DestroyImmediate(instance);
            return height;
        }

        // ---------------- 其他 ----------------

        static ModelLibrary LoadOrCreateLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(LibraryPath);
            if (library != null) return library;
            library = ScriptableObject.CreateInstance<ModelLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            return library;
        }

        /// <summary>每个升级/道具用哪个 KayKit 模型当图标（回旋镖是代码生成的，不在这里）。</summary>
        static readonly string[,] IconModels =
        {
            // 武器
            { "magic_missile", "Adventurers/Accessories/wand" },
            { "slash", "Adventurers/Accessories/sword_1handed" },
            { "orbit_axes", "Adventurers/Accessories/axe_1handed" },
            { "poison_pool", "Dungeon/bottle_A_green" },
            { "lightning", "Adventurers/Accessories/staff" },
            { "arcane_barrage", "Adventurers/Accessories/spellbook_open" },
            { "guardian_storm", "Adventurers/Accessories/axe_2handed" },
            // 被动
            { "power_ring", "Dungeon/sword_shield_gold" },
            { "swift_boots", "Dungeon/bottle_B_green" },
            { "magnet", "Dungeon/keyring" },
            { "hourglass", "Halloween/candle_melted" },
            { "small_shield", "Adventurers/Accessories/shield_round" },
            { "multi_scroll", "Adventurers/Accessories/spellbook_closed" },
            { "hawk_eye", "Adventurers/Accessories/crossbow_1handed" },
            { "whetstone", "Adventurers/Accessories/dagger" },
            { "clover", "Dungeon/coin_stack_small" },
            { "heal", "Dungeon/plate_food_A" },
            // 道具
            { "item_fang", "Halloween/bone_A" },
            { "item_rune", "Adventurers/Accessories/smokebomb" },
            { "item_charm", "Halloween/skull_candle" },
            { "item_edge", "Adventurers/Accessories/sword_2handed" },
            { "item_gloves", "Adventurers/Accessories/mug_full" },
            { "item_feather", "Adventurers/Accessories/arrow_bow" },
            { "item_clover", "Halloween/pumpkin_yellow_small" },
            { "item_lodestone", "Dungeon/key" },
            { "item_thorns", "Adventurers/Accessories/shield_spikes" },
            { "item_pouch", "Dungeon/coin_stack_medium" },
            // 奇幻武器包（新武器、飞行物、天赋图标）
            { "fw_bow", "FantasyWeapons/bow_A_withString" },
            { "fw_arrow", "FantasyWeapons/arrow_A" },
            { "fw_dagger", "FantasyWeapons/dagger_A" },
            { "fw_hammer", "FantasyWeapons/hammer_A" },
            { "fw_hammer_b", "FantasyWeapons/hammer_B" },
            { "fw_axe", "FantasyWeapons/axe_A" },
            { "fw_spear", "FantasyWeapons/spear_A" },
            { "fw_sword", "FantasyWeapons/sword_A" },
            { "fw_sword_b", "FantasyWeapons/sword_C" },
            { "fw_shield", "FantasyWeapons/shield_A" },
            { "fw_staff", "FantasyWeapons/staff_A" },
            { "fw_fist", "FantasyWeapons/fistweapon_A" },
            { "fw_halberd", "FantasyWeapons/halberd" },
            { "longbow", "FantasyWeapons/bow_A_withString" },
            { "throwing_knives", "FantasyWeapons/dagger_B" },
            { "quake_hammer", "FantasyWeapons/hammer_A" },
            // 界面装饰
            { "pumpkin_jack", "Halloween/pumpkin_orange_jackolantern" },
            { "pumpkin_yellow_jack", "Halloween/pumpkin_yellow_jackolantern" },
            { "skull", "Halloween/skull" },
            { "skull_candle", "Halloween/skull_candle" },
            { "chest", "Dungeon/chest_gold" },
            { "coin", "Dungeon/coin" },
            { "candle", "Halloween/candle_triple" },
            { "gravestone", "Halloween/gravestone" },
            { "lantern", "Halloween/lantern_hanging" },
        };

        static List<ModelLibrary.Icon> BuildIcons()
        {
            var list = new List<ModelLibrary.Icon>();
            for (int i = 0; i < IconModels.GetLength(0); i++)
            {
                var model = LoadModel(IconModels[i, 1]);
                if (model == null) { Debug.LogWarning($"[KayKit 设置] 图标模型没找到：{IconModels[i, 1]}.fbx"); continue; }
                list.Add(new ModelLibrary.Icon { id = IconModels[i, 0], model = model });
            }
            return list;
        }

        static GameObject LoadModel(string relativePathWithoutExtension) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{relativePathWithoutExtension}.fbx");

        static List<GameObject> LoadModels(string folder, params string[] names)
        {
            var list = new List<GameObject>();
            foreach (string name in names)
            {
                var go = LoadModel($"{folder}/{name}");
                if (go != null) list.Add(go);
                else Debug.LogWarning($"[KayKit 设置] 没找到 {folder}/{name}.fbx");
            }
            return list;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
