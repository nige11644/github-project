using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 直线飞行的子弹。用空间网格判断打中谁，不用物理碰撞。
    /// 由武器的对象池创建和回收。
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        public float radius = 0.3f;

        Vector3 velocity;
        float damage;
        float knockback;
        float lifeLeft;
        int pierceLeft;
        Action<Projectile> release;
        bool released;
        TrailRenderer trail;

        readonly List<Enemy> hits = new List<Enemy>();
        readonly HashSet<Enemy> alreadyHit = new HashSet<Enemy>();

        /// <param name="pierce">还能再穿透几只敌人，0 表示打中第一只就消失。</param>
        string source;

        public void Launch(Vector3 position, Vector3 direction, float speed, float damage, float knockback,
                           float lifetime, int pierce, Action<Projectile> releaseToPool, string sourceName = null)
        {
            source = sourceName;
            transform.position = position;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(direction);
            velocity = direction * speed;
            this.damage = damage;
            this.knockback = knockback;
            lifeLeft = lifetime;
            pierceLeft = pierce;
            release = releaseToPool;
            released = false;
            alreadyHit.Clear();
            if (trail == null) trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.Clear(); // 复用的子弹不要从上一个位置拖出一条线
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (released || (gm != null && !gm.IsPlaying)) return;

            float dt = Time.deltaTime;
            transform.position += velocity * dt;
            lifeLeft -= dt;
            if (lifeLeft <= 0f)
            {
                Release();
                return;
            }

            var enemies = EnemyManager.Instance;
            if (enemies == null) return;

            enemies.Query(transform.position, radius, hits);
            foreach (var enemy in hits)
            {
                if (!enemy.IsAlive || alreadyHit.Contains(enemy)) continue;
                alreadyHit.Add(enemy);
                enemy.TakeDamage(damage, velocity, knockback, source);
                if (hitColor.a > 0f)
                {
                    // 法球命中：Cartoon FX 的发光撞击；没有就炸一团同色碎光 + 星芒
                    if (!Vfx.Cfx(l => l.cfxMagicHit, transform.position, 0.7f))
                    {
                        Vfx.Burst(transform.position, hitColor, 8, 4f, 0.18f, 0.3f);
                        Vfx.HitStar(transform.position, hitColor, 1.2f);
                    }
                }

                if (pierceLeft <= 0)
                {
                    Release();
                    return;
                }
                pierceLeft--;
            }
        }

        /// <summary>命中时炸开的颜色（魔法飞弹用；透明表示不额外放特效）。</summary>
        public Color hitColor = new Color(0f, 0f, 0f, 0f);

        void Release()
        {
            if (released) return;
            released = true;
            release?.Invoke(this);
        }
    }
}
