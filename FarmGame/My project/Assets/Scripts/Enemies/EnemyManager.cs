using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace CuteSurvivors
{
    /// <summary>
    /// 统一管理所有敌人：按种类分别复用对象、每帧移动和攻击、互相推开、碰到主角造成伤害。
    /// 其他系统通过它查询「最近的敌人」「某范围内的敌人」。
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        public static EnemyManager Instance { get; private set; }

        /// <summary>敌人被打死时触发（在回收之前，位置还有效），用于掉落经验等。</summary>
        public static event Action<Enemy> EnemyKilled;
        /// <summary>Boss 被打死时触发。</summary>
        public static event Action BossDefeated;

        [Header("移动")]
        [Tooltip("敌人之间互相推开的力度")]
        public float separationStrength = 4f;
        [Tooltip("击退衰减速度，越大越快停下")]
        public float knockbackDamping = 10f;
        [Tooltip("精英怪的颜色往金色偏多少")]
        [Range(0f, 1f)] public float eliteTint = 0.45f;

        public int Kills { get; private set; }
        public int ActiveCount => active.Count;
        /// <summary>场上的 Boss，没有则为 null。</summary>
        public Enemy Boss { get; private set; }

        /// <summary>场上所有 Boss（到点一起出场，可能同时有好几个）。</summary>
        public readonly List<Enemy> Bosses = new List<Enemy>();

        readonly List<Enemy> active = new List<Enemy>();
        readonly List<Enemy> neighbours = new List<Enemy>();
        readonly SpatialGrid grid = new SpatialGrid(2f);
        readonly Dictionary<string, ObjectPool<Enemy>> pools = new Dictionary<string, ObjectPool<Enemy>>();

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        /// <summary>生成一只敌人。scale 是体型倍率（精英用）。</summary>
        public Enemy Spawn(EnemyData data, Vector3 position, float health, float speed, float damage, int experience,
                           bool elite = false, float scale = 1f)
        {
            string key = $"{data.id}|{elite}|{scale:0.00}";
            var pool = GetPool(key, data, elite, scale);
            Enemy enemy = pool.Get();
            enemy.poolKey = key;

            position.y = 0f;
            enemy.transform.position = position;
            enemy.Setup(data, elite, health, speed, damage, experience, data.radius * scale);
            enemy.listIndex = active.Count;
            active.Add(enemy);

            if (enemy.IsBoss)
            {
                Boss = enemy;
                if (!Bosses.Contains(enemy)) Bosses.Add(enemy);
            }
            enemy.Emerge();
            if (enemy.IsBoss) BossDirector.OnSpawn(enemy);
            return enemy;
        }

        ObjectPool<Enemy> GetPool(string key, EnemyData data, bool elite, float scale)
        {
            if (pools.TryGetValue(key, out var pool)) return pool;
            pool = new ObjectPool<Enemy>(
                () => CreateModel(data, elite, scale),
                e => e.gameObject.SetActive(true),
                e => e.gameObject.SetActive(false),
                e => { if (e != null) Destroy(e.gameObject); },
                collectionCheck: false, defaultCapacity: 64, maxSize: 1000);
            pools[key] = pool;
            return pool;
        }

        Enemy CreateModel(EnemyData data, bool elite, float scale)
        {
            var root = new GameObject($"Enemy_{data.id}{(elite ? "_Elite" : "")}");
            root.transform.SetParent(transform, false);

            // 有 KayKit 模型就用模型（精英放大并染金色），没有就用下面的几何体原型。
            var library = ModelLibrary.Load();
            var entry = library != null ? library.Find(data.id) : null;
            if (entry != null)
            {
                ModelLibrary.Spawn(entry, root.transform, scale);
                var modelEnemy = root.AddComponent<Enemy>();
                if (elite) modelEnemy.SetTint(Color.Lerp(Color.white, new Color(1f, 0.8f, 0.25f), 0.6f));
                else if (data.tint != Color.white) modelEnemy.SetTint(data.tint);
                return modelEnemy;
            }

            // 几何体原型：根物体在地面上，几何体往上抬半个身高。

            Color color = elite ? Color.Lerp(data.color, new Color(1f, 0.85f, 0.2f), eliteTint) : data.color;
            Vector3 size = data.size * scale;
            var body = Prims.Create(data.shape, color, size, root.transform, "Body");
            bool tall = data.shape == PrimitiveType.Capsule || data.shape == PrimitiveType.Cylinder;
            body.transform.localPosition = new Vector3(0f, tall ? size.y : size.y * 0.5f, 0f);

            // 两只小眼睛，看得出朝向。
            float eyeY = (tall ? size.y * 1.4f : size.y * 0.65f);
            float eyeZ = Mathf.Max(size.x, size.z) * 0.45f;
            float eyeSize = Mathf.Max(0.12f, size.x * 0.15f);
            for (int side = -1; side <= 1; side += 2)
            {
                var eye = Prims.Create(PrimitiveType.Sphere, Color.white, Vector3.one * eyeSize, root.transform, "Eye", false);
                eye.transform.localPosition = new Vector3(side * size.x * 0.18f, eyeY, eyeZ);
            }

            return root.AddComponent<Enemy>();
        }

        public void Kill(Enemy enemy)
        {
            if (enemy.listIndex < 0) return;
            Kills++;
            EnemyKilled?.Invoke(enemy);
            bool wasBoss = enemy.IsBoss;
            bool wasCurrent = enemy == Boss;
            Vector3 deathAt = enemy.transform.position;
            Despawn(enemy);
            if (wasBoss)
            {
                BossDirector.OnDeath(enemy, deathAt);
                Bosses.Remove(enemy);
            }

            if (wasCurrent) Boss = Bosses.Count > 0 ? Bosses[Bosses.Count - 1] : null;
            if (wasBoss)
            {
                // 三个 Boss 全部打败才通关（顺序不限：提前召唤骷髅王也得把另外两个打完）
                BossesBeaten++;
                int left = RequiredBosses - BossesBeaten;
                if (left <= 0) BossDefeated?.Invoke();
                else HUD.Toast($"{enemy.Data.displayName} 被击败！宝箱掉落了 · 还剩 {left} 个 Boss");
            }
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
            Release(enemy);
        }

        void Release(Enemy enemy)
        {
            if (enemy.poolKey is string key && pools.TryGetValue(key, out var pool)) pool.Release(enemy);
            else Destroy(enemy.gameObject);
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
            float now = Time.time;
            Vector3 playerPos = gm.Player.position;
            PlayerHealth playerHealth = gm.PlayerHealth;

            // 1. 用当前位置重建网格。
            grid.Clear();
            foreach (var e in active) grid.Add(e);

            // 2. 移动和攻击。
            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                Transform t = e.transform;
                Vector3 pos = t.position;

                Vector3 toPlayer = playerPos - pos;
                toPlayer.y = 0f;
                float distance = toPlayer.magnitude;
                Vector3 chase = distance > 0.01f ? toPlayer / distance : Vector3.zero;

                // 还在从地里钻出来：原地不动、不攻击，只转向主角
                if (e.IsEmerging)
                {
                    if (chase != Vector3.zero) t.rotation = Quaternion.LookRotation(chase);
                    e.Tick();
                    continue;
                }

                Vector3 move = Behave(e, chase, distance, pos, dt, now);
                if (e.slowUntil > now) move *= e.slowFactor;
                Vector3 velocity = move + Separation(e, pos) + e.knockback;
                e.knockback = Vector3.Lerp(e.knockback, Vector3.zero, knockbackDamping * dt);

                pos += velocity * dt;
                pos.y = 0f;
                Obstacles.Resolve(ref pos, e.Radius * 0.8f); // 绕开墓碑、树干、石头
                t.position = pos;
                // Boss 冲锋 / 俯冲 / 吐息时朝着出招方向，不再一边冲一边扭头看主角
                Vector3 face = e.IsBoss ? BossDirector.Facing(e, chase) : chase;
                if (face != Vector3.zero) t.rotation = Quaternion.LookRotation(face);

                // 3. 碰到主角就造成伤害（主角自带受伤无敌时间）。自爆骷髅不靠碰撞，靠爆炸。
                if (playerHealth != null && distance < e.Radius + 0.5f && e.Data.behavior != EnemyBehavior.Exploder)
                    playerHealth.TakeDamage(e.ContactDamage);

                // 快贴上时先抬手挥砍，看起来是被砍中的而不是被撞到。
                if (distance < e.Radius + 1.4f && !e.IsBoss || e.IsBoss && distance < e.Radius + 2.5f)
                    e.PlayAttack(now);

                e.Tick();
            }

            // 4. 引信烧完的自爆骷髅（在循环外面处理，避免边遍历边删除）。
            if (exploding.Count > 0)
            {
                foreach (var e in exploding) Explode(e, playerPos, playerHealth);
                exploding.Clear();
            }
        }

        readonly List<Enemy> exploding = new List<Enemy>();
        EnemySpawner spawner;

        void Explode(Enemy e, Vector3 playerPos, PlayerHealth playerHealth)
        {
            if (e == null || e.listIndex < 0) return;
            Vector3 at = e.transform.position;
            float radius = e.Data.explodeRadius;
            Color fire = new Color(1f, 0.45f, 0.15f);
            Vfx.Flash(at + Vector3.up, fire, 9f, 5f, 0.25f);
            Vfx.ImpactFlash(at, radius, fire, 0.25f);
            Vfx.Ring(at, fire, 0.3f, radius, 0.3f);
            Vfx.Burst(at + Vector3.up * 0.5f, fire, 30, 7f, 0.3f, 0.6f, true);
            Vfx.Smoke(at, 6, new Color(0.25f, 0.22f, 0.22f, 0.6f), 1.4f);
            Vfx.Scorch(at, radius * 0.8f, new Color(0.08f, 0.05f, 0.04f, 0.6f), 4f);
            Sfx.Boom();
            CameraFollow.Shake(0.18f, 0.15f);
            Vector3 d = playerPos - at;
            d.y = 0f;
            if (playerHealth != null && d.magnitude < radius)
                playerHealth.TakeDamage(e.ContactDamage * e.Data.explodeDamageMultiplier);
            Kill(e);
        }

        /// <summary>按敌人类型算出这一帧想怎么走，顺便处理射击、冲锋。</summary>
        Vector3 Behave(Enemy e, Vector3 chase, float distance, Vector3 pos, float dt, float now)
        {
            EnemyData data = e.Data;
            switch (data.behavior)
            {
                case EnemyBehavior.Ranged:
                {
                    e.actionTimer -= dt;
                    if (e.actionTimer <= 0f && distance <= data.preferredDistance * 1.3f && EnemyProjectiles.Instance != null)
                    {
                        float damage = data.projectileDamage * (e.ContactDamage / Mathf.Max(0.01f, data.contactDamage));
                        EnemyProjectiles.Instance.Fire(pos, chase, data.projectileSpeed, damage);
                        e.actionTimer = data.shootInterval;
                        e.PlayCast();
                    }

                    if (distance > data.preferredDistance) return chase * e.MoveSpeed;
                    if (distance < data.preferredDistance * 0.7f) return -chase * e.MoveSpeed * 0.6f;
                    return Vector3.zero;
                }

                case EnemyBehavior.Boss:
                    // 出场演出、招式和二阶段都交给 Boss 导演
                    return BossDirector.Steer(e, pos, chase, distance, dt, now);

                case (EnemyBehavior)(-1): // 旧的 Boss 逻辑（只会冲锋），留着对照
                {
                    if (now < e.dashUntil) return e.dashDirection * e.MoveSpeed * data.dashSpeedMultiplier;
                    e.SetDashing(false);

                    e.actionTimer -= dt;
                    if (e.actionTimer <= 0f && chase != Vector3.zero)
                    {
                        e.dashDirection = chase;
                        e.dashUntil = now + data.dashDuration;
                        e.actionTimer = data.dashInterval;
                        e.SetDashing(true);
                    }
                    return chase * e.MoveSpeed;
                }

                case EnemyBehavior.Charger:
                {
                    // 冲锋中
                    if (now < e.dashUntil) return e.dashDirection * e.MoveSpeed * data.dashSpeedMultiplier;
                    // 蓄力中：原地不动、一闪一闪，结束时朝主角猛冲
                    if (e.windupUntil > 0f)
                    {
                        if (now < e.windupUntil)
                        {
                            if (Mathf.Repeat(now, 0.16f) < dt) e.Blink();
                            return Vector3.zero;
                        }
                        e.windupUntil = 0f;
                        e.dashDirection = chase;
                        e.dashUntil = now + data.dashDuration;
                        e.SetDashing(true);
                        return chase * e.MoveSpeed * data.dashSpeedMultiplier;
                    }
                    e.SetDashing(false);
                    e.actionTimer -= dt;
                    if (e.actionTimer <= 0f && distance < 12f && chase != Vector3.zero)
                    {
                        e.actionTimer = data.dashInterval;
                        e.windupUntil = now + 0.55f;
                        Vfx.Telegraph(pos + chase * 3f, 1.2f, new Color(1f, 0.3f, 0.2f), 0.55f);
                        return Vector3.zero;
                    }
                    return chase * e.MoveSpeed;
                }

                case EnemyBehavior.Exploder:
                {
                    if (e.fuseAt > 0f)
                    {
                        // 引信在烧：原地狂闪，烧完就炸
                        if (Mathf.Repeat(now, 0.1f) < dt) e.Blink();
                        if (now >= e.fuseAt && !exploding.Contains(e)) exploding.Add(e);
                        return Vector3.zero;
                    }
                    if (distance < 1.9f)
                    {
                        e.fuseAt = now + 0.6f;
                        Vfx.Telegraph(pos, data.explodeRadius, new Color(1f, 0.35f, 0.1f), 0.6f);
                        return Vector3.zero;
                    }
                    return chase * e.MoveSpeed;
                }

                case EnemyBehavior.Summoner:
                {
                    e.actionTimer -= dt;
                    if (e.actionTimer <= 0f && distance < 15f && data.summon != null)
                    {
                        e.actionTimer = data.shootInterval;
                        e.PlayCast();
                        Vfx.MagicCircle(pos, 2.2f, new Color(0.7f, 0.35f, 1f), 1.2f);
                        if (spawner == null) spawner = FindAnyObjectByType<EnemySpawner>();
                        if (spawner != null && ActiveCount < 400)
                            for (int k = 0; k < data.summonCount; k++)
                            {
                                float a = (k / (float)data.summonCount) * Mathf.PI * 2f + now;
                                spawner.SpawnAt(data.summon, pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.2f, false);
                            }
                    }
                    if (distance > data.preferredDistance) return chase * e.MoveSpeed;
                    if (distance < data.preferredDistance * 0.7f) return -chase * e.MoveSpeed * 0.7f;
                    return Vector3.zero;
                }

                default:
                    return chase * e.MoveSpeed;
            }
        }

        Vector3 Separation(Enemy self, Vector3 pos)
        {
            grid.Query(pos, self.Radius, neighbours);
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
                float overlap = self.Radius + other.Radius - Mathf.Sqrt(sqr);
                // 大块头不太会被小怪推动。
                float weight = other.Radius / (self.Radius + other.Radius);
                if (overlap > 0f) push += away.normalized * overlap * weight * 2f;
            }
            return push * separationStrength;
        }

        /// <summary>通关需要打败的 Boss 数（由刷怪器按波次表设置：中期 Boss + 最终 Boss）。</summary>
        public static int RequiredBosses = 1;
        /// <summary>这一局已经打败的 Boss 数。</summary>
        public static int BossesBeaten { get; private set; }

        void OnRestarted()
        {
            BossesBeaten = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var e = active[i];
                e.listIndex = -1;
                Release(e);
            }
            active.Clear();
            grid.Clear();
            Kills = 0;
            Boss = null;
            Bosses.Clear();
        }
    }
}
