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
            // 长弓射箭、盗贼扔飞刀：用奇幻武器包的箭和匕首模型；魔法飞弹还是发光的球
            string model = Data.id == "longbow" ? "fw_arrow" : Data.id == "throwing_knives" ? "fw_dagger" : null;
            var library = model != null ? ModelLibrary.Load() : null;
            GameObject go = library != null ? library.SpawnAligned(model, container, Data.id == "longbow" ? 1.2f : 0.75f) : null;
            if (go != null)
            {
                Vfx.AddTrail(go, Data.color, 0.12f, 0.12f);
                return go.AddComponent<Projectile>();
            }
            // 魔法飞弹：发光法球（柔光 + 星芒）+ 拖尾；贴图没生成时退回纯色小球
            go = new GameObject("MagicMissile");
            go.transform.SetParent(container, false);
            // 有 Cartoon FX 就用它的发光核心（循环粒子），没有用自己的发光法球，再没有用纯色小球
            var lib = VfxLibrary.Load();
            if (Vfx.Attach(lib != null ? lib.cfxMissile : null, go.transform, 0.6f) == null
                && !Vfx.GlowOrb(go.transform, Data.color, 0.42f))
                Prims.Create(PrimitiveType.Sphere, Data.color, Vector3.one * 0.35f, go.transform, "Ball", false);
            Vfx.AddTrail(go, Data.color, 0.35f, 0.22f);
            var missile = go.AddComponent<Projectile>();
            missile.hitColor = Data.color;
            return missile;
        }

        protected override string AttackAnimation => Data != null && Data.id == "throwing_knives" ? PlayerVisual.Throw : PlayerVisual.Shoot;

        protected override bool Fire()
        {
            var enemies = EnemyManager.Instance;
            if (enemies == null) return false;
            Enemy target = enemies.FindNearest(transform.position, Range);
            if (target == null) return false;

            Vector3 aim = Flat(target.transform.position - Origin, Facing);
            aimUsed = aim;
            int count = Amount;
            Vfx.Muzzle(Origin, aim, Data.color, 1.1f);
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
