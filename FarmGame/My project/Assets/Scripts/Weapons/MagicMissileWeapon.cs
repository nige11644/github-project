using UnityEngine;
using UnityEngine.Pool;

namespace CuteSurvivors
{
    /// <summary>
    /// 魔法飞弹：按冷却自动射向最近的敌人。挂在主角身上。
    /// 阶段 2 会抽出 WeaponBase 和 WeaponData，数值改成用数据文件配置。
    /// </summary>
    public class MagicMissileWeapon : MonoBehaviour
    {
        [Header("数值")]
        public float damage = 10f;
        [Tooltip("两次发射的间隔，秒")]
        public float cooldown = 1f;
        [Tooltip("索敌范围，超出不打")]
        public float range = 14f;
        public float projectileSpeed = 14f;
        public float projectileLifetime = 2f;
        public float knockback = 1.5f;
        [Tooltip("每次发射几发")]
        public int amount = 1;
        [Tooltip("每发能穿透几只敌人")]
        public int pierce = 0;
        [Tooltip("多发时每发之间的夹角")]
        public float spreadAngle = 12f;

        [Header("外观（阶段 1 原型）")]
        public Color projectileColor = new Color(0.45f, 0.85f, 1f);
        public float projectileScale = 0.35f;

        float timer;
        ObjectPool<Projectile> pool;
        Material projectileMaterial;
        Transform container;

        void Awake()
        {
            container = new GameObject("Projectiles_MagicMissile").transform;
            pool = new ObjectPool<Projectile>(
                CreateProjectile,
                p => p.gameObject.SetActive(true),
                p => p.gameObject.SetActive(false),
                p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: 32,
                maxSize: 500);
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        Projectile CreateProjectile()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "MagicMissile";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * projectileScale;
            var renderer = go.GetComponent<Renderer>();
            if (projectileMaterial == null)
                projectileMaterial = new Material(renderer.sharedMaterial) { color = projectileColor };
            renderer.sharedMaterial = projectileMaterial;
            go.transform.SetParent(container, false);
            return go.AddComponent<Projectile>();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var enemies = EnemyManager.Instance;
            if (gm == null || enemies == null || !gm.IsPlaying) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            Enemy target = enemies.FindNearest(transform.position, range);
            if (target == null)
            {
                timer = 0.1f; // 没有目标时稍后再找，不浪费冷却
                return;
            }
            timer = cooldown;

            Vector3 origin = transform.position;
            origin.y = 0.6f;
            Vector3 aim = target.transform.position - origin;
            aim.y = 0f;
            aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : transform.forward;

            for (int i = 0; i < amount; i++)
            {
                float angle = spreadAngle * (i - (amount - 1) * 0.5f);
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * aim;
                var projectile = pool.Get();
                projectile.Launch(origin + direction * 0.6f, direction, projectileSpeed, damage, knockback,
                                  projectileLifetime, pierce, pool.Release);
            }
        }

        void OnRestarted() => timer = 0f;
    }
}
