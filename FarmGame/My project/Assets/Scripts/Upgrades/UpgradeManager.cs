using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace CuteSurvivors
{
    /// <summary>
    /// 管理一局里拿到的武器和被动，以及升级时的三选一：
    /// 生成选项（已有的东西升级概率更高）、处理选择、重抽。
    /// 键盘 1/2/3 选择、R 重抽；手柄 X/Y/B 选择、LB 重抽；也可以用鼠标点。
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        [Tooltip("已有武器、被动升级的权重（新东西是 1）")]
        public float ownedWeight = 2.5f;
        public int choiceCount = 3;

        public ContentDatabase Content { get; private set; }
        /// <summary>这一局选的角色。</summary>
        public CharacterData Character { get; private set; }
        public IReadOnlyList<UpgradeOption> Choices => choices;
        public IReadOnlyList<WeaponBase> Weapons => weapons;
        public PlayerStats Stats { get; private set; }
        public int RerollsLeft { get; private set; }

        readonly List<UpgradeOption> choices = new List<UpgradeOption>();
        readonly List<WeaponBase> weapons = new List<WeaponBase>();
        readonly List<UpgradeOption> candidates = new List<UpgradeOption>();
        readonly List<float> weights = new List<float>();
        // 已经进化掉的原武器，不再出现在三选一里。
        readonly HashSet<WeaponData> evolvedFrom = new HashSet<WeaponData>();

        GameObject player;
        PlayerExperience experience;
        PlayerHealth health;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        public void Setup(GameObject playerObject, ContentDatabase content)
        {
            player = playerObject;
            Content = content;
            Stats = player.GetComponent<PlayerStats>();
            experience = player.GetComponent<PlayerExperience>();
            health = player.GetComponent<PlayerHealth>();
            // 初始武器等选好角色后再发（SelectCharacter）。
        }

        /// <summary>主菜单里选好角色后调用：应用角色和局外强化、换模型、发初始武器、开始这一局。</summary>
        public bool SelectCharacter(CharacterData character)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Current != GameManager.State.CharacterSelect || character == null) return false;
            if (SaveManager.Instance != null && !SaveManager.Instance.IsUnlocked(character)) return false;

            Character = character;
            var visual = player.GetComponent<PlayerVisual>();
            if (visual != null) visual.SetCharacter(character);
            ApplyCharacterAndMeta();
            GiveStartingLoadout();
            gm.BeginRun();
            return true;
        }

        void ApplyCharacterAndMeta()
        {
            Stats.SetCharacter(Character);
            Stats.SetMeta(MetaUpgrades.Bonus(MetaStat.Damage), MetaUpgrades.Bonus(MetaStat.MoveSpeed),
                          MetaUpgrades.Bonus(MetaStat.PickupRadius));
            float healthBonus = (Character != null ? Character.healthBonus : 0f) + MetaUpgrades.Bonus(MetaStat.Health);
            if (health != null) health.ApplyHealthBonus(healthBonus);
        }

        void GiveStartingLoadout()
        {
            RerollsLeft = Content.rerollsPerRun;
            WeaponData start = Character != null && Character.startingWeapon != null ? Character.startingWeapon : Content.startingWeapon;
            if (start != null) AddWeapon(start);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || experience == null) return;

            if (gm.Current == GameManager.State.Playing && experience.PendingLevelUps > 0)
            {
                Roll();
                gm.EnterLevelUp();
                Sfx.LevelUp();
                Vfx.Burst(player.transform.position + Vector3.up, new Color(1f, 0.85f, 0.35f), 30, 5f, 0.25f, 0.8f, true);
            }
            else if (gm.Current == GameManager.State.LevelUp)
            {
                HandleInput();
            }
        }

        void HandleInput()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) { Choose(0); return; }
                if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) { Choose(1); return; }
                if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) { Choose(2); return; }
                if (k.rKey.wasPressedThisFrame) { Reroll(); return; }
            }

            var g = Gamepad.current;
            if (g != null)
            {
                if (g.buttonWest.wasPressedThisFrame) { Choose(0); return; }
                if (g.buttonNorth.wasPressedThisFrame) { Choose(1); return; }
                if (g.buttonEast.wasPressedThisFrame) { Choose(2); return; }
                if (g.leftShoulder.wasPressedThisFrame) Reroll();
            }
        }

        public void Choose(int index)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Current != GameManager.State.LevelUp) return;
            if (index < 0 || index >= choices.Count) return;

            Apply(choices[index]);
            experience.ConsumeLevelUp();

            if (experience.PendingLevelUps > 0) Roll();
            else
            {
                gm.ExitLevelUp();
                // 回到战斗时放一圈冲击波，把贴身的怪推开，给玩家喘口气。
                if (player != null) HitEffects.Shockwave(player.transform.position);
            }
        }

        public void Reroll()
        {
            if (RerollsLeft <= 0) return;
            RerollsLeft--;
            Roll();
        }

        void Apply(UpgradeOption option)
        {
            switch (option.kind)
            {
                case UpgradeOption.Kind.NewWeapon:
                case UpgradeOption.Kind.WeaponLevel:
                {
                    WeaponBase w = option.kind == UpgradeOption.Kind.NewWeapon ? AddWeapon(option.weapon) : FindWeapon(option.weapon);
                    if (w == null) break;
                    int levels = option.kind == UpgradeOption.Kind.NewWeapon ? option.WeaponLevels - 1 : option.WeaponLevels;
                    for (int i = 0; i < levels; i++) w.LevelUp();
                    w.BonusDamage += option.WeaponBonus;
                    break;
                }
                case UpgradeOption.Kind.NewPassive:
                case UpgradeOption.Kind.PassiveLevel:
                    Stats.AddPassiveLevel(option.passive, option.Multiplier);
                    break;
                case UpgradeOption.Kind.Heal:
                    if (health != null) health.Heal(option.healAmount * option.Multiplier);
                    break;
                case UpgradeOption.Kind.Talent:
                    if (player != null) player.GetComponent<HeroSkills>()?.AddTalent(option.talent);
                    break;
            }
        }

        public WeaponBase AddWeapon(WeaponData data)
        {
            Type type = WeaponComponentType(data.kind);
            var weapon = (WeaponBase)player.AddComponent(type);
            weapon.Init(data, 1);
            weapons.Add(weapon);
            return weapon;
        }

        WeaponBase FindWeapon(WeaponData data)
        {
            foreach (var w in weapons)
                if (w.Data == data) return w;
            return null;
        }

        static Type WeaponComponentType(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Slash: return typeof(SlashWeapon);
                case WeaponKind.Orbit: return typeof(OrbitWeapon);
                case WeaponKind.Boomerang: return typeof(BoomerangWeapon);
                case WeaponKind.Area: return typeof(AreaWeapon);
                case WeaponKind.Strike: return typeof(StrikeWeapon);
                case WeaponKind.Quake: return typeof(QuakeWeapon);
                default: return typeof(ProjectileWeapon);
            }
        }

        /// <summary>按权重不重复地抽出最多 3 个选项；没有可选的就给回血。</summary>
        /// <summary>正在结算的这次升级是升到第几级。</summary>
        int ReachingLevel => experience != null ? experience.Level - experience.PendingLevelUps + 1 : 1;

        /// <summary>每升到 5 的倍数级，三选一一个英雄天赋（没有可学的了就照常升级）。</summary>
        public bool IsTalentLevel => ReachingLevel % 5 == 0 && AvailableTalents().Count > 0;

        List<HeroTalents.Talent> AvailableTalents()
        {
            var list = new List<HeroTalents.Talent>();
            var skills = player != null ? player.GetComponent<HeroSkills>() : null;
            if (skills == null) return list;
            foreach (var t in HeroTalents.For(skills.HeroId))
                if (!skills.Has(t.id)) list.Add(t);
            return list;
        }

        void Roll()
        {
            if (IsTalentLevel)
            {
                var pool = AvailableTalents();
                choices.Clear();
                while (choices.Count < choiceCount && pool.Count > 0)
                {
                    int pick = Random.Range(0, pool.Count);
                    choices.Add(new UpgradeOption { kind = UpgradeOption.Kind.Talent, talent = pool[pick], rarity = UpgradeOption.Rarity.Epic });
                    pool.RemoveAt(pick);
                }
                return;
            }

            BuildCandidates();
            choices.Clear();

            while (choices.Count < choiceCount && candidates.Count > 0)
            {
                int pick = PickWeighted();
                UpgradeOption option = candidates[pick];
                AssignRarity(option);
                choices.Add(option);
                candidates.RemoveAt(pick);
                weights.RemoveAt(pick);
            }

            if (choices.Count == 0)
            {
                var heal = new UpgradeOption
                {
                    kind = UpgradeOption.Kind.Heal,
                    healAmount = Content.fallbackHeal,
                };
                AssignRarity(heal);
                choices.Add(heal);
            }
        }

        /// <summary>
        /// 抽稀有度。基础概率：普通 70%、稀有 22%、史诗 7%、传说 1%；
        /// 幸运会按比例放大高稀有度的权重（幸运 +100% 时稀有 ×2、史诗 ×3、传说 ×4）。
        /// </summary>
        void AssignRarity(UpgradeOption option)
        {
            float luck = Stats != null ? Mathf.Max(0f, Stats.Luck) : 0f;
            float common = 70f, rare = 22f * (1f + luck), epic = 7f * (1f + 2f * luck), legendary = 1f * (1f + 3f * luck);
            float r = Random.value * (common + rare + epic + legendary);
            if ((r -= legendary) < 0f) option.rarity = UpgradeOption.Rarity.Legendary;
            else if ((r -= epic) < 0f) option.rarity = UpgradeOption.Rarity.Epic;
            else if ((r -= rare) < 0f) option.rarity = UpgradeOption.Rarity.Rare;
            else option.rarity = UpgradeOption.Rarity.Common;

            // 武器连升几级：显示的目标等级不能超过满级
            if (option.weapon != null)
            {
                int max = Mathf.Max(1, option.weapon.MaxLevel);
                option.toLevel = Mathf.Min(max, option.fromLevel + option.WeaponLevels);
            }
        }

        int PickWeighted()
        {
            float total = 0f;
            foreach (float w in weights) total += w;
            float r = Random.value * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                r -= weights[i];
                if (r <= 0f) return i;
            }
            return candidates.Count - 1;
        }

        /// <summary>
        /// 打开宝箱：有满级武器 + 对应被动时优先进化；否则随机给一项升级（不弹窗）。
        /// 返回要提示给玩家的一句话。
        /// </summary>
        public string OpenChest()
        {
            foreach (var w in weapons)
            {
                WeaponData data = w.Data;
                if (data.evolvesInto == null || data.evolveWith == null || !w.IsMaxLevel) continue;
                if (Stats.GetLevel(data.evolveWith) <= 0) continue;
                Evolve(w);
                return $"进化！{data.displayName} → {data.evolvesInto.displayName}";
            }

            // 没有可进化的武器时，宝箱给一个可无限叠加的道具
            var items = player.GetComponent<PlayerItems>();
            if (items != null) return items.GiveRandom();

            if (health != null) health.Heal(Content.fallbackHeal);
            return $"宝箱：回复 {Content.fallbackHeal:0} 生命";
        }

        void Evolve(WeaponBase old)
        {
            int index = weapons.IndexOf(old);
            WeaponData from = old.Data;
            evolvedFrom.Add(from);

            old.Cleanup();
            Destroy(old);
            weapons.RemoveAt(index);

            WeaponBase evolved = AddWeapon(from.evolvesInto);
            evolved.BonusDamage = old.BonusDamage; // 稀有升级攒下的伤害加成带到进化武器上
            Vector3 at = player.transform.position;
            Vfx.Ring(at, from.evolvesInto.color, 0.5f, 7f, 0.6f);
            Vfx.Burst(at + Vector3.up, from.evolvesInto.color, 60, 8f, 0.3f, 0.8f, true);
            CameraFollow.Shake(0.3f, 0.25f);
            weapons.Remove(evolved);
            weapons.Insert(index, evolved); // 保持在原来的位置
        }

        void BuildCandidates()
        {
            candidates.Clear();
            weights.Clear();

            foreach (var data in Content.weapons)
            {
                if (data == null || evolvedFrom.Contains(data) || !data.AvailableTo(Character)) continue;
                WeaponBase owned = FindWeapon(data);
                if (owned != null)
                {
                    if (!owned.IsMaxLevel)
                        Add(new UpgradeOption { kind = UpgradeOption.Kind.WeaponLevel, weapon = data, fromLevel = owned.Level, toLevel = owned.Level + 1 }, ownedWeight);
                }
                else if (weapons.Count < Content.maxWeapons)
                {
                    Add(new UpgradeOption { kind = UpgradeOption.Kind.NewWeapon, weapon = data, toLevel = 1 }, 1f);
                }
            }

            foreach (var data in Content.passives)
            {
                if (data == null) continue;
                int level = Stats.GetLevel(data);
                if (level > 0)
                {
                    if (level < data.maxLevel)
                        Add(new UpgradeOption { kind = UpgradeOption.Kind.PassiveLevel, passive = data, fromLevel = level, toLevel = level + 1 }, ownedWeight);
                }
                else if (Stats.Passives.Count < Content.maxPassives)
                {
                    Add(new UpgradeOption { kind = UpgradeOption.Kind.NewPassive, passive = data, toLevel = 1 }, 1f);
                }
            }
        }

        void Add(UpgradeOption option, float weight)
        {
            candidates.Add(option);
            weights.Add(weight);
        }

        void OnRestarted()
        {
            foreach (var w in weapons)
            {
                if (w == null) continue;
                w.Cleanup();
                Destroy(w);
            }
            weapons.Clear();
            choices.Clear();
            evolvedFrom.Clear();
            if (Stats != null) Stats.ResetAll();

            // 「再来一局」直接用同一个角色开始；「回到主菜单」则等重新选角。
            var gm = GameManager.Instance;
            if (gm != null && gm.Current == GameManager.State.Playing && player != null && Content != null)
            {
                ApplyCharacterAndMeta();
                GiveStartingLoadout();
            }
        }
    }
}
