using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 地上的拾取物：
    /// - 经验宝石：敌人死亡掉落，主角进入拾取范围后加速飞过来；
    /// - 鸡腿（回血）、磁铁（全屏宝石飞过来）：普通敌人小概率掉落；
    /// - 宝箱：精英掉落，打开给一次升级或进化。
    /// 全部由这里统一更新，不用每个物体写 Update。
    /// </summary>
    public class PickupManager : MonoBehaviour
    {
        public enum ItemKind { Chicken, Magnet, Chest }

        [Header("宝石外观（原型）")]
        public Color smallGemColor = new Color(0.35f, 0.9f, 1f);   // 1 点
        public Color mediumGemColor = new Color(0.3f, 0.45f, 1f);  // 5 点
        public Color largeGemColor = new Color(1f, 0.35f, 0.45f);  // 20 点

        [Header("宝石吸附")]
        public float startSpeed = 4f;
        public float acceleration = 40f;
        public float collectDistance = 0.6f;
        [Tooltip("场上宝石上限，超出时新宝石的经验直接并入最老的那颗")]
        public int maxGems = 400;

        [Header("道具掉落")]
        [Range(0f, 0.1f)] public float chickenChance = 0.008f;
        [Range(0f, 0.1f)] public float magnetChance = 0.003f;
        public float chickenHeal = 30f;
        [Tooltip("走到多近算捡到道具")]
        public float itemPickupDistance = 1.1f;

        [Header("魂火（局内货币）")]
        [Range(0f, 1f)] public float soulChance = 0.1f;
        public Color soulColor = new Color(0.45f, 0.95f, 1f);

        class Gem
        {
            public Transform transform;
            public int value;
            public int tier;          // 0/1/2 经验宝石，3 魂火
            public bool attracted;
            public float speed;
        }

        class Item
        {
            public Transform transform;
            public ItemKind kind;
            public float bobOffset;
        }

        readonly List<Gem> gems = new List<Gem>();
        readonly List<Item> items = new List<Item>();
        // 按大小分三档各自复用：0 小、1 中、2 大。
        readonly Stack<Transform>[] idleGems = { new Stack<Transform>(), new Stack<Transform>(), new Stack<Transform>(), new Stack<Transform>() };
        Transform container;

        void Awake()
        {
            container = new GameObject("Pickups").transform;
        }

        void OnEnable()
        {
            EnemyManager.EnemyKilled += OnEnemyKilled;
            GameManager.Restarted += OnRestarted;
        }

        void OnDisable()
        {
            EnemyManager.EnemyKilled -= OnEnemyKilled;
            GameManager.Restarted -= OnRestarted;
        }

        void OnEnemyKilled(Enemy enemy)
        {
            Vector3 position = enemy.transform.position;
            if (enemy.Experience > 0)
            {
                // 诅咒和离中心的距离会增加经验
                float bonus = RunWallet.RewardMultiplier * RunWallet.DistanceFactor(position);
                SpawnGem(position, Mathf.Max(1, Mathf.RoundToInt(enemy.Experience * bonus)));
            }

            // 魂火：普通怪小概率掉 1 个，精英掉一堆，Boss 掉很多
            int souls = enemy.IsBoss ? 40 : enemy.IsElite ? 8 : (Random.value < soulChance ? 1 : 0);
            if (souls > 0)
            {
                souls = Mathf.Max(1, Mathf.RoundToInt(souls * RunWallet.RewardMultiplier * DayNight.SoulMultiplier));
                for (int i = 0; i < Mathf.Min(souls, 12); i++)
                {
                    Vector2 o = Random.insideUnitCircle * (souls > 1 ? 1.2f : 0f);
                    int value = souls / Mathf.Min(souls, 12) + (i < souls % Mathf.Min(souls, 12) ? 1 : 0);
                    SpawnSoul(position + new Vector3(o.x, 0f, o.y), value);
                }
            }

            if (enemy.IsBoss)
            {
                // 中期 Boss：掉两个宝箱
                if (!enemy.Data.finalBoss)
                {
                    SpawnItem(ItemKind.Chest, position + new Vector3(1.2f, 0f, 0f));
                    SpawnItem(ItemKind.Chest, position + new Vector3(-1.2f, 0f, 0.5f));
                }
                return;
            }
            if (enemy.IsElite)
            {
                SpawnItem(ItemKind.Chest, position + new Vector3(0.8f, 0f, 0f));
                return;
            }

            float roll = Random.value;
            if (roll < chickenChance) SpawnItem(ItemKind.Chicken, position);
            else if (roll < chickenChance + magnetChance) SpawnItem(ItemKind.Magnet, position);
        }

        // ---------------- 经验宝石 ----------------

        public void SpawnGem(Vector3 position, int value)
        {
            if (gems.Count >= maxGems)
            {
                gems[0].value += value;
                return;
            }

            int tier = value >= 20 ? 2 : value >= 5 ? 1 : 0;
            Transform t = TakeGemModel(tier);
            position.y = 0.35f;
            t.position = position;
            gems.Add(new Gem { transform = t, value = value, tier = tier, attracted = false, speed = startSpeed });
        }

        /// <summary>掉一团魂火，和经验宝石一样会被吸过来。</summary>
        public void SpawnSoul(Vector3 position, int value)
        {
            Transform t = TakeGemModel(3);
            position.y = 0.45f;
            t.position = position;
            gems.Add(new Gem { transform = t, value = value, tier = 3, attracted = false, speed = startSpeed });
        }

        Transform TakeGemModel(int tier)
        {
            if (idleGems[tier].Count > 0)
            {
                Transform reused = idleGems[tier].Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }

            if (tier == 3)
            {
                // 魂火：一团发光的青色小火苗
                var soul = new GameObject("Soul").transform;
                soul.SetParent(container, false);
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(core.GetComponent<Collider>());
                core.transform.SetParent(soul, false);
                core.transform.localScale = new Vector3(0.28f, 0.38f, 0.28f);
                var r = core.GetComponent<Renderer>();
                r.sharedMaterial = Vfx.SolidMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vfx.Tint(r, soulColor);
                Vfx.AddTrail(soul.gameObject, soulColor, 0.2f, 0.25f);
                return soul;
            }

            Color color = tier == 2 ? largeGemColor : tier == 1 ? mediumGemColor : smallGemColor;
            float size = tier == 2 ? 0.45f : tier == 1 ? 0.35f : 0.25f;

            var root = new GameObject("Gem").transform;
            root.SetParent(container, false);

            // 亡者遗骸：小骨头 / 大骨头 / 骷髅头（KayKit Halloween），底下一圈档位颜色的柔光
            var library = ModelLibrary.Load();
            GameObject prefab = library == null ? null : tier == 2 ? library.gemLarge : tier == 1 ? library.gemMedium : library.gemSmall;
            if (prefab != null)
            {
                var model = Instantiate(prefab, root);
                model.transform.localPosition = Vector3.zero;
                // 骨头斜躺、骷髅头正立，各转一个随机角度，地上一堆不会千篇一律
                model.transform.localRotation = tier == 2
                    ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
                    : Quaternion.Euler(0f, Random.Range(0f, 360f), 25f);
                var rends = model.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    float want = tier == 2 ? 0.6f : tier == 1 ? 0.7f : 0.5f;
                    if (longest > 0.0001f) model.transform.localScale *= want / longest;
                }
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Vfx.Tint(r, Color.Lerp(Color.white, color, 0.25f) * 1.25f); // 骨色微微带一点档位色
                }
                Vfx.GlowHalo(root, color, size * 3.2f);
                return root;
            }

            // 贴图清单生成了就用魂晶（柔光 + 星芒），否则退回小方块
            if (Vfx.GlowOrb(root, color, size)) return root;

            // 一颗斜放的小方块，看起来像菱形宝石。
            var cube = Prims.Create(PrimitiveType.Cube, color, Vector3.one * size, root, "Shape", false);
            cube.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            return root;
        }

        void RecycleGem(int index)
        {
            Gem g = gems[index];
            g.transform.gameObject.SetActive(false);
            idleGems[g.tier].Push(g.transform);
            gems.RemoveAt(index);
        }

        /// <summary>磁铁效果：场上所有宝石飞向主角。</summary>
        public void AttractAllGems()
        {
            foreach (var g in gems) g.attracted = true;
        }

        // ---------------- 道具 ----------------

        public void SpawnItem(ItemKind kind, Vector3 position)
        {
            position.y = 0f;
            Transform model = CreateItemModel(kind);
            model.position = position;
            items.Add(new Item { transform = model, kind = kind, bobOffset = Random.value * 10f });
        }

        Transform CreateItemModel(ItemKind kind)
        {
            var root = new GameObject(kind.ToString()).transform;
            root.SetParent(container, false);

            // 有 KayKit 模型时：宝箱用金宝箱，鸡腿用一盘食物。
            var library = ModelLibrary.Load();
            GameObject model = null;
            if (library != null)
                model = kind == ItemKind.Chest ? library.chest : kind == ItemKind.Chicken ? library.food : null;
            if (model != null)
            {
                var go = Instantiate(model, root);
                go.transform.localPosition = Vector3.zero;
                go.transform.localScale = Vector3.one * library.worldScale * (kind == ItemKind.Chicken ? 1.5f : 1f);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                return root;
            }

            switch (kind)
            {
                case ItemKind.Chicken:
                {
                    var meat = Prims.Create(PrimitiveType.Sphere, new Color(0.75f, 0.45f, 0.2f), new Vector3(0.6f, 0.45f, 0.45f), root, "Meat");
                    meat.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    var bone = Prims.Create(PrimitiveType.Cylinder, Color.white, new Vector3(0.12f, 0.25f, 0.12f), root, "Bone");
                    bone.transform.localPosition = new Vector3(0.38f, 0.5f, 0f);
                    bone.transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
                    break;
                }
                case ItemKind.Magnet:
                {
                    var red = Prims.Create(PrimitiveType.Cube, new Color(0.95f, 0.25f, 0.25f), new Vector3(0.25f, 0.5f, 0.25f), root, "North");
                    red.transform.localPosition = new Vector3(-0.18f, 0.5f, 0f);
                    var blue = Prims.Create(PrimitiveType.Cube, new Color(0.25f, 0.45f, 0.95f), new Vector3(0.25f, 0.5f, 0.25f), root, "South");
                    blue.transform.localPosition = new Vector3(0.18f, 0.5f, 0f);
                    break;
                }
                default:
                {
                    var box = Prims.Create(PrimitiveType.Cube, new Color(0.55f, 0.32f, 0.15f), new Vector3(1f, 0.6f, 0.7f), root, "Box");
                    box.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                    var lid = Prims.Create(PrimitiveType.Cube, new Color(1f, 0.82f, 0.25f), new Vector3(1.05f, 0.22f, 0.75f), root, "Lid");
                    lid.transform.localPosition = new Vector3(0f, 0.68f, 0f);
                    break;
                }
            }
            return root;
        }

        void Collect(Item item)
        {
            var gm = GameManager.Instance;
            switch (item.kind)
            {
                case ItemKind.Chicken:
                    if (gm != null && gm.PlayerHealth != null) gm.PlayerHealth.Heal(chickenHeal);
                    Sfx.Pickup();
                    HUD.Toast($"鸡腿：回复 {chickenHeal:0} 生命");
                    break;
                case ItemKind.Magnet:
                    AttractAllGems();
                    Sfx.Pickup();
                    HUD.Toast("磁铁：吸取全部经验");
                    break;
                case ItemKind.Chest:
                    HitEffects.Pillar(item.transform.position);
                    Sfx.Chest();
                    string message = UpgradeManager.Instance != null ? UpgradeManager.Instance.OpenChest() : "宝箱是空的";
                    HUD.Toast(message);
                    break;
            }
        }

        // ---------------- 每帧更新 ----------------

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying || gm.Player == null) return;

            Transform player = gm.Player;
            var stats = player.GetComponent<PlayerStats>();
            var experience = player.GetComponent<PlayerExperience>();
            float radius = stats != null ? stats.PickupRadius : 2f;
            float dt = Time.deltaTime;

            UpdateGems(player.position, radius, experience, dt);
            UpdateItems(player.position, dt);
        }

        void UpdateGems(Vector3 playerPosition, float radius, PlayerExperience experience, float dt)
        {
            float radiusSqr = radius * radius;
            Vector3 target = playerPosition;
            target.y = 0.35f;

            for (int i = gems.Count - 1; i >= 0; i--)
            {
                Gem g = gems[i];
                Vector3 pos = g.transform.position;
                Vector3 toPlayer = target - pos;
                float distSqr = toPlayer.sqrMagnitude;

                if (!g.attracted && distSqr <= radiusSqr) g.attracted = true;

                if (g.attracted)
                {
                    if (distSqr <= collectDistance * collectDistance)
                    {
                        if (g.tier == 3) RunWallet.AddSouls(g.value);
                        else if (experience != null) experience.Add(g.value);
                        Sfx.Pickup();
                        RecycleGem(i);
                        continue;
                    }
                    g.speed += acceleration * dt;
                    float step = Mathf.Min(g.speed * dt, Mathf.Sqrt(distSqr));
                    g.transform.position = pos + toPlayer.normalized * step;
                }

                g.transform.Rotate(0f, 180f * dt, 0f, Space.World);
            }
        }

        void UpdateItems(Vector3 playerPosition, float dt)
        {
            float t = Time.time;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Item item = items[i];
                Vector3 pos = item.transform.position;
                float dx = pos.x - playerPosition.x;
                float dz = pos.z - playerPosition.z;
                if (dx * dx + dz * dz <= itemPickupDistance * itemPickupDistance)
                {
                    items.RemoveAt(i);
                    Destroy(item.transform.gameObject);
                    Collect(item);
                    continue;
                }

                // 轻轻上下浮动、旋转，提示可以捡。
                pos.y = 0.1f + Mathf.Sin(t * 3f + item.bobOffset) * 0.1f;
                item.transform.position = pos;
                item.transform.Rotate(0f, 60f * dt, 0f, Space.World);
            }
        }

        void OnRestarted()
        {
            for (int i = gems.Count - 1; i >= 0; i--) RecycleGem(i);
            foreach (var item in items) Destroy(item.transform.gameObject);
            items.Clear();
        }
    }
}
