using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 用 KayKit 地牢模型搭场景：
    /// 1. 地板：主体是石砖，用噪声铺出成片的泥地，偶尔点缀碎石砖和铁栅格，避免一眼看出重复；
    /// 2. 四周围墙；
    /// 3. 「小场景」：废墟神龛、火把营地、宴席残局、宝藏堆、碎石废墟，按网格错落分布，大多带暖色火光；
    /// 4. 零星小杂物（瓶子、蜡烛、碎石）。
    /// 道具都没有碰撞，只做装饰。最后合并网格。
    /// </summary>
    public static class DungeonBuilder
    {
        static ModelLibrary library;
        static float scale;
        static Transform root;
        static Dictionary<string, GameObject> parts;
        static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();

        public static void Build(ModelLibrary lib, float groundSize, int clutterCount)
        {
            library = lib;
            scale = lib.worldScale;
            root = new GameObject("Dungeon").transform;
            parts = new Dictionary<string, GameObject>();
            foreach (var p in lib.dungeonParts)
                if (p != null) parts[p.name] = p;

            float edge = BuildFloor(groundSize);
            BuildStains(edge);
            BuildWalls(edge);
            BuildSetPieces(edge);
            BuildClutter(edge, Mathf.Max(clutterCount, 260));

            StaticBatchingUtility.Combine(root.gameObject);
        }

        static GameObject Part(string name) =>
            name != null && parts.TryGetValue(name, out var go) ? go : null;

        // ---------------- 地板 ----------------

        static float BuildFloor(float groundSize)
        {
            GameObject main = library.floorTiles.Count > 0 ? library.floorTiles[0] : Part("floor_tile_large");
            if (main == null) return groundSize * 0.5f;

            Bounds mainBounds = Measure(main);
            float tileSize = Mathf.Max(0.5f, Mathf.Max(mainBounds.size.x, mainBounds.size.z));

            // 只用和主地砖一样大的变体，否则会有缝或重叠。
            GameObject dirt = SameSize(Part("floor_dirt_large"), tileSize);
            GameObject dirtRocky = SameSize(Part("floor_dirt_large_rocky"), tileSize);
            GameObject rocks = SameSize(Part("floor_tile_large_rocks"), tileSize);
            GameObject grate = SameSize(Part("floor_tile_big_grate"), tileSize);
            GameObject spikes = SameSize(Part("floor_tile_big_spikes"), tileSize);

            int count = Mathf.CeilToInt(groundSize / tileSize);
            float start = -count * tileSize * 0.5f + tileSize * 0.5f;
            Vector2 seed = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f));

            for (int x = 0; x < count; x++)
            {
                for (int z = 0; z < count; z++)
                {
                    Vector3 center = new Vector3(start + x * tileSize, 0f, start + z * tileSize);
                    float n = Mathf.PerlinNoise(seed.x + x * 0.11f, seed.y + z * 0.11f);
                    float r = Random.value;

                    GameObject prefab = main;
                    if (n > 0.66f && dirt != null) prefab = dirtRocky != null && r < 0.3f ? dirtRocky : dirt;
                    else if (r < 0.025f && rocks != null) prefab = rocks;
                    else if (r < 0.035f && grate != null) prefab = grate;
                    else if (r < 0.045f && spikes != null) prefab = spikes;

                    Quaternion rotation = Quaternion.Euler(0f, 90f * Random.Range(0, 4), 0f);
                    PlaceTile(prefab, center, rotation);
                }
            }
            return count * tileSize * 0.5f;
        }

        static GameObject SameSize(GameObject prefab, float tileSize)
        {
            if (prefab == null) return null;
            Bounds b = Measure(prefab);
            float size = Mathf.Max(b.size.x, b.size.z);
            return Mathf.Abs(size - tileSize) < tileSize * 0.15f ? prefab : null;
        }

        /// <summary>把地砖的中心对齐到 center，上表面对齐到 y=0。</summary>
        static void PlaceTile(GameObject prefab, Vector3 center, Quaternion rotation)
        {
            Bounds b = Measure(prefab);
            Vector3 offset = rotation * new Vector3(-b.center.x, 0f, -b.center.z);
            offset.y = -b.max.y;
            Place(prefab, center + offset, rotation);
        }

        // ---------------- 围墙 ----------------

        static void BuildWalls(float edge)
        {
            GameObject wall = library.wall;
            if (wall == null) return;

            Bounds wallBounds = Measure(wall);
            float wallLength = Mathf.Max(0.5f, wallBounds.size.x);
            int perSide = Mathf.CeilToInt(edge * 2f / wallLength);
            Vector3 pivotFix = new Vector3(wallBounds.center.x, wallBounds.min.y, wallBounds.center.z);
            GameObject[] variants = { wall, wall, wall, Part("wall_cracked"), Part("wall_arched"), Part("wall_window_closed") };

            for (int side = 0; side < 4; side++)
            {
                Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                Quaternion modelRotation = rotation * Quaternion.Euler(0f, 180f, 0f);
                for (int i = 0; i < perSide; i++)
                {
                    GameObject prefab = variants[Random.Range(0, variants.Length)] ?? wall;
                    float along = -edge + wallLength * (i + 0.5f);
                    Vector3 position = rotation * new Vector3(along, 0f, edge) - modelRotation * pivotFix;
                    Place(prefab, position, modelRotation);

                    // 每隔几段墙挂一支火把（光照到墙脚，画面边缘不至于死黑）。
                    if (i % 6 == 3)
                    {
                        Vector3 inward = rotation * new Vector3(along, 0f, edge - 1.2f);
                        Atmosphere.AddTorchLight(root, inward + Vector3.up * 2.5f, Atmosphere.TorchColor, 8f, 2.2f, false);
                    }
                }
            }
        }

        // ---------------- 小场景 ----------------

        delegate void SetPiece(Vector3 origin, Quaternion rotation);

        static void BuildSetPieces(float edge)
        {
            SetPiece[] pieces =
            {
                Shrine, Camp, Camp, Feast, Treasure, Ruins, Ruins,
                RuinedRoom, RuinedRoom, Colonnade, Storage, Armory,
            };

            const float cell = 13f;
            float limit = edge - 6f;
            for (float x = -limit; x <= limit; x += cell)
            {
                for (float z = -limit; z <= limit; z += cell)
                {
                    Vector3 origin = new Vector3(x + Random.Range(-5f, 5f), 0f, z + Random.Range(-5f, 5f));
                    if (Mathf.Abs(origin.x) > limit || Mathf.Abs(origin.z) > limit) continue;
                    if (origin.magnitude < 12f) continue;       // 出生点附近留空
                    if (Random.value < 0.12f) continue;         // 留少量空地，疏密有致

                    Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    pieces[Random.Range(0, pieces.Length)](origin, rotation);
                    Skirt(origin, Random.Range(3, 7));
                }
            }
        }

        /// <summary>四根石柱围着一圈蜡烛，其中一根已经倒成碎石。</summary>
        static void Shrine(Vector3 origin, Quaternion rotation)
        {
            int broken = Random.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 3.2f;
                string name = i == broken ? "rubble_large" : (i % 2 == 0 ? "pillar_decorated" : "pillar");
                Put(name, origin, rotation, local, Random.Range(0f, 360f));
            }
            Put("candle_triple", origin, rotation, Vector3.zero, 0f);
            Put("candle_lit", origin, rotation, new Vector3(0.6f, 0f, 0.3f), 0f);
            Put("candle_thin_lit", origin, rotation, new Vector3(-0.5f, 0f, -0.4f), 0f);
            Put("candle_melted", origin, rotation, new Vector3(0.2f, 0f, -0.7f), 0f);
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 1.3f, new Color(1f, 0.72f, 0.45f), 7f, 2.4f, true);
        }

        /// <summary>一支火把旁堆着木桶和箱子。</summary>
        static void Camp(Vector3 origin, Quaternion rotation)
        {
            Put("torch_lit", origin, rotation, Vector3.zero, 0f);
            Put("barrel_large", origin, rotation, new Vector3(1.6f, 0f, 0.4f), Random.Range(0f, 360f));
            Put("barrel_small_stack", origin, rotation, new Vector3(1.2f, 0f, -1.3f), Random.Range(0f, 360f));
            Put(Random.value < 0.5f ? "crates_stacked" : "box_stacked", origin, rotation, new Vector3(-1.7f, 0f, 0.7f), Random.Range(-20f, 20f));
            Put("box_small", origin, rotation, new Vector3(-1.1f, 0f, -1.3f), Random.Range(0f, 360f));
            if (Random.value < 0.6f) Put("keg_decorated", origin, rotation, new Vector3(0.2f, 0f, 1.9f), Random.Range(0f, 360f));
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 2.2f, Atmosphere.TorchColor, 9f, 3f, true);
        }

        /// <summary>摆着残羹的长桌和几张椅子，有的已经倒了。</summary>
        static void Feast(Vector3 origin, Quaternion rotation)
        {
            Put(Random.value < 0.5f ? "table_long_decorated_A" : "table_long_tablecloth_decorated_A", origin, rotation, Vector3.zero, 0f);
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -0.9f : 0.9f;
                float z = i % 2 == 0 ? -1.1f : 1.1f;
                float yaw = z < 0f ? 0f : 180f;
                if (Random.value < 0.25f) continue;
                Put(Random.value < 0.6f ? "chair" : "stool", origin, rotation, new Vector3(x, 0f, z), yaw + Random.Range(-15f, 15f));
            }
            Put("barrel_small", origin, rotation, new Vector3(2.6f, 0f, 0.4f), Random.Range(0f, 360f));
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 1.8f, new Color(1f, 0.75f, 0.45f), 7f, 2f, false);
        }

        /// <summary>打开的箱子、成堆的金币和一副破盾。</summary>
        static void Treasure(Vector3 origin, Quaternion rotation)
        {
            Put("trunk_large_A", origin, rotation, Vector3.zero, 0f);
            Put("coin_stack_large", origin, rotation, new Vector3(1.1f, 0f, 0.4f), Random.Range(0f, 360f));
            Put("coin_stack_medium", origin, rotation, new Vector3(-1f, 0f, 0.6f), Random.Range(0f, 360f));
            Put("coin_stack_small", origin, rotation, new Vector3(0.4f, 0f, -1.1f), Random.Range(0f, 360f));
            Put("sword_shield_broken", origin, rotation, new Vector3(-1.3f, 0f, -0.8f), Random.Range(0f, 360f));
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 1.1f, new Color(1f, 0.85f, 0.4f), 6f, 1.8f, false);
        }

        /// <summary>倒塌的石柱和护栏，不带光，形成暗处。</summary>
        static void Ruins(Vector3 origin, Quaternion rotation)
        {
            Put("column", origin, rotation, Vector3.zero, Random.Range(0f, 360f));
            Put("barrier", origin, rotation, new Vector3(2.2f, 0f, 0f), 0f);
            Put("barrier_column", origin, rotation, new Vector3(3.6f, 0f, 0f), 0f);
            Put("barrier_half", origin, rotation, new Vector3(-2f, 0f, 0.6f), Random.Range(-25f, 25f));
            Put("rubble_large", origin, rotation, new Vector3(0.9f, 0f, 1.7f), Random.Range(0f, 360f));
            Put("rubble_half", origin, rotation, new Vector3(-0.7f, 0f, -1.5f), Random.Range(0f, 360f));
        }

        /// <summary>
        /// 坍塌的小屋：两面呈 L 形的残墙（其中一段是破墙），墙上挂旗，墙角有桌椅、书架和一盏蜡烛光。
        /// 墙和旗子用同一套网格对齐，KayKit 的旗子正好贴在墙面上。
        /// </summary>
        static void RuinedRoom(Vector3 origin, Quaternion rotation)
        {
            GameObject wall = library.wall;
            if (wall == null) { Ruins(origin, rotation); return; }
            Bounds b = Measure(wall);
            float length = Mathf.Max(0.5f, b.size.x);
            string[] banners = { "banner_patternA_red", "banner_patternB_blue", "banner_thin_red", "banner_triple_red", "banner_shield_red" };
            string banner = banners[Random.Range(0, banners.Length)];

            // 墙 A：沿 +X，面朝 +Z；墙 B：沿 +Z，面朝 +X。两段各 2 节，其中随机一节换成破墙/半墙。
            int broken = Random.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                bool alongX = i < 2;
                int k = i % 2;
                Vector3 local = alongX ? new Vector3(length * (k + 0.5f), 0f, 0f) : new Vector3(0f, 0f, length * (k + 0.5f));
                Quaternion face = rotation * Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
                string piece = i == broken ? (Random.value < 0.5f ? "wall_broken" : "wall_half") : (Random.value < 0.25f ? "wall_cracked" : null);
                GameObject prefab = Part(piece) ?? wall;
                Vector3 center = origin + rotation * local;
                PlaceAligned(prefab, b, center, face);
                if (i != broken && Random.value < 0.6f) PlaceAligned(Part(banner), b, center, face);
            }

            // 墙角里的家具（在两面墙围出的那一侧）
            Put("table_medium_broken", origin, rotation, new Vector3(length * 0.9f, 0f, length * 0.8f), Random.Range(-20f, 20f));
            Put("chair", origin, rotation, new Vector3(length * 1.3f, 0f, length * 0.5f), Random.Range(0f, 360f));
            Put(Random.value < 0.5f ? "shelf_small_candles" : "shelves", origin, rotation, new Vector3(length * 0.5f, 0f, 0.6f), 0f);
            Put("candle_triple", origin, rotation, new Vector3(0.7f, 0f, length * 1.2f), 0f);
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(length * 0.8f, 1.6f, length * 0.8f),
                                     new Color(1f, 0.72f, 0.45f), 7f, 1.8f, false);
        }

        /// <summary>一排石柱（有的倒了），像废弃大殿的残留。</summary>
        static void Colonnade(Vector3 origin, Quaternion rotation)
        {
            int count = Random.Range(3, 6);
            for (int i = 0; i < count; i++)
            {
                Vector3 local = new Vector3((i - (count - 1) * 0.5f) * 3.2f, 0f, 0f);
                float roll = Random.value;
                string name = roll < 0.2f ? "rubble_large" : roll < 0.6f ? "pillar_decorated" : "column";
                Put(name, origin, rotation, local, Random.Range(0f, 360f));
                if (Random.value < 0.4f) Put("rubble_half", origin, rotation, local + new Vector3(0.9f, 0f, 1f), Random.Range(0f, 360f));
            }
            if (Random.value < 0.5f)
                Atmosphere.AddTorchLight(root, origin + Vector3.up * 2f, Atmosphere.TorchColor, 7f, 1.6f, true);
        }

        /// <summary>仓库角落：高大的货架、大箱子、桶、旧箱子。</summary>
        static void Storage(Vector3 origin, Quaternion rotation)
        {
            Put("shelf_large", origin, rotation, Vector3.zero, 0f);
            Put("box_large", origin, rotation, new Vector3(1.8f, 0f, 0.6f), Random.Range(-15f, 15f));
            Put("crates_stacked", origin, rotation, new Vector3(-1.8f, 0f, 0.5f), Random.Range(-15f, 15f));
            Put("barrel_large_decorated", origin, rotation, new Vector3(0.6f, 0f, 1.7f), Random.Range(0f, 360f));
            Put("trunk_medium_A", origin, rotation, new Vector3(-0.8f, 0f, 1.6f), Random.Range(-30f, 30f));
            Put("box_small_decorated", origin, rotation, new Vector3(2.4f, 0f, -0.5f), Random.Range(0f, 360f));
        }

        /// <summary>军械堆：盾剑、桶和酒桶，旁边一支火把。</summary>
        static void Armory(Vector3 origin, Quaternion rotation)
        {
            Put("torch_lit", origin, rotation, Vector3.zero, 0f);
            Put(Random.value < 0.25f ? "sword_shield_gold" : "sword_shield", origin, rotation, new Vector3(1.2f, 0f, 0.2f), Random.Range(-30f, 30f));
            Put("sword_shield_broken", origin, rotation, new Vector3(-1.1f, 0f, 0.6f), Random.Range(0f, 360f));
            Put("keg", origin, rotation, new Vector3(0.4f, 0f, -1.4f), Random.Range(0f, 360f));
            Put("barrel_small_stack", origin, rotation, new Vector3(-1.5f, 0f, -1f), Random.Range(0f, 360f));
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 2.2f, Atmosphere.TorchColor, 8f, 2.4f, true);
        }

        /// <summary>小场景周围散落几件碎石和小杂物，让它和地面自然衔接，而不是一堆东西突兀地立在空地上。</summary>
        static void Skirt(Vector3 origin, int count)
        {
            string[] names = { "rubble_half", "rubble_half", "candle_melted", "bottle_B_green", "box_small", "coin", "plate_small" };
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(3f, 5.5f);
                GameObject prefab = Part(names[Random.Range(0, names.Length)]);
                if (prefab != null)
                    Place(prefab, origin + new Vector3(o.x, 0f, o.y), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }

        // ---------------- 地面污渍 ----------------

        /// <summary>地上随机铺一些深色污渍/裂痕贴花，打破大片地砖的重复感。</summary>
        static void BuildStains(float edge)
        {
            Material stain = Vfx.CreateStainMaterial(new Color(0.12f, 0.09f, 0.1f, 0.38f));
            if (stain == null) return;
            Mesh quad = Vfx.FlatQuad;
            float limit = edge - 2f;
            for (int i = 0; i < 160; i++)
            {
                var go = new GameObject("Stain");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(Random.Range(-limit, limit), 0.02f, Random.Range(-limit, limit));
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                go.transform.localScale = Vector3.one * Random.Range(1.5f, 4.5f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = stain;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------------- 零星杂物 ----------------

        static void BuildClutter(float edge, int count)
        {
            string[] names =
            {
                "rubble_half", "rubble_half", "rubble_large", "bottle_A_brown", "bottle_B_green", "bottle_C_brown",
                "bottle_A_labeled_green", "candle_melted", "candle", "box_small", "barrel_small", "coin",
                "plate_small", "plate_stack", "sword_shield_broken", "trunk_small_B", "keg",
            };
            float limit = edge - 3f;
            for (int i = 0; i < count; i++)
            {
                Vector3 position = new Vector3(Random.Range(-limit, limit), 0f, Random.Range(-limit, limit));
                if (position.magnitude < 6f) continue;
                GameObject prefab = Part(names[Random.Range(0, names.Length)]);
                if (prefab != null) Place(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }

        // ---------------- 工具 ----------------

        static void Put(string name, Vector3 origin, Quaternion rotation, Vector3 local, float yaw)
        {
            GameObject prefab = Part(name);
            if (prefab == null) return;
            Place(prefab, origin + rotation * local, rotation * Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>
        /// 按「参照模型」的包围盒对齐摆放：让参照模型的底面中心落在 center。
        /// 墙和挂在墙上的旗子用同一个参照（墙），两者就能严丝合缝地对上。
        /// </summary>
        static void PlaceAligned(GameObject prefab, Bounds reference, Vector3 center, Quaternion rotation)
        {
            if (prefab == null) return;
            Vector3 pivotFix = new Vector3(reference.center.x, reference.min.y, reference.center.z);
            Place(prefab, center - rotation * pivotFix, rotation);
        }

        static void Place(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(prefab, position, rotation, root);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        }

        /// <summary>量一个模型按 scale 缩放后、放在原点时的包围盒（结果缓存）。</summary>
        static Bounds Measure(GameObject prefab)
        {
            if (boundsCache.TryGetValue(prefab, out var cached)) return cached;
            var probe = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one * scale;
            var renderers = probe.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Object.DestroyImmediate(probe);
            boundsCache[prefab] = bounds;
            return bounds;
        }
    }
}
