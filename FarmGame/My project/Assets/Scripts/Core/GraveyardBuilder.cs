using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 墓地场景（KayKit Halloween Bits，和角色、骷髅同一个作者）：
    /// 泥土地面 + 蜿蜒的石板小路，四周铁栅栏围墙（每边有拱门），
    /// 场地里错落分布着墓碑群、陵墓、祭坛、枯树林、棺材坑、南瓜地、残破拱门、长椅灯柱，
    /// 灯笼和南瓜灯发出暖光。道具都没有碰撞，只做装饰。最后合并网格。
    /// </summary>
    public static class GraveyardBuilder
    {
        static float scale;
        static Transform root;
        static Dictionary<string, GameObject> parts;
        static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();

        static readonly Color LanternColor = new Color(1f, 0.7f, 0.35f);
        static readonly Color PumpkinColor = new Color(1f, 0.5f, 0.15f);

        public static void Build(ModelLibrary library, float groundSize)
        {
            scale = library.worldScale;
            root = new GameObject("Graveyard").transform;
            parts = new Dictionary<string, GameObject>();
            foreach (var p in library.graveyardParts)
                if (p != null) parts[p.name] = p;

            float edge = BuildGround(groundSize);
            BuildFence(edge);
            BuildSetPieces(edge);
            BuildClutter(edge, 220);

            StaticBatchingUtility.Combine(root.gameObject);
        }

        static GameObject Part(string name) =>
            name != null && parts.TryGetValue(name, out var go) ? go : null;

        static string Pick(params string[] names) => names[Random.Range(0, names.Length)];

        // ---------------- 地面和小路 ----------------

        static float BuildGround(float groundSize)
        {
            GameObject main = Part("floor_dirt");
            if (main == null) return groundSize * 0.5f;

            Bounds b = Measure(main);
            float tile = Mathf.Max(0.5f, Mathf.Max(b.size.x, b.size.z));
            GameObject grave = SameSize(Part("floor_dirt_grave"), tile);
            var paths = new List<GameObject>();
            foreach (var n in new[] { "path_A", "path_B", "path_C", "path_D" })
                if (Part(n) != null) paths.Add(Part(n));

            int count = Mathf.CeilToInt(groundSize / tile);
            float start = -count * tile * 0.5f + tile * 0.5f;
            Vector2 seedA = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f));
            Vector2 seedB = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f));

            for (int x = 0; x < count; x++)
            {
                for (int z = 0; z < count; z++)
                {
                    Vector3 center = new Vector3(start + x * tile, 0f, start + z * tile);
                    Quaternion rot = Quaternion.Euler(0f, 90f * Random.Range(0, 4), 0f);
                    GameObject floor = grave != null && Random.value < 0.012f ? grave : main;
                    PlaceTile(floor, center, rot);

                    // 两组噪声的「山脊线」连成蜿蜒小路，在上面铺石板
                    float a = Mathf.PerlinNoise(seedA.x + x * 0.07f, seedA.y + z * 0.07f);
                    float c = Mathf.PerlinNoise(seedB.x + x * 0.05f, seedB.y + z * 0.05f);
                    bool onPath = Mathf.Abs(a - 0.5f) < 0.03f || Mathf.Abs(c - 0.5f) < 0.025f;
                    if (onPath && paths.Count > 0)
                        Place(paths[Random.Range(0, paths.Count)], center + Vector3.up * 0.01f, rot);
                }
            }
            return count * tile * 0.5f;
        }

        // ---------------- 围栏 ----------------

        static void BuildFence(float edge)
        {
            GameObject fence = Part("fence");
            if (fence == null) return;
            Bounds fb = Measure(fence);
            float length = Mathf.Max(0.5f, fb.size.x);
            int perSide = Mathf.CeilToInt(edge * 2f / length);
            GameObject pillar = Part("fence_pillar");

            for (int side = 0; side < 4; side++)
            {
                Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                Quaternion modelRotation = rotation * Quaternion.Euler(0f, 180f, 0f);
                int gate = perSide / 2;
                for (int i = 0; i < perSide; i++)
                {
                    float along = -edge + length * (i + 0.5f);
                    Vector3 center = rotation * new Vector3(along, 0f, edge - 0.3f);
                    string piece = i == gate ? "fence_gate" : Random.value < 0.15f ? "fence_broken" : "fence";
                    PlaceAligned(Part(piece) ?? fence, fb, center, modelRotation);

                    // 栅栏之间立柱子，每隔几段挂一盏灯
                    Vector3 joint = rotation * new Vector3(along - length * 0.5f, 0f, edge - 0.3f);
                    if (pillar != null) PlaceCentered(Random.value < 0.15f ? Part("fence_pillar_broken") ?? pillar : pillar, joint, modelRotation);
                    if (i % 5 == 2)
                        Atmosphere.AddTorchLight(root, rotation * new Vector3(along, 2.2f, edge - 1.2f), LanternColor, 7f, 1.6f, false);
                }
                // 门口一座拱门
                Vector3 gateAt = rotation * new Vector3(-edge + length * (gate + 0.5f), 0f, edge - 0.3f);
                PlaceCentered(Part("arch_gate") ?? Part("arch"), gateAt, modelRotation);
            }
        }

        // ---------------- 小场景 ----------------

        delegate void SetPiece(Vector3 origin, Quaternion rotation);

        static void BuildSetPieces(float edge)
        {
            SetPiece[] pieces =
            {
                GravePlot, GravePlot, GravePlot, Crypt, Shrine, Grove, Grove,
                Coffins, PumpkinPatch, ArchRuin, LanternRest,
            };

            const float cell = 13f;
            float limit = edge - 6f;
            for (float x = -limit; x <= limit; x += cell)
            {
                for (float z = -limit; z <= limit; z += cell)
                {
                    Vector3 origin = new Vector3(x + Random.Range(-4f, 4f), 0f, z + Random.Range(-4f, 4f));
                    if (Mathf.Abs(origin.x) > limit || Mathf.Abs(origin.z) > limit) continue;
                    if (origin.magnitude < 11f) continue;      // 出生点附近留空
                    if (Random.value < 0.12f) continue;

                    Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    pieces[Random.Range(0, pieces.Length)](origin, rotation);
                    Skirt(origin, Random.Range(3, 7));
                }
            }
        }

        /// <summary>一片整齐的墓碑（2~3 排），偶尔点着蜡烛、摆着南瓜，有的已经倒了。</summary>
        static void GravePlot(Vector3 origin, Quaternion rotation)
        {
            int rows = Random.Range(2, 4), cols = Random.Range(3, 5);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (Random.value < 0.12f) continue;
                    Vector3 local = new Vector3((c - (cols - 1) * 0.5f) * 2.2f, 0f, (r - (rows - 1) * 0.5f) * 2.6f);
                    Put(Pick("grave_A", "grave_A", "grave_B", "gravestone", "gravemarker_A", "gravemarker_B", "grave_A_destroyed"),
                        origin, rotation, local, Random.Range(-8f, 8f));
                    if (Random.value < 0.2f)
                        Put(Pick("candle", "candle_melted", "pumpkin_orange_small", "pumpkin_yellow_small", "skull"),
                            origin, rotation, local + new Vector3(0.7f, 0f, -0.6f), Random.Range(0f, 360f));
                }
            }
            if (Random.value < 0.5f)
            {
                // 一侧围一段矮栅栏
                float half = cols * 1.1f + 0.6f;
                Put("fence_pillar", origin, rotation, new Vector3(-half, 0f, -rows * 1.4f - 0.6f), 0f);
                Put(Random.value < 0.3f ? "fence_seperate_broken" : "fence_seperate", origin, rotation, new Vector3(0f, 0f, -rows * 1.4f - 0.6f), 0f);
                Put("fence_pillar", origin, rotation, new Vector3(half, 0f, -rows * 1.4f - 0.6f), 0f);
            }
            if (Random.value < 0.35f)
                Atmosphere.AddTorchLight(root, origin + Vector3.up * 1.2f, new Color(1f, 0.75f, 0.45f), 6f, 1.2f, false);
        }

        /// <summary>陵墓：大石屋，门口两盏立灯，旁边几棵松树和南瓜。</summary>
        static void Crypt(Vector3 origin, Quaternion rotation)
        {
            Put("crypt", origin, rotation, Vector3.zero, 0f);
            Put("lantern_standing", origin, rotation, new Vector3(-2.2f, 0f, -3.2f), 0f);
            Put("lantern_standing", origin, rotation, new Vector3(2.2f, 0f, -3.2f), 0f);
            Put(Pick("tree_pine_orange_large", "tree_pine_yellow_large"), origin, rotation, new Vector3(-3.8f, 0f, 1.5f), Random.Range(0f, 360f));
            Put(Pick("tree_pine_orange_medium", "tree_pine_yellow_medium"), origin, rotation, new Vector3(3.6f, 0f, 2f), Random.Range(0f, 360f));
            Put("pumpkin_orange_jackolantern", origin, rotation, new Vector3(1.4f, 0f, -3.8f), Random.Range(-30f, 30f));
            Put("gravestone", origin, rotation, new Vector3(-3.4f, 0f, -2f), Random.Range(-10f, 10f));
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(-2.2f, 1.6f, -3.2f), LanternColor, 6f, 1.6f, false);
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(2.2f, 1.6f, -3.2f), LanternColor, 6f, 1.6f, false);
        }

        /// <summary>小祭坛：点满蜡烛的神龛，前面两条长椅，还有头骨蜡烛和石碑。</summary>
        static void Shrine(Vector3 origin, Quaternion rotation)
        {
            Put("shrine_candles", origin, rotation, Vector3.zero, 0f);
            Put(Pick("bench", "bench_decorated"), origin, rotation, new Vector3(-1.2f, 0f, -2.4f), 0f);
            Put(Pick("bench", "bench_decorated"), origin, rotation, new Vector3(1.2f, 0f, -2.4f), 0f);
            Put("skull_candle", origin, rotation, new Vector3(1.6f, 0f, 0.6f), Random.Range(0f, 360f));
            Put("plaque_candles", origin, rotation, new Vector3(-1.8f, 0f, 0.4f), 0f);
            Atmosphere.AddTorchLight(root, origin + Vector3.up * 1.4f, new Color(1f, 0.78f, 0.5f), 7f, 2f, true);
        }

        /// <summary>树林：几棵枯树和橙黄色松树挤在一起，树下几个南瓜。</summary>
        static void Grove(Vector3 origin, Quaternion rotation)
        {
            int count = Random.Range(3, 6);
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3.2f;
                string tree = Random.value < 0.45f
                    ? Pick("tree_dead_large", "tree_dead_large_decorated", "tree_dead_medium", "tree_dead_small")
                    : Pick("tree_pine_orange_large", "tree_pine_orange_medium", "tree_pine_yellow_large",
                           "tree_pine_yellow_medium", "tree_pine_orange_small", "tree_pine_yellow_small");
                Put(tree, origin, rotation, new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f));
            }
            for (int i = 0; i < Random.Range(1, 4); i++)
            {
                Vector2 o = Random.insideUnitCircle * 3.8f;
                Put(Pick("pumpkin_orange", "pumpkin_yellow", "pumpkin_orange_small", "pumpkin_yellow_small"),
                    origin, rotation, new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f));
            }
        }

        /// <summary>棺材坑：棺材、散落的骨头和肋骨，旁边一盏立灯。</summary>
        static void Coffins(Vector3 origin, Quaternion rotation)
        {
            Put("coffin_decorated", origin, rotation, Vector3.zero, Random.Range(-15f, 15f));
            Put("coffin", origin, rotation, new Vector3(2f, 0f, 0.6f), Random.Range(-30f, 30f));
            Put("ribcage", origin, rotation, new Vector3(-1.4f, 0f, 1.2f), Random.Range(0f, 360f));
            Put("skull", origin, rotation, new Vector3(-1f, 0f, -1.1f), Random.Range(0f, 360f));
            Put(Pick("bone_A", "bone_B", "bone_C"), origin, rotation, new Vector3(0.8f, 0f, -1.4f), Random.Range(0f, 360f));
            Put(Pick("bone_A", "bone_B", "bone_C"), origin, rotation, new Vector3(-2f, 0f, -0.2f), Random.Range(0f, 360f));
            Put("lantern_standing", origin, rotation, new Vector3(1.2f, 0f, 2f), 0f);
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(1.2f, 1.6f, 2f), LanternColor, 6f, 1.5f, false);
        }

        /// <summary>南瓜地：一片大大小小的南瓜，几个南瓜灯发着橙光，中间插一根骷髅柱。</summary>
        static void PumpkinPatch(Vector3 origin, Quaternion rotation)
        {
            int count = Random.Range(6, 10);
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3f;
                bool lantern = Random.value < 0.3f;
                string name = lantern
                    ? Pick("pumpkin_orange_jackolantern", "pumpkin_yellow_jackolantern")
                    : Pick("pumpkin_orange", "pumpkin_yellow", "pumpkin_orange_small", "pumpkin_yellow_small");
                Put(name, origin, rotation, new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f));
                if (lantern)
                    Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(o.x, 0.6f, o.y), PumpkinColor, 3.5f, 1.2f, false);
            }
            Put("post_skull", origin, rotation, Vector3.zero, Random.Range(0f, 360f));
        }

        /// <summary>残破的拱门和断栅栏，门边一根挂灯的柱子。</summary>
        static void ArchRuin(Vector3 origin, Quaternion rotation)
        {
            Put("arch", origin, rotation, Vector3.zero, 0f);
            Put("fence_seperate_broken", origin, rotation, new Vector3(-2.6f, 0f, 0f), 0f);
            Put("fence_pillar_broken", origin, rotation, new Vector3(-4f, 0f, 0f), 0f);
            Put("fence_seperate", origin, rotation, new Vector3(2.6f, 0f, 0f), 0f);
            Put("fence_pillar", origin, rotation, new Vector3(4f, 0f, 0f), 0f);
            Put("post_lantern", origin, rotation, new Vector3(1.6f, 0f, -1.4f), 0f);
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(1.6f, 2f, -1.4f), LanternColor, 7f, 1.6f, false);
        }

        /// <summary>小歇脚处：长椅、灯柱、三联蜡烛和一块石碑。</summary>
        static void LanternRest(Vector3 origin, Quaternion rotation)
        {
            Put("bench_decorated", origin, rotation, Vector3.zero, 0f);
            Put("post_lantern", origin, rotation, new Vector3(1.8f, 0f, 0.3f), 0f);
            Put("candle_triple", origin, rotation, new Vector3(-1.5f, 0f, 0.4f), 0f);
            Put(Pick("plaque", "gravemarker_A", "gravestone"), origin, rotation, new Vector3(-0.4f, 0f, 1.4f), Random.Range(-10f, 10f));
            Atmosphere.AddTorchLight(root, origin + rotation * new Vector3(1.8f, 2f, 0.3f), LanternColor, 7f, 1.6f, true);
        }

        /// <summary>小场景周围散落骨头、小南瓜、蜡烛头，和地面自然衔接。</summary>
        static void Skirt(Vector3 origin, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(3.5f, 6f);
                GameObject prefab = Part(Pick("bone_A", "bone_B", "bone_C", "candle_melted", "pumpkin_orange_small",
                                              "pumpkin_yellow_small", "skull", "gravemarker_B"));
                if (prefab != null)
                    Place(prefab, origin + new Vector3(o.x, 0f, o.y), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }

        static void BuildClutter(float edge, int count)
        {
            string[] names =
            {
                "bone_A", "bone_B", "bone_C", "skull", "pumpkin_orange_small", "pumpkin_yellow_small",
                "candle_melted", "candle_thin", "gravemarker_A", "gravemarker_B", "tree_dead_small",
                "grave_A_destroyed", "post",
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

        static GameObject SameSize(GameObject prefab, float tile)
        {
            if (prefab == null) return null;
            Bounds b = Measure(prefab);
            float size = Mathf.Max(b.size.x, b.size.z);
            return Mathf.Abs(size - tile) < tile * 0.15f ? prefab : null;
        }

        /// <summary>地砖中心对齐 center，上表面对齐 y=0。</summary>
        static void PlaceTile(GameObject prefab, Vector3 center, Quaternion rotation)
        {
            Bounds b = Measure(prefab);
            Vector3 offset = rotation * new Vector3(-b.center.x, 0f, -b.center.z);
            offset.y = -b.max.y;
            Place(prefab, center + offset, rotation);
        }

        /// <summary>按参照模型的包围盒对齐：让参照模型的底面中心落在 center（栅栏和栅栏门用同一个参照）。</summary>
        static void PlaceAligned(GameObject prefab, Bounds reference, Vector3 center, Quaternion rotation)
        {
            if (prefab == null) return;
            Vector3 pivotFix = new Vector3(reference.center.x, reference.min.y, reference.center.z);
            Place(prefab, center - rotation * pivotFix, rotation);
        }

        /// <summary>让模型自己的底面中心落在 center。</summary>
        static void PlaceCentered(GameObject prefab, Vector3 center, Quaternion rotation)
        {
            if (prefab == null) return;
            PlaceAligned(prefab, Measure(prefab), center, rotation);
        }

        static void Place(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(prefab, position, rotation, root);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        }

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
