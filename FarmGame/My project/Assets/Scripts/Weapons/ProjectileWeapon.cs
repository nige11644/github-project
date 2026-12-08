using UnityEngine;
using UnityEngine.Pool;

namespace CuteSurvivors
{
    /// <summary>魔法飞弹：射向最近的敌人，多发时左右展开。</summary>
    public class ProjectileWeapon : WeaponBase
    {
        const float Range = 14f;
        const float Lifetime = 2f;
        const float Knockback = 1.5f;
        const float SpreadAngle = 12f;

        ObjectPool<Projectile> pool;
        Transform container;

        protected override void OnInit()
        {
            container = new GameObject($"Projectiles_{Data.id}").transform;
            pool = new ObjectPool<Projectile>(
                CreateProjectile,
                p => p.gameObject.SetActive(true),
                p => p.gameObject.SetActive(false),
                p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false, defaultCapacity: 32, maxSize: 500);
        }

        Projectile CreateProjectile()
        {
            var go = Prims.Create(PrimitiveType.Sphere, Data.color, Vector3.one * 0.35f, container, "MagicMissile", false);
            Vfx.AddTrail(go, Data.color, 0.3f, 0.18f);
            return go.AddComponent<Projectile>();
        }

        protected override string AttackAnimation => PlayerVisual.Shoot;

        protected override bool Fire()
        {
            var enemies = EnemyManager.Instance;
            if (enemies == null) return false;
            Enemy target = enemies.FindNearest(transform.position, Range);
            if (target == null) return false;

            Vector3 aim = Flat(target.transform.position - Origin, Facing);
            int count = Amount;
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Spread(aim, i, count, SpreadAngle);
                pool.Get().Launch(Origin + direction * 0.6f, direction, Current.speed, Damage, Knockback,
                                  Lifetime, Current.pierce, pool.Release, Data.displayName);
            }
            return true;
        }

        public override void Cleanup()
        {
            if (container != null) Destroy(container.gameObject);
            pool?.Clear();
        }
    }
}
