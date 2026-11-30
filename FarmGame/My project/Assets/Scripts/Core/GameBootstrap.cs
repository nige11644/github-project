using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 原型的一键搭场景：把这个脚本挂到场景里任意一个空物体上，点 Play，
    /// 它会用方块和球体自动生成地面、主角、镜头和各个管理器。
    /// 换成正式素材后（阶段 4）就不再需要它。
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("数据")]
        [Tooltip("留空就用代码里的默认数值。用菜单「CuteSurvivors → 导出默认数据」生成后拖进来，就能在 Inspector 里改数值")]
        public ContentDatabase content;

        [Header("地面")]
        public float groundSize = 200f;
        public int decorationCount = 200;

        [Header("颜色")]
        public Color groundColor = new Color(0.42f, 0.68f, 0.36f);
        public Color decorationColor = new Color(0.33f, 0.55f, 0.3f);
        public Color playerColor = new Color(0.3f, 0.6f, 1f);

        static GameBootstrap active;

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
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(groundSize / 10f, 1f, groundSize / 10f);
            Tint(ground, groundColor);

            // 地上撒一些小方块，走动时才有参照物。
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

        Transform CreatePlayer()
        {
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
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

            player.AddComponent<CharacterController>();
            player.AddComponent<PlayerStats>();
            player.AddComponent<PlayerController>();
            player.AddComponent<PlayerHealth>();
            player.AddComponent<PlayerExperience>();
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
            var gameManager = managers.AddComponent<GameManager>();
            gameManager.Player = player;
            gameManager.PlayerHealth = player.GetComponent<PlayerHealth>();
            managers.AddComponent<EnemyManager>();
            managers.AddComponent<EnemyProjectiles>();
            managers.AddComponent<EnemySpawner>().Setup(waves);
            managers.AddComponent<PickupManager>();
            managers.AddComponent<HUD>();

            // 初始武器由 UpgradeManager 发放。
            managers.AddComponent<UpgradeManager>().Setup(player.gameObject, db);
        }

        static void Tint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = color;
        }
    }
}
