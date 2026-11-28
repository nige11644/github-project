using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace CuteSurvivors
{
    /// <summary>
    /// 统一管理所有敌人：对象池、每帧移动、互相推开、碰到主角造成伤害。
    /// 其他系统通过它查询「最近的敌人」「某范围内的敌人」。
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        public static EnemyManager Instance { get; private set; }

        /// <summary>敌人被打死时触发（在回收之前，位置还有效），用于掉落经验等。</summary>
        public static event Action<Enemy> EnemyKilled;

        [Header("移动")]
        [Tooltip("敌人之间互相推开的力度")]
        public float separationStrength = 4f;
        [Tooltip("击退衰减速度，越大越快停下")]
        public float knockbackDamping = 10f;
        public float enemyHeight = 0.5f;

        [Header("外观（阶段 1 原型）")]
        public Color enemyColor = new Color(0.9f, 0.35f, 0.35f);

        public int Kills { get; private set; }
        public int ActiveCount => active.Count;

        readonly List<Enemy> active = new List<Enemy>();
        readonly List<Enemy> neighbours = new List<Enemy>();
        readonly SpatialGrid grid = new SpatialGrid(2f);
        ObjectPool<Enemy> pool;
        Material enemyMaterial;

        void Awake()
        {
            Instance = this;
            pool = new ObjectPool<Enemy>(
                CreateEnemy,
                e => e.gameObject.SetActive(true),
                e => e.gameObject.SetActive(false),
                e => { if (e != null) Destroy(e.gameObject); },
                collectionCheck: false,
                defaultCapacity: 128,
                maxSize: 1000);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        Enemy CreateEnemy()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Enemy";
            DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            if (enemyMaterial == null)
                enemyMaterial = new Material(renderer.sharedMaterial) { color = enemyColor };
            renderer.sharedMaterial = enemyMaterial;
            go.transform.SetParent(transform, false);
            return go.AddComponent<Enemy>();
        }

        public Enemy Spawn(Vector3 position, float health, float speed, float damage, int experience = 1)
        {
            var enemy = pool.Get();
            position.y = enemyHeight;
            enemy.transform.position = position;
            enemy.ResetEnemy(health, speed, damage, experience);
            enemy.listIndex = active.Count;
            active.Add(enemy);
            return enemy;
        }

        public void Kill(Enemy enemy)
        {
            Kills++;
            EnemyKilled?.Invoke(enemy);
            Despawn(enemy);
        }

        void Despawn(Enemy enemy)
        {
            int i = enemy.listIndex;
            if (i < 0 || i >= active.Count || active[i] != enemy) return;

            // 和最后一个交换后删除，O(1)。
            int last = active.Count - 1;
            if (i != last)
            {
                active[i] = active[last];
                active[i].listIndex = i;
            }
            active.RemoveAt(last);
            enemy.listIndex = -1;
            pool.Release(enemy);
        }

        /// <summary>找离 position 最近、且在 maxRange 内的敌人，没有返回 null。</summary>
        public Enemy FindNearest(Vector3 position, float maxRange)
        {
            Enemy best = null;
            float bestSqr = maxRange * maxRange;
            foreach (var e in active)
            {
                Vector3 d = e.transform.position - position;
                float sqr = d.x * d.x + d.z * d.z;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = e;
                }
            }
            return best;
        }

        /// <summary>找出与圆相交的敌人，结果写进 results。</summary>
        public void Query(Vector3 center, float radius, List<Enemy> results) => grid.Query(center, radius, results);

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying || gm.Player == null) return;

            float dt = Time.deltaTime;
            Vector3 playerPos = gm.Player.position;
            PlayerHealth playerHealth = gm.PlayerHealth;

            // 1. 用当前位置重建网格。
            grid.Clear();
            foreach (var e in active) grid.Add(e);

            // 2. 移动每只敌人。
            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                Transform t = e.transform;
                Vector3 pos = t.position;

                Vector3 toPlayer = playerPos - pos;
                toPlayer.y = 0f;
                float distance = toPlayer.magnitude;
                Vector3 chase = distance > 0.01f ? toPlayer / distance : Vector3.zero;

                Vector3 velocity = chase * e.moveSpeed + Separation(e, pos) + e.knockback;
                e.knockback = Vector3.Lerp(e.knockback, Vector3.zero, knockbackDamping * dt);

                pos += velocity * dt;
                pos.y = enemyHeight;
                t.position = pos;
                if (chase != Vector3.zero) t.rotation = Quaternion.LookRotation(chase);

                // 3. 碰到主角就造成伤害（主角自带受伤无敌时间）。
                if (playerHealth != null && distance < e.radius + 0.5f)
                    playerHealth.TakeDamage(e.contactDamage);

                e.Tick();
            }
        }

        Vector3 Separation(Enemy self, Vector3 pos)
        {
            grid.Query(pos, self.radius, neighbours);
            Vector3 push = Vector3.zero;
            foreach (var other in neighbours)
            {
                if (other == self) continue;
                Vector3 away = pos - other.transform.position;
                away.y = 0f;
                float sqr = away.sqrMagnitude;
                if (sqr < 0.0001f)
                {
                    // 完全重叠时随便给个方向。
                    away = new Vector3(UnityEngine.Random.value - 0.5f, 0f, UnityEngine.Random.value - 0.5f);
                    sqr = away.sqrMagnitude;
                }
                float overlap = self.radius + other.radius - Mathf.Sqrt(sqr);
                if (overlap > 0f) push += away.normalized * overlap;
            }
            return push * separationStrength;
        }

        void OnRestarted()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var e = active[i];
                e.listIndex = -1;
                pool.Release(e);
            }
            active.Clear();
            grid.Clear();
            Kills = 0;
        }
    }
}
