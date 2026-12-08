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
        public enum Kind { Altar, Camp, Merchant, Statue, Chest }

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
        public int altars = 2;
        public int camps = 2;
        public int merchants = 1;
        public int statues = 1;
        public int chests = 3;
        [Tooltip("任意两个地点之间至少隔多远（米）")]
        public float minSpacing = 30f;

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
        GUIStyle title, text, small, label, center;

        static readonly Dictionary<Kind, Color> Colors = new Dictionary<Kind, Color>
        {
            { Kind.Altar, new Color(1f, 0.82f, 0.35f) },
            { Kind.Camp, new Color(1f, 0.3f, 0.25f) },
            { Kind.Merchant, new Color(0.45f, 1f, 0.55f) },
            { Kind.Statue, new Color(0.75f, 0.4f, 1f) },
            { Kind.Chest, new Color(1f, 0.92f, 0.4f) },
        };

        static readonly Dictionary<Kind, string> Names = new Dictionary<Kind, string>
        {
            { Kind.Altar, "祭坛" }, { Kind.Camp, "精英营地" }, { Kind.Merchant, "骷髅商人" },
            { Kind.Statue, "诅咒雕像" }, { Kind.Chest, "魂火宝箱" },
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
            Place(Kind.Merchant, merchants, 24f, 46f, 4f);
            Place(Kind.Altar, altars, 22f, 80f, 3.5f);
            Place(Kind.Statue, statues, 35f, 80f, 3f);
            Place(Kind.Camp, camps, 55f, 85f, 6f);
            Place(Kind.Chest, chests, 20f, 86f, 2.5f);
        }

        void Place(Kind kind, int count, float rMin, float rMax, float radius)
        {
            for (int i = 0; i < count; i++)
            {
                if (!FindSpot(rMin, rMax, radius + 1.5f, out Vector3 p)) continue;
                var poi = new Poi { kind = kind, position = p, radius = radius };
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

        static float HoldTime(Kind kind) =>
            kind == Kind.Merchant ? 0.6f : kind == Kind.Chest ? 1f : 2f;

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
            GUI.depth = -5;

            if (gm.IsPlaying || gm.Current == GameManager.State.Shop) DrawLabels(gm);
            DrawMinimap(gm);
            if (gm.Current == GameManager.State.Shop)
            {
                if (panel == Panel.Altar) DrawAltar();
                else if (panel == Panel.Shop) DrawShop();
            }
        }

        void DrawLabels(GameManager gm)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 player = gm.Player.position;
            foreach (var poi in pois)
            {
                if (Vector3.Distance(player, poi.position) > 16f) continue;
                Vector3 screen = cam.WorldToScreenPoint(poi.position + Vector3.up * 3.2f);
                if (screen.z < 0f) continue;
                string hint = poi.used ? "（已使用）" : Hint(poi);
                var rect = new Rect(screen.x - 160f, Screen.height - screen.y - 24f, 320f, 48f);
                Color c = Colors[poi.kind];
                label.normal.textColor = poi.used ? Color.gray : c;
                GUI.Label(rect, $"{Names[poi.kind]}\n<size=14><color=#DDDDDD>{hint}</color></size>", label);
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
                default: return $"站上去 1 秒打开：魂火 {NextChestPrice}";
            }
        }

        void DrawAltar()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.5f));
            GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 50), "祭坛：选择一份赐福", title);
            float w = 260, h = 170, gap = 30, x = Screen.width / 2f - w - gap / 2f, y = Screen.height * 0.2f + 70;
            for (int i = 0; i < 2; i++)
            {
                var item = altarChoices[i];
                if (item == null) continue;
                Rect card = new Rect(x + i * (w + gap), y, w, h);
                if (GUI.Button(card, GUIContent.none)) { ChooseAltar(i); return; }
                Fill(new Rect(card.x, card.y, card.width, 8), item.color);
                GUI.Label(new Rect(card.x + 16, card.y + 20, w - 32, 34), $"{item.name} ×2", title);
                GUI.Label(new Rect(card.x + 16, card.y + 64, w - 32, 60), $"每层：{item.perStack}", text);
                GUI.Label(new Rect(card.x, card.y + h - 32, w, 24), $"按 {i + 1}", center);
            }
            GUI.Label(new Rect(0, y + h + 20, Screen.width, 24), "Esc / E 放弃（祭坛会消失）", center);
        }

        void DrawShop()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.5f));
            GUI.Label(new Rect(0, Screen.height * 0.16f, Screen.width, 50), $"骷髅商人      <color=#70F0FF>魂火 {RunWallet.Souls}</color>", title);
            float w = 230, h = 180, gap = 24, total = w * 3 + gap * 2;
            float x = Screen.width / 2f - total / 2f, y = Screen.height * 0.16f + 70;
            for (int i = 0; i < offers.Count; i++)
            {
                Offer o = offers[i];
                Rect card = new Rect(x + i * (w + gap), y, w, h);
                GUI.enabled = !o.sold;
                if (GUI.Button(card, GUIContent.none)) Buy(i);
                GUI.enabled = true;
                Fill(new Rect(card.x, card.y, card.width, 8), o.sold ? Color.gray : o.item.color);
                GUI.Label(new Rect(card.x + 14, card.y + 18, w - 28, 34), o.item.name, title);
                GUI.Label(new Rect(card.x + 14, card.y + 60, w - 28, 60), $"每层：{o.item.perStack}", text);
                GUI.Label(new Rect(card.x, card.y + h - 34, w, 26),
                    o.sold ? "已售出" : $"<color=#70F0FF>{o.price} 魂火</color>   按 {i + 1}", center);
            }

            float by = y + h + 24, bw = 220, bh = 40, bx = Screen.width / 2f - bw * 1.5f - 20;
            if (GUI.Button(new Rect(bx, by, bw, bh), $"回复一半生命（4）  {healPrice} 魂火")) BuyHeal();
            if (GUI.Button(new Rect(bx + bw + 20, by, bw, bh), $"刷新货架（R）  {rerollPrice} 魂火")) Reroll();
            if (GUI.Button(new Rect(bx + (bw + 20) * 2, by, bw, bh), "离开（Esc / E）")) ClosePanel();
        }

        /// <summary>右上角小地图：场地边框、地点图标（没去过显示「?」）、主角、精英和 Boss。</summary>
        void DrawMinimap(GameManager gm)
        {
            const float size = 170f, worldHalf = 100f;
            Rect map = new Rect(Screen.width - size - 16f, 30f, size, size);
            Fill(new Rect(map.x - 2, map.y - 2, map.width + 4, map.height + 4), new Color(0f, 0f, 0f, 0.7f));
            Fill(map, new Color(0.12f, 0.1f, 0.14f, 0.75f));

            Vector2 ToMap(Vector3 w) => new Vector2(
                map.x + (w.x / worldHalf * 0.5f + 0.5f) * size,
                map.y + (0.5f - w.z / worldHalf * 0.5f) * size);

            foreach (var poi in pois)
            {
                Vector2 p = ToMap(poi.position);
                if (!poi.discovered)
                {
                    GUI.Label(new Rect(p.x - 8, p.y - 10, 16, 20), "?", small);
                    continue;
                }
                Color c = poi.used ? new Color(0.45f, 0.45f, 0.45f) : Colors[poi.kind];
                Fill(new Rect(p.x - 5, p.y - 5, 10, 10), Color.black);
                Fill(new Rect(p.x - 4, p.y - 4, 8, 8), c);
            }

            // 精英和 Boss
            var enemies = EnemyManager.Instance;
            if (enemies != null && enemies.Boss != null && enemies.Boss.IsAlive)
            {
                Vector2 b = ToMap(enemies.Boss.transform.position);
                Fill(new Rect(b.x - 6, b.y - 6, 12, 12), new Color(1f, 0.15f, 0.15f));
            }

            Vector2 me = ToMap(gm.Player.position);
            Fill(new Rect(me.x - 4, me.y - 4, 8, 8), Color.black);
            Fill(new Rect(me.x - 3, me.y - 3, 6, 6), Color.white);
        }

        void EnsureStyles()
        {
            if (title != null) return;
            title = Make(24, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.alignment = TextAnchor.MiddleCenter;
            text = Make(17, TextAnchor.UpperLeft, FontStyle.Normal);
            text.wordWrap = true;
            small = Make(14, TextAnchor.MiddleCenter, FontStyle.Bold);
            small.normal.textColor = new Color(0.8f, 0.8f, 0.85f);
            label = Make(18, TextAnchor.MiddleCenter, FontStyle.Bold);
            center = Make(16, TextAnchor.MiddleCenter, FontStyle.Normal);
        }

        static GUIStyle Make(int size, TextAnchor anchor, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = fontStyle, richText = true };
            style.normal.textColor = Color.white;
            return style;
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
