using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 墓地场景（KayKit Halloween Bits）。按关卡设计的思路布局，而不是随机撒：
    ///
    /// 1. 地面：一整块无缝地面，用代码画出泥土的深浅斑块和石板路，不用一格一格的方砖（方砖的倒角会显出网格）。
    /// 2. 路网：中央广场 → 四条弯弯的主路通向四面的拱门，再加一圈环路把它们连起来。路两侧按固定间距立灯柱。
    /// 3. 分区：路网把地图切成「内圈 4 块 + 外圈 4 块」，每块指定一种主题区——
    ///    荒坟地（松散成团、歪斜残破的墓碑，没有围栏）、陵墓（朝向广场、左右对称的灯）、
    ///    南瓜田（成行种植）、林地（成团的树）。墓碑大致同向但各有偏差，有的歪斜、有的半陷进土里，全图还零星散着孤坟。
    /// 4. 边框：地图四周一圈密林，把围栏藏在树后，画面边缘有纵深；中央广场和路面保持空旷，方便战斗。
    /// 5. 小物件只出现在建筑和路边附近（成组出现），不在空地上满地乱撒。
    /// </summary>
    public static class GraveyardBuilder
    {
        static float scale;
        static Transform root;
        static Dictionary<string, GameObject> parts;
        static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();

        // 路网（世界坐标折线），以及已经占用的位置（避免东西互相穿插）
        static readonly List<List<Vector3>> roads = new List<List<Vector3>>();
        static readonly List<Vector4> occupied = new List<Vector4>(); // xyz = 位置, w = 半径
        static float edge;

        const float PlazaRadius = 13f;
        static float RingRadius = 52f;       // 环路半径（按地图大小算）
        static float density = 1f;           // 地图面积相对原来 200 米地图的倍数，零散物件按它加量
        const float RoadHalfWidth = 2f;

        static readonly Color LanternColor = new Color(1f, 0.72f, 0.38f);
        static readonly Color PumpkinColor = new Color(1f, 0.5f, 0.15f);

        public static void Build(ModelLibrary library, float groundSize)
        {
            scale = library.worldScale;
            root = new GameObject("Graveyard").transform;
            parts = new Dictionary<string, GameObject>();
            foreach (var p in library.graveyardParts)
                if (p != null) parts[p.name] = p;
            roads.Clear();
            occupied.Clear();
            Obstacles.Clear();
            edge = groundSize * 0.5f - 2f;
            RingRadius = edge * 0.53f;
            density = Mathf.Max(1f, (edge / 98f) * (edge / 98f));

            float gateAlong = BuildFence();
            BuildRoads(gateAlong);
            BuildGround(groundSize);
            BuildRoadDetails();
            BuildPlaza();
            BuildDistricts();
            ScatterForest();
            ScatterLoneGraves(Mathf.RoundToInt(70 * density));
            BuildTreeBorder(gateAlong);

            StaticBatchingUtility.Combine(root.gameObject);
        }

        /// <summary>墓地已经搭好（地图地点要在它的空地上摆放）。</summary>
        public static bool IsBuilt => root != null && edge > 0f;

        /// <summary>给地图地点找一块空地（不在路上、不和已有东西重叠），找到后占住它。</summary>
        public static bool TryFindSpot(float rMin, float rMax, float radius, out Vector3 spot, bool occupy = true)
        {
            spot = Vector3.zero;
            if (!IsBuilt || !FindSpot(rMin, rMax, 0f, 360f, radius, out spot)) return false;
            if (occupy) Occupy(spot, radius);
            return true;
        }

        /// <summary>把一块地标记为已占用（先用 TryFindSpot 试位置、确定要用了再调用）。</summary>
        public static void Reserve(Vector3 spot, float radius) => Occupy(spot, radius);

        static GameObject Part(string name) =>
            name != null && parts.TryGetValue(name, out var go) ? go : null;

        static string Pick(params string[] names) => names[Random.Range(0, names.Length)];

        // ======================================================================
        // 围栏和拱门
        // ======================================================================

        /// <summary>四面铁栅栏，每面中间一道拱门。返回拱门在边上的位置（路要通到这里）。</summary>
        static float BuildFence()
        {
            GameObject fence = Part("fence");
            if (fence == null) return 0f;
            Bounds fb = Measure(fence);
            float length = Mathf.Max(0.5f, fb.size.x);
            int perSide = Mathf.CeilToInt(edge * 2f / length);
            int gate = perSide / 2;
            float gateAlong = -edge + length * (gate + 0.5f);
            GameObject pillar = Part("fence_pillar");

            for (int side = 0; side < 4; side++)
            {
                Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                Quaternion modelRotation = rotation * Quaternion.Euler(0f, 180f, 0f);
                for (int i = 0; i < perSide; i++)
                {
                    float along = -edge + length * (i + 0.5f);
                    Vector3 center = rotation * new Vector3(along, 0f, edge);
                    if (i == gate)
                    {
                        PlaceCentered(Part("arch_gate") ?? Part("arch"), center, modelRotation);
                    }
                    else
                    {
                        string piece = Random.value < 0.08f ? "fence_broken" : "fence";
                        PlaceAligned(Part(piece) ?? fence, fb, center, modelRotation);
                    }
                    if (pillar != null)
                        PlaceCentered(pillar, rotation * new Vector3(along - length * 0.5f, 0f, edge), modelRotation);
                }
                // 拱门两侧各一盏灯
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 at = rotation * new Vector3(gateAlong + s * 3.2f, 0f, edge - 1.2f);
                    PlaceCentered(Part("lantern_standing"), at, modelRotation);
                    Atmosphere.AddTorchLight(root, at + Vector3.up * 1.2f, LanternColor, 7f, 1.6f, false);
                }
            }
            return gateAlong;
        }

        // ======================================================================
        // 路网
        // ======================================================================

        static void BuildRoads(float gateAlong)
        {
            // 四条主路：广场边 → 四面拱门，中间带一点自然的弯曲
            for (int side = 0; side < 4; side++)
            {
                Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 start = rotation * new Vector3(0f, 0f, PlazaRadius - 1f);
                Vector3 end = rotation * new Vector3(gateAlong, 0f, edge - 1f);
                Vector3 dir = (end - start).normalized;
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float phase = Random.Range(0f, Mathf.PI * 2f);
                float amplitude = Random.Range(2.5f, 4.5f);
                var road = new List<Vector3>();
                int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / 2f);
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float bend = Mathf.Sin(t * Mathf.PI * 1.6f + phase) * amplitude * Mathf.Sin(t * Mathf.PI); // 两端不弯
                    road.Add(Vector3.Lerp(start, end, t) + perp * bend);
                }
                roads.Add(road);
            }

            // 一圈环路
            var ring = new List<Vector3>();
            int count = Mathf.CeilToInt(2f * Mathf.PI * RingRadius / 2f);
            for (int i = 0; i <= count; i++)
            {
                float a = (float)i / count * Mathf.PI * 2f;
                float r = RingRadius + Mathf.Sin(a * 3f) * 3f;
                ring.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
            }
            roads.Add(ring);
        }

        /// <summary>某个点离最近的路有多远（米）。广场也算路面。</summary>
        static float DistanceToRoad(Vector3 p)
        {
            p.y = 0f;
            float best = p.magnitude - PlazaRadius;
            foreach (var road in roads)
            {
                for (int i = 0; i < road.Count - 1; i++)
                {
                    float d = DistanceToSegment(p, road[i], road[i + 1]);
                    if (d < best) best = d;
                }
            }
            return Mathf.Max(0f, best);
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        // ======================================================================
        // 地面（整块无缝，代码画出泥土和石板路）
        // ======================================================================

        static void BuildGround(float groundSize)
        {
            const int size = 1024; // 大地图用更大的地面贴图，免得糊
            float half = groundSize * 0.5f;
            float metersPerPixel = groundSize / size;

            // 先在一张「离路多远」的图上把路网印上去（比逐像素算距离快得多）
            var roadDist = new float[size * size];
            for (int i = 0; i < roadDist.Length; i++) roadDist[i] = 99f;
            int stamp = Mathf.CeilToInt((RoadHalfWidth + 2f) / metersPerPixel);
            void Stamp(Vector3 p)
            {
                int cx = Mathf.RoundToInt((p.x + half) / metersPerPixel);
                int cy = Mathf.RoundToInt((p.z + half) / metersPerPixel);
                for (int y = cy - stamp; y <= cy + stamp; y++)
                for (int x = cx - stamp; x <= cx + stamp; x++)
                {
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) * metersPerPixel;
                    int k = y * size + x;
                    if (d < roadDist[k]) roadDist[k] = d;
                }
            }
            foreach (var road in roads)
                for (int i = 0; i < road.Count - 1; i++)
                    for (float t = 0f; t < 1f; t += 0.34f) Stamp(Vector3.Lerp(road[i], road[i + 1], t));

            Color dirt = new Color(0.56f, 0.5f, 0.46f);
            Color dirtDark = new Color(0.42f, 0.37f, 0.35f);
            Color moss = new Color(0.43f, 0.46f, 0.36f);
            Color stone = new Color(0.6f, 0.61f, 0.65f);
            Color plaza = new Color(0.64f, 0.63f, 0.66f);

            var pixels = new Color[size * size];
            Vector2 s1 = new Vector2(Random.Range(0f, 300f), Random.Range(0f, 300f));
            Vector2 s2 = new Vector2(Random.Range(0f, 300f), Random.Range(0f, 300f));
            var rng = new System.Random(7);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float wx = x * metersPerPixel - half, wz = y * metersPerPixel - half;
                    // 大块的深浅斑块 + 零星苔藓
                    float n1 = Mathf.PerlinNoise(s1.x + wx * 0.035f, s1.y + wz * 0.035f);
                    float n2 = Mathf.PerlinNoise(s2.x + wx * 0.11f, s2.y + wz * 0.11f);
                    Color c = Color.Lerp(dirt, dirtDark, Mathf.SmoothStep(0.35f, 0.75f, n1) * 0.8f);
                    c = Color.Lerp(c, moss, Mathf.SmoothStep(0.62f, 0.8f, n2) * 0.5f);

                    // 石板路：中间实，边缘有一点渐变和缺口
                    float d = roadDist[y * size + x];
                    float edgeNoise = (n2 - 0.5f) * 1.2f;
                    float road = 1f - Mathf.SmoothStep(RoadHalfWidth - 0.4f, RoadHalfWidth + 0.5f, d + edgeNoise);
                    c = Color.Lerp(c, stone, road * 0.85f);

                    // 中央广场：浅色石地 + 一圈深色边
                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    float plazaMask = 1f - Mathf.SmoothStep(PlazaRadius - 0.8f, PlazaRadius + 0.2f, r);
                    c = Color.Lerp(c, plaza, plazaMask * 0.9f);
                    float rim = 1f - Mathf.Clamp01(Mathf.Abs(r - PlazaRadius) / 0.6f);
                    c = Color.Lerp(c, dirtDark, rim * 0.6f);

                    // 细颗粒，避免大色块显得像纯色塑料
                    float grain = 1f + ((float)rng.NextDouble() - 0.5f) * 0.06f;
                    pixels[y * size + x] = new Color(c.r * grain, c.g * grain, c.b * grain, 1f);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixels(pixels);
            texture.Apply(true);

            // 一整块地面网格，UV 直接对应世界坐标，贴图不会转向
            var mesh = new Mesh { name = "GraveyardGround" };
            mesh.vertices = new[]
            {
                new Vector3(-half, 0f, -half), new Vector3(half, 0f, -half),
                new Vector3(-half, 0f, half), new Vector3(half, 0f, half),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var probe = Prims.Create(PrimitiveType.Cube, Color.white, Vector3.one, null, "probe", false);
            var material = new Material(probe.GetComponent<Renderer>().sharedMaterial) { name = "GraveyardGround" };
            Object.Destroy(probe);
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);

            var ground = new GameObject("GroundSurface");
            ground.transform.SetParent(root, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ======================================================================
        // 路面细节：沿路铺立体石板、两侧等距立灯
        // ======================================================================

        static void BuildRoadDetails()
        {
            var stones = new List<GameObject>();
            foreach (var n in new[] { "path_A", "path_B", "path_C", "path_D" })
                if (Part(n) != null) stones.Add(Part(n));

            bool leftSide = false;
            foreach (var road in roads)
            {
                float travelled = 0f, nextStone = 0f, nextLamp = 9f;
                for (int i = 0; i < road.Count - 1; i++)
                {
                    Vector3 a = road[i], b = road[i + 1];
                    float len = Vector3.Distance(a, b);
                    Vector3 dir = (b - a) / Mathf.Max(0.001f, len);
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    while (nextStone <= travelled + len && stones.Count > 0)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (nextStone - travelled) / len) + side * Random.Range(-0.6f, 0.6f);
                        if (p.magnitude > PlazaRadius)
                            Place(stones[Random.Range(0, stones.Count)], p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1.4f);
                        nextStone += Random.Range(1.4f, 1.9f);
                    }
                    while (nextLamp <= travelled + len)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (nextLamp - travelled) / len);
                        leftSide = !leftSide;
                        Vector3 at = p + side * (leftSide ? 1f : -1f) * (RoadHalfWidth + 0.9f);
                        if (at.magnitude > PlazaRadius + 2f && Mathf.Abs(at.x) < edge - 4f && Mathf.Abs(at.z) < edge - 4f)
                        {
                            PlaceCentered(Part("post_lantern") ?? Part("lantern_standing"), at, Quaternion.LookRotation(-side * (leftSide ? 1f : -1f)));
                            Atmosphere.AddTorchLight(root, at + Vector3.up * 2.1f, LanternColor, 8f, 1.7f, false);
                            Occupy(at, 1f);
                        }
                        nextLamp += 17f;
                    }
                    travelled += len;
                }
            }
        }

        // ======================================================================
        // 中央广场
        // ======================================================================

        /// <summary>中央广场保持空旷（出生点和主战场），只在边缘围一圈石柱灯，四个路口留空。</summary>
        static void BuildPlaza()
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = (i * 45f + 22.5f) * Mathf.Deg2Rad; // 错开四个路口
                Vector3 at = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (PlazaRadius + 0.6f);
                bool lamp = i % 2 == 0;
                PlaceCentered(Part(lamp ? "lantern_standing" : "fence_pillar"), at, Quaternion.LookRotation(-at));
                if (lamp) Atmosphere.AddTorchLight(root, at + Vector3.up * 1.2f, LanternColor, 7f, 1.4f, false);
                Occupy(at, 1.2f);
            }
            Occupy(Vector3.zero, PlazaRadius);
        }

        // ======================================================================
        // 分区
        // ======================================================================

        delegate void District(Vector3 focus, Quaternion facing, float innerRadius, float outerRadius, float angleFrom, float angleTo);

        static void BuildDistricts()
        {
            // 内圈 4 块、外圈 4 块，每块一个主题。打乱顺序，每局布局不同但都有秩序。
            var inner = new List<District> { GraveGarden, Mausoleum, GraveGarden, ShrineCourt };
            var outer = new List<District> { Grove, PumpkinField, GraveGarden, Mausoleum };
            Shuffle(inner);
            Shuffle(outer);

            for (int q = 0; q < 4; q++)
            {
                // 象限中线（介于两条主路之间）：45°、135°、225°、315°
                float from = q * 90f + 8f, to = q * 90f + 82f;
                float mid = q * 90f + 45f;
                Vector3 axis = Quaternion.Euler(0f, mid, 0f) * Vector3.forward;

                Vector3 innerFocus = axis * (PlazaRadius + RingRadius) * 0.5f;
                inner[q](innerFocus, Quaternion.LookRotation(-axis), PlazaRadius + 4f, RingRadius - 5f, from, to);

                float outerR = (RingRadius + edge - 12f) * 0.5f;
                Vector3 outerFocus = axis * outerR;
                outer[q](outerFocus, Quaternion.LookRotation(-axis), RingRadius + 5f, edge - 13f, from, to);
            }

            // 大地图外圈很宽：再铺一遍外圈主题（换个顺序），避免大片空地
            if (density > 1.6f)
            {
                Shuffle(outer);
                for (int q = 0; q < 4; q++)
                {
                    float from = q * 90f + 8f, to = q * 90f + 82f;
                    Vector3 axis = Quaternion.Euler(0f, q * 90f + 45f, 0f) * Vector3.forward;
                    outer[q](axis * (edge - 30f), Quaternion.LookRotation(-axis), RingRadius + 5f, edge - 13f, from, to);
                }
            }
        }

        /// <summary>
        /// 荒坟地：几团松散的墓碑群，没有围栏。墓碑大致朝同一个方向但各有偏差，
        /// 有的歪斜、有的半陷进土里、有的已经碎了，周围零星的蜡烛、骨头和枯树——像被遗弃多年的坟场。
        /// </summary>
        static void GraveGarden(Vector3 focus, Quaternion facing, float rMin, float rMax, float aFrom, float aTo)
        {
            int clusters = Mathf.RoundToInt(Random.Range(3, 6) * Mathf.Sqrt(density));
            for (int k = 0; k < clusters; k++)
            {
                float radius = Random.Range(3.5f, 6f);
                if (!FindSpot(rMin, rMax, aFrom, aTo, radius, out Vector3 center)) continue;

                float baseYaw = Random.Range(0f, 360f); // 这一团大致的朝向
                int count = Random.Range(4, 10);
                var placed = new List<Vector3>();
                for (int i = 0; i < count * 3 && placed.Count < count; i++)
                {
                    Vector2 o = Random.insideUnitCircle * radius;
                    Vector3 p = center + new Vector3(o.x, 0f, o.y);
                    bool tooClose = false;
                    foreach (var q in placed)
                        if (Vector3.Distance(p, q) < 1.8f) { tooClose = true; break; }
                    if (tooClose) continue;
                    placed.Add(p);
                    PutGrave(p, baseYaw + Random.Range(-25f, 25f));
                }

                // 一点生活痕迹：蜡烛头、骨头、小南瓜、枯树，数量少、随机
                int extras = Random.Range(1, 4);
                for (int i = 0; i < extras; i++)
                {
                    Vector2 o = Random.insideUnitCircle * (radius + 1f);
                    Put(Pick("candle_melted", "candle", "bone_A", "bone_B", "skull", "pumpkin_orange_small", "pumpkin_yellow_small"),
                        center + new Vector3(o.x, 0f, o.y), Quaternion.identity, Vector3.zero, Random.Range(0f, 360f));
                }
                if (Random.value < 0.5f)
                {
                    Vector2 o = Random.insideUnitCircle.normalized * (radius + 1.5f);
                    Put(Pick("tree_dead_medium", "tree_dead_small", "tree_dead_large"), center + new Vector3(o.x, 0f, o.y),
                        Quaternion.identity, Vector3.zero, Random.Range(0f, 360f));
                }
                if (Random.value < 0.3f)
                    Atmosphere.AddTorchLight(root, center + Vector3.up * 1.2f, new Color(1f, 0.75f, 0.45f), 6f, 1.1f, false);
                Occupy(center, radius);
            }
        }

        /// <summary>
        /// 放一块墓碑：随机款式；40% 歪斜（最多 12°），一部分半陷进土里，偶尔是碎掉的。
        /// </summary>
        static void PutGrave(Vector3 position, float yaw)
        {
            string type = Random.value < 0.12f ? "grave_A_destroyed"
                        : Pick("grave_A", "grave_B", "gravestone", "gravestone", "gravemarker_A", "gravemarker_B");
            GameObject prefab = Part(type);
            if (prefab == null) return;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            if (Random.value < 0.4f)
            {
                Vector3 axis = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.right;
                rot = Quaternion.AngleAxis(Random.Range(4f, 12f), axis) * rot;
            }
            position.y = -Random.Range(0f, 0.18f); // 半陷进土里
            Place(prefab, position, rot);
        }

        /// <summary>全图零散的孤坟：在没有东西、不在路上的空地上，稀稀落落地立着。</summary>
        static void ScatterLoneGraves(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!FindSpot(PlazaRadius + 5f, edge - 12f, 0f, 360f, 0.8f, out Vector3 p)) continue;
                if (Random.value < 0.75f) PutGrave(p, Random.Range(0f, 360f));
                else Put(Pick("tree_dead_small", "tree_dead_medium", "bone_C", "skull", "candle_melted"), p, Quaternion.identity, Vector3.zero, Random.Range(0f, 360f));
                Occupy(p, 1f);
            }
        }

        /// <summary>
        /// 森林包（KayKit Forest Nature）的枯树、石头和少量灌木：成小片散在外圈空地上，
        /// 让大地图不至于空荡荡。只用枯树和灰石头，配合墓地的暗调。
        /// </summary>
        static void ScatterForest()
        {
            if (Part("Tree_Bare_1_A_Color1") == null && Part("Rock_1_A_Color1") == null) return;
            int patches = Mathf.RoundToInt(14 * density);
            for (int k = 0; k < patches; k++)
            {
                float radius = Random.Range(3f, 6f);
                if (!FindSpot(RingRadius * 0.7f, edge - 10f, 0f, 360f, radius, out Vector3 center)) continue;
                int count = Random.Range(3, 7);
                for (int i = 0; i < count; i++)
                {
                    Vector2 o = Random.insideUnitCircle * radius;
                    string name = Random.value < 0.45f
                        ? Pick("Tree_Bare_1_A_Color1", "Tree_Bare_1_B_Color1", "Tree_Bare_1_C_Color1", "Tree_Bare_2_A_Color1", "Tree_Bare_2_B_Color1", "Tree_Bare_2_C_Color1")
                        : Random.value < 0.75f
                            ? Pick("Rock_1_A_Color1", "Rock_1_D_Color1", "Rock_1_H_Color1", "Rock_2_A_Color1", "Rock_2_C_Color1", "Rock_3_A_Color1", "Rock_3_E_Color1", "Rock_3_K_Color1")
                            : Pick("Bush_1_A_Color1", "Bush_2_B_Color1", "Bush_4_C_Color1");
                    Put(name, center + new Vector3(o.x, 0f, o.y), Quaternion.identity, Vector3.zero, Random.Range(0f, 360f));
                }
                Occupy(center, radius);
            }
        }

        /// <summary>陵墓：一座大陵墓正对广场，门前左右对称的灯和石柱，两侧一排墓碑，背后几棵树。</summary>
        static void Mausoleum(Vector3 focus, Quaternion facing, float rMin, float rMax, float aFrom, float aTo)
        {
            if (!FindSpot(rMin, rMax, aFrom, aTo, 8f, out Vector3 center, focus)) return;
            Quaternion rot = Quaternion.LookRotation(-center.normalized); // 门朝广场
            Put("crypt", center, rot, Vector3.zero, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                Put("pillar", center, rot, new Vector3(s * 3.6f, 0f, 3.4f), 0f);
                Put("lantern_standing", center, rot, new Vector3(s * 2f, 0f, 4.6f), 0f);
                Atmosphere.AddTorchLight(root, center + rot * new Vector3(s * 2f, 1.2f, 4.6f), LanternColor, 6f, 1.6f, false);
                for (int i = 0; i < Random.Range(2, 5); i++)
                {
                    Vector3 local = new Vector3(s * Random.Range(5f, 8.5f), 0f, Random.Range(-2f, 3.5f));
                    PutGrave(center + rot * local, rot.eulerAngles.y + Random.Range(-30f, 30f));
                }
                Put(Pick("tree_pine_orange_large", "tree_pine_yellow_large"), center, rot, new Vector3(s * 4.5f, 0f, -4.5f), Random.Range(0f, 360f));
            }
            Put("plaque_candles", center, rot, new Vector3(0f, 0f, 6.2f), 0f);
            Occupy(center, 9f);
        }

        /// <summary>祭坛庭院：中间点满蜡烛的神龛，四周对称的长椅，外圈四根灯柱。</summary>
        static void ShrineCourt(Vector3 focus, Quaternion facing, float rMin, float rMax, float aFrom, float aTo)
        {
            if (!FindSpot(rMin, rMax, aFrom, aTo, 6f, out Vector3 center, focus)) return;
            Quaternion rot = Quaternion.LookRotation(-center.normalized);
            Put("shrine_candles", center, rot, Vector3.zero, 0f);
            Put("skull_candle", center, rot, new Vector3(0.9f, 0f, 0.6f), 0f);
            for (int i = 0; i < 4; i++)
            {
                Quaternion around = rot * Quaternion.Euler(0f, i * 90f, 0f);
                Put(i % 2 == 0 ? "bench_decorated" : "bench", center, around, new Vector3(0f, 0f, 2.6f), 180f);
                Put("post_lantern", center, around * Quaternion.Euler(0f, 45f, 0f), new Vector3(0f, 0f, 4.6f), 180f);
            }
            Atmosphere.AddTorchLight(root, center + Vector3.up * 1.6f, new Color(1f, 0.78f, 0.5f), 9f, 2.2f, true);
            Occupy(center, 6f);
        }

        /// <summary>南瓜田：成行种植的南瓜（像菜地），四角插骷髅柱，零星几个南瓜灯。</summary>
        static void PumpkinField(Vector3 focus, Quaternion facing, float rMin, float rMax, float aFrom, float aTo)
        {
            int fields = Random.Range(1, 3);
            for (int f = 0; f < fields; f++)
            {
                int rows = Random.Range(3, 5), cols = Random.Range(5, 8);
                const float dx = 1.7f, dz = 2.2f;
                float w = cols * dx, h = rows * dz;
                float radius = Mathf.Sqrt(w * w + h * h) * 0.5f + 1f;
                if (!FindSpot(rMin, rMax, aFrom, aTo, radius, out Vector3 center)) continue;
                float yaw = Mathf.Round(Random.Range(0f, 360f) / 90f) * 90f;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (Random.value < 0.15f) continue;
                        Vector3 local = new Vector3((c - (cols - 1) * 0.5f) * dx, 0f, (r - (rows - 1) * 0.5f) * dz);
                        bool lantern = Random.value < 0.08f;
                        string type = lantern ? "pumpkin_orange_jackolantern"
                                    : r % 2 == 0 ? Pick("pumpkin_orange", "pumpkin_orange_small")
                                    : Pick("pumpkin_yellow", "pumpkin_yellow_small");
                        Put(type, center, rot, local, Random.Range(0f, 360f));
                        if (lantern) Atmosphere.AddTorchLight(root, center + rot * local + Vector3.up * 0.5f, PumpkinColor, 3.5f, 1.2f, false);
                    }
                }
                foreach (var corner in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) })
                    PlaceCentered(Part(Random.value < 0.5f ? "post_skull" : "post"), center + rot * Vector3.Scale(corner, new Vector3(w * 0.5f + 0.8f, 0f, h * 0.5f + 0.8f)), rot);
                Occupy(center, radius);
            }
        }

        /// <summary>林地：两三团茂密的树林（中间大树、外圈小树），树下落着南瓜，林中空地放一口棺材和骨头。</summary>
        static void Grove(Vector3 focus, Quaternion facing, float rMin, float rMax, float aFrom, float aTo)
        {
            int clumps = Random.Range(2, 4);
            bool orange = Random.value < 0.5f;
            for (int k = 0; k < clumps; k++)
            {
                if (!FindSpot(rMin, rMax, aFrom, aTo, 6f, out Vector3 center)) continue;
                int trees = Random.Range(6, 11);
                for (int i = 0; i < trees; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 5f;
                    float distance = o.magnitude / 5f;
                    string size = distance < 0.4f ? "large" : distance < 0.75f ? "medium" : "small";
                    string tree = Random.value < 0.25f
                        ? (size == "small" ? "tree_dead_small" : size == "medium" ? "tree_dead_medium" : Pick("tree_dead_large", "tree_dead_large_decorated"))
                        : $"tree_pine_{(orange ^ Random.value < 0.25f ? "orange" : "yellow")}_{size}";
                    Put(tree, center, Quaternion.identity, new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f));
                }
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = Random.insideUnitCircle.normalized * Random.Range(5f, 6.5f);
                    Put(Pick("pumpkin_orange_small", "pumpkin_yellow_small", "pumpkin_orange"), center, Quaternion.identity, new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f));
                }
                Occupy(center, 6f);
            }

            // 林中空地：一口棺材和散落的骨头，旁边一盏灯
            if (FindSpot(rMin, rMax, aFrom, aTo, 4f, out Vector3 clearing))
            {
                Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                Put("coffin_decorated", clearing, rot, Vector3.zero, 0f);
                Put("ribcage", clearing, rot, new Vector3(-1.6f, 0f, 0.8f), Random.Range(0f, 360f));
                Put("skull", clearing, rot, new Vector3(1.4f, 0f, -0.8f), Random.Range(0f, 360f));
                Put(Pick("bone_A", "bone_B", "bone_C"), clearing, rot, new Vector3(-1f, 0f, -1.3f), Random.Range(0f, 360f));
                Put("lantern_standing", clearing, rot, new Vector3(1.6f, 0f, 1.4f), 0f);
                Atmosphere.AddTorchLight(root, clearing + rot * new Vector3(1.6f, 1.1f, 1.4f), LanternColor, 6f, 1.4f, false);
                Occupy(clearing, 4f);
            }
        }

        // ======================================================================
        // 四周密林边框
        // ======================================================================

        /// <summary>沿围栏内侧种两三排树，把围栏挡在后面；拱门和主路口留出通道。</summary>
        static void BuildTreeBorder(float gateAlong)
        {
            for (int side = 0; side < 4; side++)
            {
                Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (float along = -edge + 3f; along <= edge - 3f; along += Random.Range(3f, 4.2f))
                {
                    if (Mathf.Abs(along - gateAlong) < 7f) continue; // 拱门前留路
                    for (int row = 0; row < 3; row++)
                    {
                        float depth = 2.5f + row * 3.4f + Random.Range(-0.8f, 0.8f);
                        if (row == 2 && Random.value < 0.5f) continue; // 最里面一排稀疏一些，边缘自然
                        Vector3 at = rotation * new Vector3(along + Random.Range(-1f, 1f), 0f, edge - depth);
                        string size = row == 0 ? "large" : row == 1 ? Pick("large", "medium") : Pick("medium", "small");
                        string tree = Random.value < 0.18f ? $"tree_dead_{(size == "small" ? "small" : size == "medium" ? "medium" : "large")}"
                                    : $"tree_pine_{Pick("orange", "yellow")}_{size}";
                        Put(tree, at, Quaternion.identity, Vector3.zero, Random.Range(0f, 360f));
                    }
                }
            }
        }

        // ======================================================================
        // 工具
        // ======================================================================

        /// <summary>在扇环区域里找一块空地（离路足够远、不和已有东西重叠）。prefer 不为空时优先靠近它。</summary>
        static bool FindSpot(float rMin, float rMax, float aFrom, float aTo, float radius, out Vector3 spot, Vector3? prefer = null)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector3 p;
                if (prefer.HasValue && attempt < 10)
                {
                    Vector2 o = Random.insideUnitCircle * (4f + attempt * 1.5f);
                    p = prefer.Value + new Vector3(o.x, 0f, o.y);
                }
                else
                {
                    float a = Random.Range(aFrom, aTo) * Mathf.Deg2Rad;
                    float r = Random.Range(rMin + radius, Mathf.Max(rMin + radius, rMax - radius));
                    p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                }
                if (Mathf.Abs(p.x) > edge - 12f - radius * 0.5f || Mathf.Abs(p.z) > edge - 12f - radius * 0.5f) continue;
                if (DistanceToRoad(p) < radius + RoadHalfWidth + 1f) continue;
                bool free = true;
                foreach (var o in occupied)
                {
                    if (Vector3.Distance(p, o) < radius + o.w + 1.5f) { free = false; break; }
                }
                if (!free) continue;
                spot = p;
                return true;
            }
            spot = Vector3.zero;
            return false;
        }

        static void Occupy(Vector3 p, float radius) => occupied.Add(new Vector4(p.x, p.y, p.z, radius));

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static void Put(string name, Vector3 origin, Quaternion rotation, Vector3 local, float yaw)
        {
            GameObject prefab = Part(name);
            if (prefab == null) return;
            Place(prefab, origin + rotation * local, rotation * Quaternion.Euler(0f, yaw, 0f));
        }

        static void PlaceAligned(GameObject prefab, Bounds reference, Vector3 center, Quaternion rotation)
        {
            if (prefab == null) return;
            Vector3 pivotFix = new Vector3(reference.center.x, reference.min.y, reference.center.z);
            Place(prefab, center - rotation * pivotFix, rotation);
        }

        /// <summary>让模型自己的底面中心落在 center。stretchX 可以沿长度方向拉伸（栅栏凑整用）。</summary>
        static void PlaceCentered(GameObject prefab, Vector3 center, Quaternion rotation, float stretchX = 1f)
        {
            if (prefab == null) return;
            Bounds b = Measure(prefab);
            Vector3 pivotFix = new Vector3(b.center.x * stretchX, b.min.y, b.center.z);
            var go = Place(prefab, center - rotation * pivotFix, rotation);
            if (go != null && !Mathf.Approximately(stretchX, 1f))
                go.transform.localScale = new Vector3(scale * stretchX, scale, scale);
        }

        static GameObject Place(GameObject prefab, Vector3 position, Quaternion rotation, float extraScale = 1f)
        {
            var go = Object.Instantiate(prefab, position, rotation, root);
            go.transform.localScale = Vector3.one * scale * extraScale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            AddObstacle(prefab, position, rotation, extraScale);
            return go;
        }

        /// <summary>
        /// 实心的东西登记成障碍（主角和骷髅都绕着走）：墓碑、陵墓、树干、石头、围栏、柱子、长椅、棺材……
        /// 能走过去的（路面、地面、门洞、蜡烛、骨头、小南瓜）和很矮的东西不挡路。
        /// </summary>
        static void AddObstacle(GameObject prefab, Vector3 position, Quaternion rotation, float extraScale)
        {
            string n = prefab.name.ToLowerInvariant();
            if (n.StartsWith("floor") || n.StartsWith("path") || n.StartsWith("candle") || n.StartsWith("bone") ||
                n.StartsWith("skull") || n.StartsWith("bush") || n.StartsWith("grass") || n.StartsWith("ribcage") ||
                n.StartsWith("pumpkin") || n.StartsWith("lantern_hanging") || n.Contains("arch") || n.Contains("gate") ||
                n.EndsWith("_small"))
                return;
            Bounds b = Measure(prefab);
            if (b.size.y < 0.45f) return;
            b = new Bounds(b.center * extraScale, b.size * extraScale);
            if (n.Contains("tree"))
            {
                // 树只挡树干
                Obstacles.AddCircle(position + rotation * new Vector3(b.center.x, 0f, b.center.z) * 0.3f,
                                    Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.18f, 0.35f, 0.9f));
                return;
            }
            Obstacles.AddFootprint(position, rotation, b, n.Contains("rock") ? 0.75f : 0.85f);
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
