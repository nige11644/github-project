using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 阶段 1 的简单刷怪：在镜头画面边缘外一点点的位置生成，看起来像是从画面外走进来。
    /// 越往后刷得越快、怪越肉。阶段 3 会换成按 WaveTable 时间表刷怪。
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [Header("位置")]
        [Tooltip("在画面外多远生成，按画面比例算：0.1 表示超出画面边缘 10%")]
        [Range(0f, 0.5f)]
        public float offscreenMargin = 0.1f;
        [Tooltip("找不到镜头时的备用方案：离主角多远生成")]
        public float fallbackRadius = 22f;

        [Header("节奏")]
        [Tooltip("开局每秒刷几只")]
        public float startSpawnsPerSecond = 1.5f;
        [Tooltip("每过一分钟，每秒多刷几只")]
        public float extraSpawnsPerMinute = 4f;
        public int maxAlive = 300;

        [Header("敌人数值")]
        public float baseHealth = 10f;
        public float baseSpeed = 2f;
        public float baseDamage = 5f;
        [Tooltip("每过一分钟，生命增加多少比例")]
        public float healthGrowthPerMinute = 0.15f;

        float accumulator;

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        void Update()
        {
            var gm = GameManager.Instance;
            var enemies = EnemyManager.Instance;
            if (gm == null || enemies == null || !gm.IsPlaying || gm.Player == null) return;

            float minutes = gm.ElapsedTime / 60f;
            float rate = startSpawnsPerSecond + extraSpawnsPerMinute * minutes;
            accumulator += rate * Time.deltaTime;

            while (accumulator >= 1f)
            {
                accumulator -= 1f;
                if (enemies.ActiveCount >= maxAlive)
                {
                    accumulator = 0f;
                    break;
                }
                SpawnOne(gm.Player.position, minutes, enemies);
            }
        }

        void SpawnOne(Vector3 center, float minutes, EnemyManager enemies)
        {
            Vector3 position = FindOffscreenPoint(out var found);
            if (!found)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * fallbackRadius;
            }

            float health = baseHealth * (1f + healthGrowthPerMinute * minutes);
            enemies.Spawn(position, health, baseSpeed, baseDamage);
        }

        /// <summary>
        /// 在画面四条边外侧随机取一个点，从镜头往那里打一条射线，落到地面上的位置就是生成点。
        /// 斜俯视时画面上边对应的地面更远，这样算出来正好贴着画面边缘。
        /// </summary>
        Vector3 FindOffscreenPoint(out bool found)
        {
            found = false;
            Camera cam = Camera.main;
            if (cam == null) return Vector3.zero;

            var ground = new Plane(Vector3.up, Vector3.zero);
            float lo = -offscreenMargin;
            float hi = 1f + offscreenMargin;

            // 最多试几次，避免偶尔射线打不到地面。
            for (int attempt = 0; attempt < 4; attempt++)
            {
                // 按边长比例挑一条边，宽屏时左右两边出得少一点、上下多一点，分布更均匀。
                float width = cam.aspect;
                float pick = Random.Range(0f, 2f * width + 2f);
                Vector2 viewport;
                if (pick < width) viewport = new Vector2(Random.Range(lo, hi), hi);                 // 上
                else if (pick < 2f * width) viewport = new Vector2(Random.Range(lo, hi), lo);       // 下
                else if (pick < 2f * width + 1f) viewport = new Vector2(lo, Random.Range(lo, hi));  // 左
                else viewport = new Vector2(hi, Random.Range(lo, hi));                              // 右

                Ray ray = cam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
                if (ground.Raycast(ray, out float distance))
                {
                    found = true;
                    return ray.GetPoint(distance);
                }
            }
            return Vector3.zero;
        }

        void OnRestarted() => accumulator = 0f;
    }
}
