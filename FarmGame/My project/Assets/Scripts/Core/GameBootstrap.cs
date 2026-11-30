using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 一键搭场景：把这个脚本挂到场景里任意一个空物体上，点 Play，
    /// 它会自动生成地面、主角、镜头和各个管理器。
    /// 有 KayKit 模型库（菜单「CuteSurvivors → 设置 KayKit 模型和动画」生成）时用模型和地牢场景，
    /// 没有时用方块和球体原型。
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("数据")]
        [Tooltip("留空就用代码里的默认数值。用菜单「CuteSurvivors → 导出默认数据」生成后拖进来，就能在 Inspector 里改数值")]
        public ContentDatabase content;

        [Header("地面")]
        public float groundSize = 200f;
        public int decorationCount = 200;
        [Tooltip("有 KayKit 地牢时随机摆放的道具数量")]
        public int propCount = 160;

        [Header("颜色")]
        public Color groundColor = new Color(0.42f, 0.68f, 0.36f);
        public Color decorationColor = new Color(0.33f, 0.55f, 0.3f);
        public Color playerColor = new Color(0.3f, 0.6f, 1f);

        static GameBootstrap active;
        ModelLibrary library;

        void Awake()
        {
            // 防止场景里挂了多个 GameBootstrap，把整个游戏生成两遍（会出现两个主角）。
            if (active != null && active != this)
            {
                Debug.LogWarning("场景里有多个 GameBootstrap，只有第一个会生效。请删掉多余的那个。", this);
                enabled = false;
                return;
            }
            active = this;

            library = ModelLibrary.Load();
            CreateGround();
            Transform player = CreatePlayer();
            SetupCamera(player);
            CreateManagers(player);
        }

        void OnDestroy()
        {
            if (active == this) active = null;
        }

        void CreateGround()
        {
            // 平面一直保留，用来给主角站的碰撞体；有 KayKit 地牢时把它隐藏起来。
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(groundSize / 10f, 1f, groundSize / 10f);
            Tint(ground, groundColor);

            if (library != null && library.floorTiles.Count > 0)
            {
                ground.GetComponent<Renderer>().enabled = false;
                BuildDungeon();
                return;
            }

            // 原型：地上撒一些小方块，走动时才有参照物。
            var decorations = new GameObject("Decorations").transform;
            float half = groundSize * 0.5f - 2f;
            for (int i = 0; i < decorationCount; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Rock";
                Destroy(cube.GetComponent<Collider>());
                float size = Random.Range(0.3f, 1.2f);
                cube.transform.localScale = new Vector3(size, size * 0.5f, size);
                cube.transform.position = new Vector3(Random.Range(-half, half), size * 0.25f, Random.Range(-half, half));
                cube.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                cube.transform.SetParent(decorations);
                Tint(cube, decorationColor);
            }
        }

        /// <summary>用 KayKit 地牢模型铺地板、围墙、撒道具，最后合并网格减少开销。</summary>
        void BuildDungeon()
        {
            var root = new GameObject("Dungeon").transform;
            float scale = library.worldScale;

            // 1. 地板：先量一块地砖的大小，再铺满整个场地。
            GameObject firstTile = library.floorTiles[0];
            Bounds tileBounds = MeasureModel(firstTile, scale);
            float tileSize = Mathf.Max(0.5f, Mathf.Max(tileBounds.size.x, tileBounds.size.z));
            Vector3 tileOffset = new Vector3(-tileBounds.center.x, -tileBounds.max.y, -tileBounds.center.z);
            int count = Mathf.CeilToInt(groundSize / tileSize);
            float start = -count * tileSize * 0.5f + tileSize * 0.5f;
            for (int x = 0; x < count; x++)
            {
                for (int z = 0; z < count; z++)
                {
                    GameObject prefab = library.floorTiles[Random.Range(0, library.floorTiles.Count)];
                    Vector3 position = new Vector3(start + x * tileSize, 0f, start + z * tileSize) + tileOffset;
                    PlaceModel(prefab, position, Quaternion.identity, scale, root);
                }
            }

            // 2. 四周的墙，面朝场地中间。
            if (library.wall != null)
            {
                Bounds wallBounds = MeasureModel(library.wall, scale);
                float wallLength = Mathf.Max(0.5f, wallBounds.size.x);
                float edge = count * tileSize * 0.5f;
                int perSide = Mathf.CeilToInt(edge * 2f / wallLength);
                Vector3 pivotFix = new Vector3(wallBounds.center.x, wallBounds.min.y, wallBounds.center.z);
                for (int side = 0; side < 4; side++)
                {
                    Quaternion rotation = Quaternion.Euler(0f, side * 90f, 0f);
                    Quaternion modelRotation = rotation * Quaternion.Euler(0f, 180f, 0f);
                    for (int i = 0; i < perSide; i++)
                    {
                        float along = -edge + wallLength * (i + 0.5f);
                        Vector3 position = rotation * new Vector3(along, 0f, edge) - modelRotation * pivotFix;
                        PlaceModel(library.wall, position, modelRotation, scale, root);
                    }
                }
            }

            // 3. 随机道具（不挡路，只是装饰），避开出生点附近。
            if (library.props.Count > 0)
            {
                float half = groundSize * 0.5f - 4f;
                for (int i = 0; i < propCount; i++)
                {
                    Vector3 position = new Vector3(Random.Range(-half, half), 0f, Random.Range(-half, half));
                    if (position.magnitude < 8f) continue;
                    GameObject prefab = library.props[Random.Range(0, library.props.Count)];
                    PlaceModel(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), scale, root);
                }
            }

            // 合并静态网格，几千块地砖也不卡。
            StaticBatchingUtility.Combine(root.gameObject);
        }

        static void PlaceModel(GameObject prefab, Vector3 position, Quaternion rotation, float scale, Transform parent)
        {
            var go = Instantiate(prefab, position, rotation, parent);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        /// <summary>量一个模型按 scale 缩放后、放在原点时的包围盒。</summary>
        static Bounds MeasureModel(GameObject prefab, float scale)
        {
            var probe = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one * scale;
            var renderers = probe.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            DestroyImmediate(probe);
            return bounds;
        }

        Transform CreatePlayer()
        {
            var entry = library != null ? library.Find(library.playerHero) : null;
            GameObject player;
            if (entry != null)
            {
                // KayKit 勇者：根物体放碰撞体，模型往下挪一米让脚踩在地上。
                player = new GameObject("Player");
                player.transform.position = new Vector3(0f, 1f, 0f);
                var model = ModelLibrary.Spawn(entry, player.transform);
                model.name = "Model";
                model.transform.localPosition = new Vector3(0f, -1f, 0f);
            }
            else
            {
                player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                player.name = "Player";
                player.transform.position = new Vector3(0f, 1f, 0f);
                // CharacterController 自带胶囊碰撞体，去掉原来的。
                DestroyImmediate(player.GetComponent<Collider>());
                Tint(player, playerColor);

                // 一个小鼻子，看得出朝向。
                var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
                nose.name = "Nose";
                DestroyImmediate(nose.GetComponent<Collider>());
                nose.transform.SetParent(player.transform, false);
                nose.transform.localPosition = new Vector3(0f, 0.4f, 0.45f);
                nose.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                Tint(nose, Color.white);
            }

            player.AddComponent<CharacterController>();
            player.AddComponent<PlayerStats>();
            player.AddComponent<PlayerController>();
            player.AddComponent<PlayerHealth>();
            player.AddComponent<PlayerExperience>();
            player.AddComponent<PlayerVisual>();
            return player.transform;
        }

        void SetupCamera(Transform player)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            var follow = cam.GetComponent<CameraFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
            follow.target = player;
        }

        void CreateManagers(Transform player)
        {
            ContentDatabase db = content != null ? content : DefaultContent.Create();
            WaveTable waves = db.waves != null ? db.waves : DefaultContent.Create().waves;

            var managers = new GameObject("Managers");
            managers.AddComponent<SaveManager>();
            var gameManager = managers.AddComponent<GameManager>();
            gameManager.Player = player;
            gameManager.PlayerHealth = player.GetComponent<PlayerHealth>();
            managers.AddComponent<EnemyManager>();
            managers.AddComponent<EnemyProjectiles>();
            managers.AddComponent<EnemySpawner>().Setup(waves);
            managers.AddComponent<PickupManager>();
            managers.AddComponent<HUD>();
            managers.AddComponent<DamageNumbers>();
            managers.AddComponent<HitEffects>();
            managers.AddComponent<Sfx>();
            managers.AddComponent<MainMenu>();

            // 初始武器在主菜单选好角色后由 UpgradeManager 发放。
            managers.AddComponent<UpgradeManager>().Setup(player.gameObject, db);
        }

        static void Tint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = color;
        }
    }
}
