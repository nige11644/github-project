using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 道具：从宝箱里拿到，可以无限叠加（学自 Megabonk）。每多一层，效果就多一份。
    /// 一部分是属性加成（暴击、伤害、移速…），一部分是触发效果（击杀吸血、击杀爆炸、受伤反伤）。
    /// </summary>
    public class PlayerItems : MonoBehaviour
    {
        public enum Effect { Stat, Lifesteal, Explode, Thorns, Coins }

        public class ItemDef
        {
            public string id;
            public string name;
            public string perStack;   // 每层效果说明
            public Color color;
            public Effect effect;
            public StatType stat;
            public float value;       // 每层数值
        }

        public static readonly ItemDef[] All =
        {
            new ItemDef { id = "fang", name = "吸血獠牙", perStack = "击杀回复 0.4 生命", color = new Color(0.9f, 0.25f, 0.3f), effect = Effect.Lifesteal, value = 0.4f },
            new ItemDef { id = "rune", name = "爆裂符文", perStack = "击杀时 6% 几率爆炸", color = new Color(1f, 0.55f, 0.2f), effect = Effect.Explode, value = 0.06f },
            new ItemDef { id = "charm", name = "暴击护符", perStack = "暴击率 +5%", color = new Color(1f, 0.92f, 0.4f), effect = Effect.Stat, stat = StatType.CritChance, value = 0.05f },
            new ItemDef { id = "edge", name = "锋利刀刃", perStack = "暴击伤害 +20%", color = new Color(1f, 0.6f, 0.35f), effect = Effect.Stat, stat = StatType.CritDamage, value = 0.2f },
            new ItemDef { id = "gloves", name = "大力手套", perStack = "伤害 +6%", color = new Color(0.95f, 0.4f, 0.35f), effect = Effect.Stat, stat = StatType.Damage, value = 0.06f },
            new ItemDef { id = "feather", name = "轻羽", perStack = "移速 +4%", color = new Color(0.6f, 0.9f, 1f), effect = Effect.Stat, stat = StatType.MoveSpeed, value = 0.04f },
            new ItemDef { id = "clover", name = "幸运草", perStack = "幸运 +10%", color = new Color(0.45f, 0.95f, 0.5f), effect = Effect.Stat, stat = StatType.Luck, value = 0.1f },
            new ItemDef { id = "lodestone", name = "磁铁", perStack = "拾取范围 +12%", color = new Color(0.7f, 0.5f, 1f), effect = Effect.Stat, stat = StatType.PickupRadius, value = 0.12f },
            new ItemDef { id = "thorns", name = "荆棘甲", perStack = "受伤时对周围反伤 15", color = new Color(0.55f, 0.75f, 0.45f), effect = Effect.Thorns, value = 15f },
            new ItemDef { id = "pouch", name = "金币袋", perStack = "结算金币 +15%", color = new Color(1f, 0.8f, 0.3f), effect = Effect.Coins, value = 0.15f },
        };

        public static PlayerItems Current { get; private set; }

        /// <summary>结算金币额外加成（金币袋）。</summary>
        public float CoinBonus => Sum(Effect.Coins);

        readonly Dictionary<ItemDef, int> stacks = new Dictionary<ItemDef, int>();
        readonly List<ItemDef> order = new List<ItemDef>();
        readonly List<Vector3> pendingExplosions = new List<Vector3>();
        readonly List<Enemy> hits = new List<Enemy>();
        PlayerStats stats;
        PlayerHealth health;

        public IReadOnlyList<ItemDef> Owned => order;
        public int Stacks(ItemDef item) => item != null && stacks.TryGetValue(item, out int n) ? n : 0;

        void Awake()
        {
            Current = this;
            stats = GetComponent<PlayerStats>();
            health = GetComponent<PlayerHealth>();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void OnEnable()
        {
            EnemyManager.EnemyKilled += OnKill;
            GameManager.Restarted += Clear;
            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.Damaged += OnHurt;
        }

        void OnDisable()
        {
            EnemyManager.EnemyKilled -= OnKill;
            GameManager.Restarted -= Clear;
            if (health != null) health.Damaged -= OnHurt;
        }

        /// <summary>随机给一个道具（幸运高时偶尔一次给两层）。返回提示文字。</summary>
        public string GiveRandom()
        {
            ItemDef item = All[Random.Range(0, All.Length)];
            int amount = stats != null && Random.value < stats.Luck * 0.25f ? 2 : 1;
            Add(item, amount);
            int total = Stacks(item);
            return $"道具：{item.name} ×{total}（{item.perStack}{(amount > 1 ? "，幸运 ×2！" : "")}）";
        }

        public void Add(ItemDef item, int amount = 1)
        {
            if (item == null || amount <= 0) return;
            if (!stacks.ContainsKey(item)) { stacks[item] = 0; order.Add(item); }
            stacks[item] += amount;
            ApplyStats();
        }

        void Clear()
        {
            stacks.Clear();
            order.Clear();
            pendingExplosions.Clear();
            if (stats != null) stats.ClearItemBonus();
        }

        void ApplyStats()
        {
            if (stats == null) return;
            stats.ClearItemBonus();
            var sums = new Dictionary<StatType, float>();
            foreach (var pair in stacks)
            {
                if (pair.Key.effect != Effect.Stat) continue;
                sums.TryGetValue(pair.Key.stat, out float v);
                sums[pair.Key.stat] = v + pair.Key.value * pair.Value;
            }
            foreach (var pair in sums) stats.SetItemBonus(pair.Key, pair.Value);
        }

        float Sum(Effect effect)
        {
            float total = 0f;
            foreach (var pair in stacks)
                if (pair.Key.effect == effect) total += pair.Key.value * pair.Value;
            return total;
        }

        // ---------------- 触发效果 ----------------

        void OnKill(Enemy enemy)
        {
            if (order.Count == 0) return;

            float heal = Sum(Effect.Lifesteal);
            if (heal > 0f && health != null && !health.IsDead) health.Heal(heal);

            float chance = Sum(Effect.Explode);
            // 爆炸放到下一帧统一处理：连锁爆炸不会在一帧里无限递归
            if (chance > 0f && Random.value < Mathf.Min(0.9f, chance) && pendingExplosions.Count < 12)
                pendingExplosions.Add(enemy.transform.position);
        }

        void OnHurt()
        {
            float damage = Sum(Effect.Thorns);
            if (damage <= 0f) return;
            Vector3 at = transform.position;
            Vfx.Ring(at, new Color(0.55f, 0.85f, 0.45f), 0.5f, 3f, 0.25f);
            DamageAround(at, 3f, damage * (stats != null ? stats.DamageMultiplier : 1f), 6f, "荆棘甲");
        }

        void Update()
        {
            if (pendingExplosions.Count == 0) return;
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return;

            int count = Mathf.Min(6, pendingExplosions.Count); // 每帧最多 6 个
            for (int i = 0; i < count; i++)
            {
                Vector3 at = pendingExplosions[i];
                Color color = new Color(1f, 0.55f, 0.2f);
                Vfx.ImpactFlash(at, 2.2f, color, 0.2f);
                Vfx.Burst(at + Vector3.up * 0.4f, color, 12, 5f, 0.22f, 0.35f, true);
                Sfx.Boom();
                DamageAround(at, 2.5f, 25f * (stats != null ? stats.DamageMultiplier : 1f), 5f, "爆裂符文");
            }
            pendingExplosions.RemoveRange(0, count);
        }

        void DamageAround(Vector3 center, float radius, float damage, float push, string source)
        {
            if (EnemyManager.Instance == null) return;
            hits.Clear();
            EnemyManager.Instance.Query(center, radius, hits);
            foreach (var e in hits)
            {
                if (e == null || !e.IsAlive) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                if (d.magnitude > radius + e.Radius) continue;
                e.TakeDamage(damage, d, push, source);
            }
        }
    }
}
