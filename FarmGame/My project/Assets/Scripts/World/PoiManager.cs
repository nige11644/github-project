using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 地图上可以探索的地点（第 9 阶段，参考 Ravenswatch / Megabonk）：
    /// - 祭坛：站在圈里 2 秒，从两件道具里选一件（一次给 2 层）。
    /// - 精英营地：走近会惊动一只精英和一群小怪，清空营地奖励一大把魂火。
    /// - 骷髅商人：站上去打开商店，花魂火买道具、回血、刷新货架。
    /// - 诅咒雕像：站上去 2 秒接受诅咒——敌人更强，但经验和魂火更多。
    /// - 魂火宝箱：花魂火打开（越开越贵），给一次进化或一件道具。
    /// 还负责画右上角的小地图：去过附近的地点会显示图标，没去过的显示「?」。
    /// </summary>
    public class PoiManager : MonoBehaviour
    {
        public enum Kind { Altar, Camp, Merchant, Statue, Chest, BossAltar }

        class Poi
        {
            public Kind kind;
            public Vector3 position;
            public float radius;
            public bool used, discovered, needExit;
            public float progress;
            public Transform root;
            public Renderer ring;
            public Transform fill;
            public Light light;
            /// <summary>用过之后要隐藏的特效（水晶、光柱、魔法阵、粒子）。</summary>
            public readonly List<GameObject> fx = new List<GameObject>();
            // 营地
            public bool campTriggered;
            public readonly List<Enemy> campEnemies = new List<Enemy>();
        }

        struct Offer
        {
            public PlayerItems.ItemDef item;
            public int price;
            public bool sold;
        }

        enum Panel { None, Altar, Shop }

        public static PoiManager Instance { get; private set; }

        [Header("数量")]
        public int altars = 3;
        public int camps = 3;
        public int merchants = 1;
        public int statues = 2;
        public int chests = 5;
        [Tooltip("任意两个地点之间至少隔多远（米）")]
        public float minSpacing = 45f;

        [Header("价格（魂火）")]
        public int chestBasePrice = 10;
        public int chestPriceStep = 6;
        public int itemBasePrice = 12;
        public int healPrice = 8;
        public int rerollPrice = 4;

        readonly List<Poi> pois = new List<Poi>();
        readonly List<Offer> offers = new List<Offer>();
        readonly PlayerItems.ItemDef[] altarChoices = new PlayerItems.ItemDef[2];
        Panel panel;
        Poi activePoi;
        int chestsOpened, itemsBought;
        bool placed;
        GUIStyle title, text, small, label, center, cardTitle, button, key, price;
        float panelOpened;

        /// <summary>小地图底边（虚拟坐标），HUD 把击杀/魂火画在它下面。</summary>
        public static float MinimapBottom => MapTop + MapSize;
        const float MapTop = 54f, MapSize = 190f;

        static readonly Dictionary<Kind, Color> Colors = new Dictionary<Kind, Color>
        {
            { Kind.Altar, new Color(1f, 0.82f, 0.35f) },
            { Kind.Camp, new Color(1f, 0.3f, 0.25f) },
            { Kind.Merchant, new Color(0.45f, 1f, 0.55f) },
            { Kind.Statue, new Color(0.75f, 0.4f, 1f) },
            { Kind.Chest, new Color(1f, 0.92f, 0.4f) },
            { Kind.BossAltar, new Color(1f, 0.22f, 0.28f) },
        };

        static readonly Dictionary<Kind, string> Names = new Dictionary<Kind, string>
        {
            { Kind.Altar, "祭坛" }, { Kind.Camp, "精英营地" }, { Kind.Merchant, "骷髅商人" },
            { Kind.Statue, "诅咒雕像" }, { Kind.Chest, "魂火宝箱" }, { Kind.BossAltar, "骷髅王祭坛" },
        };

        int NextChestPrice => chestBasePrice + chestPriceStep * chestsOpened;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameManager.Restarted += ResetAll;
            EnemyManager.EnemyKilled += OnEnemyKilled;
        }

        void OnDisable()
        {
            GameManager.Restarted -= ResetAll;
            EnemyManager.EnemyKilled -= OnEnemyKilled;
        }

        void Start() => PlaceAll();

        // ======================================================================
        // 摆放
        // ======================================================================

        void PlaceAll()
        {
            if (placed) return;
            placed = true;
            // 半径按场地大小的比例来：商人和骷髅王祭坛在中圈，营地在外圈，其余散开
            float a = GameBootstrap.ArenaHalf - 12f;
            Place(Kind.BossAltar, 1, a * 0.3f, a * 0.5f, 4.5f);
            Place(Kind.Merchant, merchants, a * 0.22f, a * 0.42f, 4f);
            Place(Kind.Altar, altars, a * 0.2f, a * 0.9f, 3.5f);
            Place(Kind.Statue, statues, a * 0.35f, a * 0.9f, 3f);
            Place(Kind.Camp, camps, a * 0.55f, a * 0.95f, 6f);
            Place(Kind.Chest, chests, a * 0.15f, a * 0.95f, 2.5f);
        }

        void Place(Kind kind, int count, float rMin, float rMax, float radius)
        {
            for (int i = 0; i < count; i++)
            {
                if (!FindSpot(rMin, rMax, radius + 1.5f, out Vector3 p)) continue;
                // 骷髅王祭坛一开始就标在小地图上，让玩家知道可以提前召唤
                var poi = new Poi { kind = kind, position = p, radius = radius, discovered = kind == Kind.BossAltar };
                BuildVisual(poi);
                pois.Add(poi);
            }
        }

        bool FindSpot(float rMin, float rMax, float radius, out Vector3 p)
        {
            // 先按要求的间距找，实在找不到再放宽一点，保证地点之间拉得开
            for (float spacing = minSpacing; spacing >= minSpacing * 0.6f; spacing -= minSpacing * 0.2f)
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    if (GraveyardBuilder.IsBuilt)
                    {
                        if (!GraveyardBuilder.TryFindSpot(rMin, rMax, radius, out p, false)) continue;
                    }
                    else
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(rMin, rMax);
                    }
                    bool free = true;
                    foreach (var other in pois)
                        if (Vector3.Distance(p, other.position) < spacing) { free = false; break; }
                    if (!free) continue;
                    if (GraveyardBuilder.IsBuilt) GraveyardBuilder.Reserve(p, radius);
                    return true;
                }
            }
            p = Vector3.zero;
            return false;
        }

        void BuildVisual(Poi poi)
        {
            var library = ModelLibrary.Load();
            poi.root = new GameObject(Names[poi.kind]).transform;
            poi.root.SetParent(transform, false);
            poi.root.position = poi.position;
            poi.root.rotation = Quaternion.LookRotation(-poi.position.normalized); // 正面朝地图中心
            Color color = Colors[poi.kind];

            switch (poi.kind)
            {
                case Kind.Altar:
                    // 神龛 + 上方悬浮旋转的金色水晶 + 天上照下来的光柱 + 地上的金色魔法阵
                    Model(library, poi.root, Vector3.zero, 0f, 1.3f, "shrine_candles", "pillar_decorated");
                    Model(library, poi.root, new Vector3(-1.6f, 0f, -0.6f), 0f, 1f, "candle_triple");
                    Model(library, poi.root, new Vector3(1.6f, 0f, -0.6f), 0f, 1f, "candle_triple");
                    poi.fx.Add(Vfx.CreateCrystal(poi.root, new Vector3(0f, 3.1f, 0f), 0.55f, new Color(1f, 0.85f, 0.4f, 0.9f)));
                    poi.fx.Add(Vfx.CreateBeam(poi.root, 0.9f, 16f, new Color(1f, 0.85f, 0.45f, 0.12f)));
                    poi.fx.Add(Vfx.CreateMagicCircle(poi.root, poi.radius * 0.95f, new Color(1f, 0.82f, 0.35f, 0.7f)));
                    break;
                case Kind.Camp:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Model(library, poi.root, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 4.2f, i * 60f + 180f, 1f, "post_skull", "column");
                    }
                    Model(library, poi.root, Vector3.zero, 0f, 1f, "coffin_decorated", "trunk_large_A");
                    Model(library, poi.root, new Vector3(1.5f, 0f, 1f), 30f, 1f, "ribcage", "rubble_half");
                    break;
                case Kind.Merchant:
                    if (FindPart(library, "building_market_green") != null)
                    {
                        // KayKit 中世纪市集摊位（原包是小人国比例，放大 4 倍），旁边帐篷、货箱、麻袋、木桶、旗子
                        const float m = 4f;
                        Model(library, poi.root, new Vector3(0f, 0f, -0.8f), 0f, m, "building_market_green");
                        Model(library, poi.root, new Vector3(-4.6f, 0f, -1.2f), 20f, m, "tent");
                        Model(library, poi.root, new Vector3(3.4f, 0f, 0.9f), 15f, m, "crate_open");
                        Model(library, poi.root, new Vector3(4f, 0f, -0.9f), -10f, m, "crate_A_big");
                        Model(library, poi.root, new Vector3(2.6f, 0f, 1.9f), 0f, m * 1.6f, "sack");
                        Model(library, poi.root, new Vector3(-3f, 0f, 1.4f), 0f, m, "barrel");
                        Model(library, poi.root, new Vector3(-2.2f, 0f, -3f), 0f, m, "flag_green");
                        Model(library, poi.root, new Vector3(-4f, 0f, 2.2f), 60f, m, "wheelbarrow");
                    }
                    else
                    {
                        Model(library, poi.root, new Vector3(0f, 0f, 0.4f), 0f, 1f, "table_long_tablecloth_decorated_A", "bench_decorated");
                        Model(library, poi.root, new Vector3(-2.2f, 0f, 0.8f), 0f, 1f, "barrel_large", "pumpkin_orange");
                        Model(library, poi.root, new Vector3(2.3f, 0f, 0.6f), 0f, 1f, "coin_stack_large", "candle_triple");
                    }
                    Model(library, poi.root, new Vector3(1.8f, 0f, -2.2f), 0f, 1f, "lantern_standing", "torch_lit");
                    SpawnMerchantNpc(library, poi.root);
                    break;
                case Kind.Statue:
                {
                    // 高石柱顶上一个发紫光的头骨，周围不断升起紫色光点，地上紫色魔法阵
                    float top = library != null ? 4.4f * library.worldScale * 1.2f : 3.3f;
                    Model(library, poi.root, Vector3.zero, 0f, 1.2f, "pillar", "pillar_decorated");
                    Model(library, poi.root, new Vector3(0f, top, 0f), 0f, 2.4f, "skull");
                    Model(library, poi.root, new Vector3(0f, 0f, 1.4f), 0f, 1f, "plaque_candles", "candle_triple");
                    Model(library, poi.root, new Vector3(-1.2f, 0f, 0.6f), 40f, 1f, "skull", "rubble_half");
                    Color purple = new Color(0.75f, 0.35f, 1f, 0.6f);
                    poi.fx.Add(Vfx.CreateGlowOrb(poi.root, new Vector3(0f, top + 0.5f, 0f), 2.2f, purple));
                    poi.fx.Add(Vfx.CreateMagicCircle(poi.root, poi.radius * 0.95f, new Color(0.7f, 0.35f, 1f, 0.75f)));
                    poi.fx.Add(Vfx.CreateBubbles(poi.root, new Color(0.75f, 0.4f, 1f), poi.radius * 0.8f).gameObject);
                    break;
                }
                case Kind.BossAltar:
                    // 骷髅王的棺材：一口华丽的棺材横在中间（骷髅王就是从这里爬出来的），
                    // 四角立着挂头骨的木桩，周围一圈蜡烛、骨头和头骨，上方一团红光，地上红色魔法阵
                    Model(library, poi.root, new Vector3(0f, 0f, 0f), 90f, 1.5f, "coffin_decorated", "coffin");
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (45f + i * 90f) * Mathf.Deg2Rad;
                        Model(library, poi.root, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3.1f, i * 90f, 1.2f, "post_skull", "skull");
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i * 60f + 15f) * Mathf.Deg2Rad;
                        Model(library, poi.root, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 2.1f, i * 60f,
                              i % 2 == 0 ? 1f : 0.9f, i % 2 == 0 ? "candle_triple" : "candle_melted", "candle");
                    }
                    Model(library, poi.root, new Vector3(-1.3f, 0f, -3.6f), 70f, 1f, "ribcage", "bone_A");
                    Model(library, poi.root, new Vector3(1.6f, 0f, 3.4f), 20f, 1f, "bone_B", "bone_A");
                    Model(library, poi.root, new Vector3(2.2f, 0f, -2.6f), -30f, 1.3f, "skull", "bone_C");
                    poi.fx.Add(Vfx.CreateGlowOrb(poi.root, new Vector3(0f, 2.6f, 0f), 2.6f, new Color(1f, 0.2f, 0.25f, 0.55f)));
                    poi.fx.Add(Vfx.CreateMagicCircle(poi.root, poi.radius * 0.95f, new Color(1f, 0.2f, 0.25f, 0.75f)));
                    break;
                case Kind.Chest:
                    if (library != null && library.chest != null)
                    {
                        var go = Instantiate(library.chest, poi.root);
                        go.transform.localScale = Vector3.one * library.worldScale * 1.3f;
                        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                    }
                    else
                    {
                        Prims.Create(PrimitiveType.Cube, new Color(1f, 0.8f, 0.3f), new Vector3(1.2f, 0.8f, 0.8f), poi.root, "Chest", false)
                            .transform.localPosition = new Vector3(0f, 0.4f, 0f);
                    }
                    break;
            }

            poi.ring = Vfx.CreateGroundDecal(poi.root, poi.radius, new Color(color.r, color.g, color.b, 0.85f), true);
            var fill = Vfx.CreateGroundDecal(poi.root, poi.radius, new Color(color.r, color.g, color.b, 0.5f), false);
            poi.fill = fill.transform;
            poi.fill.localScale = Vector3.zero;

            var lightGo = new GameObject("PoiLight");
            lightGo.transform.SetParent(poi.root, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            poi.light = lightGo.AddComponent<Light>();
            poi.light.type = LightType.Point;
            poi.light.color = color;
            poi.light.range = poi.radius * 2.6f;
            poi.light.intensity = 2f;
            poi.light.shadows = LightShadows.None;
        }

        static void Model(ModelLibrary library, Transform parent, Vector3 local, float yaw, float extraScale, params string[] names)
        {
            if (library == null) return;
            GameObject prefab = null;
            foreach (var n in names)
            {
                prefab = FindPart(library, n);
                if (prefab != null) break;
            }
            if (prefab == null) return;
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * library.worldScale * extraScale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        static GameObject FindPart(ModelLibrary library, string name)
        {
            foreach (var p in library.graveyardParts) if (p != null && p.name == name) return p;
            foreach (var p in library.dungeonParts) if (p != null && p.name == name) return p;
            return null;
        }

        /// <summary>柜台后面站一个友善的骷髅法师当商人（只播待机动作，不参与战斗）。</summary>
        static void SpawnMerchantNpc(ModelLibrary library, Transform parent)
        {
            var entry = library != null ? library.Find("skeleton_mage") : null;
            if (entry == null) return;
            var npc = ModelLibrary.Spawn(entry, parent);
            // 站在摊位前面，面朝走过来的玩家（地图中心方向）
            npc.transform.localPosition = new Vector3(0.8f, 0f, 1.6f);
            npc.transform.localRotation = Quaternion.Euler(0f, entry.yaw, 0f);
            var animator = npc.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                if (library.skeletonController != null) animator.runtimeAnimatorController = library.skeletonController;
                animator.Play("Idle", 0, 0f);
            }
        }

        // ======================================================================
        // 每帧：发现、读条、营地
        // ======================================================================

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;

            if (gm.Current == GameManager.State.Shop)
            {
                HandlePanelInput();
                return;
            }
            if (!gm.IsPlaying) return;

            Vector3 player = gm.Player.position;
            player.y = 0f;
            float dt = Time.deltaTime;

            foreach (var poi in pois)
            {
                float distance = Vector3.Distance(player, poi.position);
                if (!poi.discovered && distance < 32f)
                {
                    poi.discovered = true;
                    HUD.Toast($"发现了{Names[poi.kind]}");
                }

                // 灯光轻轻呼吸，用过的地点变暗
                if (poi.light != null)
                    poi.light.intensity = poi.used ? 0.4f : 1.6f + Mathf.Sin(Time.time * 2.5f + poi.position.x) * 0.5f;

                if (poi.kind == Kind.Camp) { UpdateCamp(poi, distance); continue; }
                if (poi.kind == Kind.BossAltar && !poi.used && bossSpawnedCheck())
                {
                    poi.used = true; // 到点骷髅王自己出来了，祭坛熄灭
                    Tint(poi, new Color(0.5f, 0.3f, 0.3f, 0.4f));
                }
                if (poi.used) continue;

                bool inside = distance < poi.radius;
                if (!inside) poi.needExit = false;

                if (inside && !poi.needExit)
                {
                    if (poi.kind == Kind.Chest && RunWallet.Souls < NextChestPrice)
                    {
                        poi.needExit = true;
                        HUD.Toast($"魂火不足：开这个宝箱要 {NextChestPrice}");
                    }
                    else
                    {
                        poi.progress += dt / HoldTime(poi.kind);
                    }
                }
                else
                {
                    poi.progress = Mathf.Max(0f, poi.progress - dt * 2f);
                }

                if (poi.fill != null) poi.fill.localScale = Vector3.one * poi.radius * 2f * poi.progress;
                if (poi.progress >= 1f)
                {
                    poi.progress = 0f;
                    poi.needExit = true;
                    Activate(poi);
                }
            }
        }

        EnemySpawner spawnerCache;

        bool bossSpawnedCheck()
        {
            if (spawnerCache == null) spawnerCache = FindAnyObjectByType<EnemySpawner>();
            return spawnerCache != null && spawnerCache.BossSpawned;
        }

        static float HoldTime(Kind kind) =>
            kind == Kind.Merchant ? 0.6f : kind == Kind.Chest ? 1f : kind == Kind.BossAltar ? 3f : 2f;

        void UpdateCamp(Poi poi, float distance)
        {
            if (poi.used) return;
            if (!poi.campTriggered)
            {
                if (distance < 11f) TriggerCamp(poi);
                return;
            }
            // 营地敌人在击杀时从名单里移除（见 OnEnemyKilled）；对象池复用不会误判
            poi.campEnemies.RemoveAll(e => e == null);
            if (poi.campEnemies.Count == 0)
            {
                poi.used = true;
                int reward = Mathf.RoundToInt(20 * RunWallet.RewardMultiplier);
                var pickups = FindAnyObjectByType<PickupManager>();
                if (pickups != null)
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * 2.5f;
                        pickups.SpawnSoul(poi.position + new Vector3(o.x, 0f, o.y), Mathf.Max(1, reward / 10));
                    }
                Vfx.Ring(poi.position, Colors[Kind.Camp], 1f, 8f, 0.6f);
                HUD.Toast($"营地已清除！魂火 +{reward}");
                Tint(poi, new Color(0.5f, 0.5f, 0.5f, 0.4f));
            }
        }

        /// <summary>营地被惊动：一只精英 + 一圈小怪从地里钻出来。</summary>
        void TriggerCamp(Poi poi)
        {
            poi.campTriggered = true;
            var spawner = FindAnyObjectByType<EnemySpawner>();
            if (spawner == null || spawner.Waves == null) { poi.used = true; return; }
            WaveTable waves = spawner.Waves;

            if (waves.eliteEnemy != null)
            {
                var elite = spawner.SpawnAt(waves.eliteEnemy, poi.position, true);
                if (elite != null) poi.campEnemies.Add(elite);
            }
            EnemyData minion = null;
            foreach (var entry in waves.entries) if (entry.enemy != null) { minion = entry.enemy; break; }
            if (minion != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    var e = spawner.SpawnAt(minion, poi.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3f, false);
                    if (e != null) poi.campEnemies.Add(e);
                }
            }
            CameraFollow.Shake(0.2f, 0.3f);
            HUD.Toast("营地被惊动了！清空营地有奖励");
        }

        void OnEnemyKilled(Enemy enemy)
        {
            foreach (var poi in pois)
                if (poi.kind == Kind.Camp && poi.campTriggered) poi.campEnemies.Remove(enemy);
        }

        // ======================================================================
        // 激活
        // ======================================================================

        void Activate(Poi poi)
        {
            var gm = GameManager.Instance;
            activePoi = poi;
            switch (poi.kind)
            {
                case Kind.Altar:
                    altarChoices[0] = RandomItem(null);
                    altarChoices[1] = RandomItem(altarChoices[0]);
                    panel = Panel.Altar;
                    gm.EnterShop();
                    Sfx.Chest();
                    break;

                case Kind.Merchant:
                    if (offers.Count == 0) RollOffers();
                    panel = Panel.Shop;
                    gm.EnterShop();
                    Sfx.Pickup();
                    break;

                case Kind.Statue:
                    poi.used = true;
                    RunWallet.AddCurse();
                    Vfx.Ring(poi.position, Colors[Kind.Statue], 0.5f, 10f, 0.7f);
                    Vfx.Burst(poi.position + Vector3.up, Colors[Kind.Statue], 50, 7f, 0.3f, 0.8f, true);
                    Vfx.Flash(poi.position + Vector3.up * 2f, Colors[Kind.Statue], 12f, 5f, 0.4f);
                    CameraFollow.Shake(0.3f, 0.3f);
                    Sfx.Ultimate();
                    HUD.Toast($"诅咒加深（{RunWallet.Curse} 层）：敌人更强，经验和魂火更多");
                    Tint(poi, new Color(0.5f, 0.3f, 0.6f, 0.4f));
                    break;

                case Kind.BossAltar:
                {
                    var spawner = FindAnyObjectByType<EnemySpawner>();
                    poi.used = true;
                    Tint(poi, new Color(0.5f, 0.3f, 0.3f, 0.4f));
                    if (spawner == null || !spawner.SummonBoss(poi.position + (gm.Player.position - poi.position).normalized * 2f))
                    {
                        HUD.Toast("骷髅王已经出现了");
                        break;
                    }
                    Vfx.Ring(poi.position, Colors[Kind.BossAltar], 0.5f, 12f, 0.8f);
                    Vfx.Flash(poi.position + Vector3.up * 3f, Colors[Kind.BossAltar], 16f, 6f, 0.5f);
                    CameraFollow.Shake(0.4f, 0.5f);
                    Sfx.Ultimate();
                    int bonus = Mathf.RoundToInt(EnemySpawner.EarlyBossBonus * 100f);
                    HUD.Toast(bonus > 0 ? $"你召唤了骷髅王！打败它胜利金币 +{bonus}%" : "你召唤了骷髅王！");
                    break;
                }

                case Kind.Chest:
                    int price = NextChestPrice;
                    if (!RunWallet.TrySpend(price)) return;
                    poi.used = true;
                    chestsOpened++;
                    HitEffects.Pillar(poi.position);
                    Sfx.Chest();
                    HUD.Toast(UpgradeManager.Instance != null ? UpgradeManager.Instance.OpenChest() : "宝箱是空的");
                    Tint(poi, new Color(0.5f, 0.5f, 0.5f, 0.4f));
                    if (poi.root != null)
                        foreach (var r in poi.root.GetComponentsInChildren<Renderer>())
                            if (r != poi.ring && r.transform != poi.fill) r.enabled = false;
                    break;
            }
        }

        static PlayerItems.ItemDef RandomItem(PlayerItems.ItemDef except)
        {
            for (int i = 0; i < 20; i++)
            {
                var item = PlayerItems.All[Random.Range(0, PlayerItems.All.Length)];
                if (item != except) return item;
            }
            return PlayerItems.All[0];
        }

        void RollOffers()
        {
            offers.Clear();
            var first = RandomItem(null);
            var second = RandomItem(first);
            PlayerItems.ItemDef third;
            do { third = RandomItem(first); } while (third == second && PlayerItems.All.Length > 2);
            foreach (var item in new[] { first, second, third })
                offers.Add(new Offer { item = item, price = itemBasePrice + 4 * itemsBought, sold = false });
        }

        void ClosePanel()
        {
            if (panel == Panel.Altar && activePoi != null)
            {
                activePoi.used = true;
                Tint(activePoi, new Color(0.5f, 0.5f, 0.5f, 0.4f));
            }
            panel = Panel.None;
            activePoi = null;
            GameManager.Instance?.ExitShop();
        }

        void ChooseAltar(int index)
        {
            var items = PlayerItems.Current;
            if (items == null || index < 0 || index > 1) return;
            items.Add(altarChoices[index], 2);
            HUD.Toast($"祭坛赐予：{altarChoices[index].name} ×2");
            if (GameManager.Instance != null && GameManager.Instance.Player != null)
                Vfx.Burst(GameManager.Instance.Player.position + Vector3.up, altarChoices[index].color, 30, 5f, 0.25f, 0.7f, true);
            ClosePanel();
        }

        void Buy(int index)
        {
            if (index < 0 || index >= offers.Count) return;
            Offer offer = offers[index];
            if (offer.sold) return;
            if (!RunWallet.TrySpend(offer.price)) { HUD.Toast("魂火不足"); return; }
            PlayerItems.Current?.Add(offer.item, 1);
            offer.sold = true;
            offers[index] = offer;
            itemsBought++;
            Sfx.Pickup();
            HUD.Toast($"买下了 {offer.item.name}");
        }

        void BuyHeal()
        {
            var hp = GameManager.Instance != null ? GameManager.Instance.PlayerHealth : null;
            if (hp == null) return;
            if (!RunWallet.TrySpend(healPrice)) { HUD.Toast("魂火不足"); return; }
            hp.Heal(hp.maxHealth * 0.5f);
            Sfx.Pickup();
        }

        void Reroll()
        {
            if (!RunWallet.TrySpend(rerollPrice)) { HUD.Toast("魂火不足"); return; }
            RollOffers();
        }

        void HandlePanelInput()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) { ClosePanel(); return; }
            if (panel == Panel.Altar)
            {
                if (k.digit1Key.wasPressedThisFrame) ChooseAltar(0);
                else if (k.digit2Key.wasPressedThisFrame) ChooseAltar(1);
            }
            else if (panel == Panel.Shop)
            {
                if (k.digit1Key.wasPressedThisFrame) Buy(0);
                else if (k.digit2Key.wasPressedThisFrame) Buy(1);
                else if (k.digit3Key.wasPressedThisFrame) Buy(2);
                else if (k.digit4Key.wasPressedThisFrame) BuyHeal();
                else if (k.rKey.wasPressedThisFrame) Reroll();
            }
        }

        static void Tint(Poi poi, Color color)
        {
            if (poi.ring != null) Vfx.Tint(poi.ring, color);
            if (poi.fill != null) poi.fill.localScale = Vector3.zero;
            // 变灰 = 已使用：关掉水晶、光柱、魔法阵等特效；恢复颜色时（重开一局）再打开
            bool active = color.a > 0.6f;
            foreach (var go in poi.fx) if (go != null) go.SetActive(active);
        }

        void ResetAll()
        {
            foreach (var poi in pois)
            {
                poi.used = poi.discovered = poi.needExit = poi.campTriggered = false;
                if (poi.kind == Kind.BossAltar) poi.discovered = true;
                poi.progress = 0f;
                poi.campEnemies.Clear();
                Color c = Colors[poi.kind];
                Tint(poi, new Color(c.r, c.g, c.b, 0.85f));
                if (poi.root != null)
                    foreach (var r in poi.root.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            }
            offers.Clear();
            chestsOpened = itemsBought = 0;
            panel = Panel.None;
            activePoi = null;
        }

        // ======================================================================
        // 界面：地点提示、商店/祭坛面板、小地图
        // ======================================================================

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Current == GameManager.State.CharacterSelect || gm.Player == null) return;
            EnsureStyles();
            UiKit.Begin();
            GUI.depth = -5;

            bool overlay = gm.Current == GameManager.State.LevelUp || gm.Current == GameManager.State.Paused ||
                           gm.Current == GameManager.State.GameOver || gm.Current == GameManager.State.Victory;
            if (gm.IsPlaying) DrawLabels(gm);
            if (!overlay) DrawMinimap(gm);
            if (gm.Current == GameManager.State.Shop)
            {
                if (panelOpened <= 0f) panelOpened = Time.unscaledTime;
                if (panel == Panel.Altar) DrawAltar();
                else if (panel == Panel.Shop) DrawShop();
            }
            else panelOpened = 0f;
        }

        void DrawLabels(GameManager gm)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 player = gm.Player.position;
            float k = UiKit.Scale;
            foreach (var poi in pois)
            {
                float dist = Vector3.Distance(player, poi.position);
                if (dist > 16f) continue;
                Vector3 screen = cam.WorldToScreenPoint(poi.position + Vector3.up * 3.2f);
                if (screen.z < 0f) continue;
                Vector2 p = new Vector2(screen.x / k, (Screen.height - screen.y) / k);
                float alpha = Mathf.Clamp01((16f - dist) / 3f);
                string hint = poi.used ? "已使用" : Hint(poi);
                Color c = poi.used ? new Color(0.6f, 0.6f, 0.6f) : Colors[poi.kind];

                float w = Mathf.Max(label.CalcSize(new GUIContent(Names[poi.kind])).x,
                                    small.CalcSize(new GUIContent(hint)).x) + 40f;
                Rect r = new Rect(p.x - w / 2f, p.y - 40f, w, 66f);
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                UiKit.Panel(r, UiKit.Plum, 16f);
                UiKit.Flat(new Rect(r.x + 12, r.y + 8, 8, 8), c, 4f);
                UiKit.Text(new Rect(r.x, r.y + 4, r.width, 30), Names[poi.kind], label, c, 2f);
                UiKit.Text(new Rect(r.x, r.y + 34, r.width, 24), hint, small, new Color(1f, 1f, 1f, 0.85f), 1.5f);
                // 小三角指向地点
                UiKit.Flat(new Rect(p.x - 7, r.yMax - 4, 14, 10), UiKit.Ink, 4f);
                GUI.color = old;
            }
        }

        string Hint(Poi poi)
        {
            switch (poi.kind)
            {
                case Kind.Altar: return "站上去 2 秒：二选一道具（2 层）";
                case Kind.Camp: return poi.campTriggered ? $"剩余敌人 {poi.campEnemies.Count}" : "靠近会惊动精英，清空有奖励";
                case Kind.Merchant: return "站上去打开商店";
                case Kind.Statue: return "站上去 2 秒：敌人变强，奖励变多";
                case Kind.BossAltar:
                {
                    var spawner = FindAnyObjectByType<EnemySpawner>();
                    if (spawner != null && spawner.BossSpawned) return "骷髅王已经出现了";
                    int early = spawner != null && spawner.Waves != null
                        ? Mathf.RoundToInt(Mathf.Clamp01(spawner.SecondsUntilBoss / (spawner.Waves.bossMinute * 60f)) * 150f) : 0;
                    return $"站上去 3 秒召唤骷髅王（还没出场的 Boss 会一起出来）：胜利金币 +{early}%";
                }
                default: return $"站上去 1 秒打开：魂火 {NextChestPrice}";
            }
        }

        float PanelPop => UiKit.EaseOutBack((Time.unscaledTime - panelOpened) / 0.3f);

        void Ribbon(Rect r, string text, Color color)
        {
            UiKit.Panel(r, color, 24f);
            UiKit.Text(r, text, title, Color.white, 3f);
        }

        /// <summary>羊皮纸道具卡（祭坛和商店共用）。</summary>
        void ItemCard(Rect card, PlayerItems.ItemDef item, string name, string footer, bool dim, int index)
        {
            bool hover = !dim && card.Contains(Event.current.mousePosition);
            Color frame = dim ? new Color(0.5f, 0.48f, 0.52f) : (hover ? Color.Lerp(item.color, Color.white, 0.25f) : item.color);
            UiKit.BeginPop(card.center, PanelPop * (hover ? 1.04f : 1f));
            UiKit.Panel(card, frame, 22f, true, hover ? 16f : 10f);
            Rect inner = new Rect(card.x + 10, card.y + 10, card.width - 20, card.height - 20);
            UiKit.Inset(inner, dim ? new Color(0.75f, 0.72f, 0.7f) : UiKit.Parchment, 16f);
            Rect icon = new Rect(card.center.x - 42, inner.y + 16, 84, 84);
            UiKit.Circle(icon, new Color(0.2f, 0.17f, 0.22f));
            if (!IconStudio.Draw(new Rect(icon.x - 10, icon.y - 14, icon.width + 20, icon.width + 20), IconStudio.IdForItem(item)))
            {
                UiKit.Circle(icon, dim ? Color.gray : item.color);
                UiKit.Text(icon, UiKit.Glyph(item.name), title, Color.white, 2.5f);
            }
            UiKit.Text(new Rect(inner.x, icon.yMax + 10, inner.width, 36), name, cardTitle, UiKit.Brown, 0f);
            GUI.Label(new Rect(inner.x + 16, icon.yMax + 50, inner.width - 32, 60), $"每层：{item.perStack}", text);
            UiKit.Text(new Rect(inner.x, inner.yMax - 70, inner.width, 30), footer, price, Color.white, 2f);
            UiKit.KeyCap(new Rect(card.center.x - 18, card.yMax - 22, 36, 34), (index + 1).ToString(), key);
            UiKit.EndPop();
        }

        void DrawAltar()
        {
            UiKit.Fill(new Rect(0, 0, UiKit.W, UiKit.H), new Color(0.05f, 0.02f, 0.08f, 0.62f));
            UiKit.Vignette(new Color(0f, 0f, 0f, 0.5f));
            UiKit.Spooky(0.6f);
            float W = UiKit.W, H = UiKit.H;
            Ribbon(new Rect(W / 2f - 240, H * 0.14f, 480, 76), "祭坛：选择一份赐福", Colors[Kind.Altar]);

            float w = 290, h = 340, gap = 40, x = W / 2f - w - gap / 2f, y = H * 0.14f + 120;
            for (int i = 0; i < 2; i++)
            {
                var item = altarChoices[i];
                if (item == null) continue;
                Rect card = new Rect(x + i * (w + gap), y, w, h);
                ItemCard(card, item, $"{item.name} ×2", "免费 · 两层", false, i);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) { ChooseAltar(i); return; }
            }
            if (UiKit.Button(new Rect(W / 2f - 150, y + h + 40, 300, 56), "放弃  Esc / E", UiKit.PlumLight, button))
                ClosePanel();
        }

        void DrawShop()
        {
            UiKit.Fill(new Rect(0, 0, UiKit.W, UiKit.H), new Color(0.05f, 0.02f, 0.08f, 0.62f));
            UiKit.Vignette(new Color(0f, 0f, 0f, 0.5f));
            UiKit.Spooky(0.6f);
            float W = UiKit.W, H = UiKit.H;
            Ribbon(new Rect(W / 2f - 200, H * 0.12f, 400, 76), "骷髅商人", Colors[Kind.Merchant]);

            // 魂火余额
            Rect wallet = new Rect(W / 2f - 110, H * 0.12f + 92, 220, 46);
            UiKit.Panel(wallet, UiKit.Plum, 16f);
            UiKit.Circle(new Rect(wallet.x - 8, wallet.y - 4, 54, 54), UiKit.Soul);
            UiKit.Text(new Rect(wallet.x - 8, wallet.y - 4, 54, 54), "魂", label, UiKit.Ink, 0f);
            UiKit.Text(new Rect(wallet.x + 40, wallet.y, wallet.width - 50, wallet.height), $"{RunWallet.Souls}", title, UiKit.Soul, 2.5f);

            float w = 270, h = 340, gap = 30, total = w * 3 + gap * 2;
            float x = W / 2f - total / 2f, y = wallet.yMax + 30;
            for (int i = 0; i < offers.Count; i++)
            {
                Offer o = offers[i];
                Rect card = new Rect(x + i * (w + gap), y, w, h);
                bool afford = RunWallet.Souls >= o.price;
                string footer = o.sold ? "已售出" : afford ? $"<color=#70F0FF>{o.price} 魂火</color>" : $"<color=#FF8080>{o.price} 魂火</color>";
                ItemCard(card, o.item, o.item.name, footer, o.sold, i);
                if (!o.sold && GUI.Button(card, GUIContent.none, GUIStyle.none)) Buy(i);
            }

            float by = y + h + 40, bw = 290, bh = 58, bx = W / 2f - bw * 1.5f - 24;
            if (UiKit.Button(new Rect(bx, by, bw, bh), $"回血一半  4 · {healPrice} 魂火", UiKit.Hp, button)) BuyHeal();
            if (UiKit.Button(new Rect(bx + bw + 24, by, bw, bh), $"刷新货架  R · {rerollPrice} 魂火", UiKit.Stone, button)) Reroll();
            if (UiKit.Button(new Rect(bx + (bw + 24) * 2, by, bw, bh), "离开  Esc / E", UiKit.PlumLight, button)) ClosePanel();
        }

        /// <summary>右上角小地图：圆角面板、地点圆点（没去过显示「?」）、主角箭头、Boss。</summary>
        void DrawMinimap(GameManager gm)
        {
            float worldHalf = GameBootstrap.ArenaHalf + 5f;
            float size = MapSize;
            Rect frame = new Rect(UiKit.W - size - 14f, MapTop, size, size);
            UiKit.Panel(frame, UiKit.Plum, 22f);
            Rect map = new Rect(frame.x + 10, frame.y + 10, size - 20, size - 20);
            UiKit.Flat(map, new Color(0.16f, 0.13f, 0.2f), 14f);
            // 场地中心的小圈和十字路
            UiKit.Flat(new Rect(map.center.x - 1, map.y + 6, 2, map.height - 12), new Color(1f, 1f, 1f, 0.07f), 1f);
            UiKit.Flat(new Rect(map.x + 6, map.center.y - 1, map.width - 12, 2), new Color(1f, 1f, 1f, 0.07f), 1f);

            float inner = map.width;
            Vector2 ToMap(Vector3 w) => new Vector2(
                map.x + Mathf.Clamp01(w.x / worldHalf * 0.5f + 0.5f) * inner,
                map.y + Mathf.Clamp01(0.5f - w.z / worldHalf * 0.5f) * inner);

            foreach (var poi in pois)
            {
                Vector2 p = ToMap(poi.position);
                if (!poi.discovered)
                {
                    UiKit.Text(new Rect(p.x - 10, p.y - 12, 20, 24), "?", small, new Color(1f, 1f, 1f, 0.6f), 1.5f);
                    continue;
                }
                Color c = poi.used ? new Color(0.45f, 0.45f, 0.45f) : Colors[poi.kind];
                UiKit.Circle(new Rect(p.x - 8, p.y - 8, 16, 16), c, false);
            }

            var enemies = EnemyManager.Instance;
            if (enemies != null && enemies.Boss != null && enemies.Boss.IsAlive)
            {
                Vector2 b = ToMap(enemies.Boss.transform.position);
                float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f);
                UiKit.Circle(new Rect(b.x - 10 * pulse, b.y - 10 * pulse, 20 * pulse, 20 * pulse), new Color(1f, 0.2f, 0.25f), false);
            }

            Vector2 me = ToMap(gm.Player.position);
            UiKit.Circle(new Rect(me.x - 8, me.y - 8, 16, 16), Color.white, false);
        }

        void EnsureStyles()
        {
            if (title != null) return;
            title = UiKit.Style(32, TextAnchor.MiddleCenter, Color.white);
            text = UiKit.Style(18, TextAnchor.UpperCenter, UiKit.Brown, false, true);
            small = UiKit.Style(15, TextAnchor.MiddleCenter, Color.white);
            label = UiKit.Style(21, TextAnchor.MiddleCenter, Color.white);
            center = UiKit.Style(17, TextAnchor.MiddleCenter, Color.white);
            cardTitle = UiKit.Style(26, TextAnchor.MiddleCenter, UiKit.Brown);
            button = UiKit.Style(21, TextAnchor.MiddleCenter, Color.white);
            key = UiKit.Style(18, TextAnchor.MiddleCenter, UiKit.Ink);
            price = UiKit.Style(22, TextAnchor.MiddleCenter, Color.white);
        }
    }
}
