using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 回旋镖：朝最近的敌人（没有就朝面前）飞出 area 米，再飞回主角手里。
    /// 一路穿透，去程和回程各能打中同一只敌人一次。
    /// </summary>
    public class BoomerangWeapon : WeaponBase
    {
        const float HitRadius = 0.45f;
        const float Knockback = 2f;
        const float SpreadAngle = 25f;
        const float SearchRange = 12f;

        class Flying
        {
            public Transform transform;
            public Vector3 direction;
            public float travelled;
            public bool returning;
            public readonly HashSet<Enemy> hitOut = new HashSet<Enemy>();
            public readonly HashSet<Enemy> hitBack = new HashSet<Enemy>();
        }

        readonly List<Flying> flying = new List<Flying>();
        readonly Stack<Transform> idle = new Stack<Transform>();
        readonly List<Enemy> hits = new List<Enemy>();
        Transform container;

        protected override void OnInit()
        {
            container = new GameObject($"Boomerangs_{Data.id}").transform;
        }

        protected override string AttackAnimation => PlayerVisual.Throw;

        protected override bool Fire()
        {
            Vector3 aim = Facing;
            var enemies = EnemyManager.Instance;
            if (enemies != null)
            {
                Enemy target = enemies.FindNearest(transform.position, SearchRange);
                if (target != null) aim = Flat(target.transform.position - Origin, Facing);
            }

            int count = Amount;
            for (int i = 0; i < count; i++)
            {
                var f = new Flying
                {
                    transform = GetModel(),
                    direction = Spread(aim, i, count, SpreadAngle),
                };
                f.transform.position = Origin;
                flying.Add(f);
            }
            return true;
        }

        protected override void Update()
        {
            base.Update(); // 冷却和发射
            if (!Playing) return;

            float dt = Time.deltaTime;
            float speed = Current.speed;
            Vector3 home = Origin;
            var enemies = EnemyManager.Instance;

            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Flying f = flying[i];
                Vector3 pos = f.transform.position;

                if (!f.returning)
                {
                    pos += f.direction * speed * dt;
                    f.travelled += speed * dt;
                    if (f.travelled >= Current.area) f.returning = true;
                }
                else
                {
                    Vector3 toHome = home - pos;
                    toHome.y = 0f;
                    float step = speed * 1.2f * dt;
                    if (toHome.magnitude <= Mathf.Max(step, 0.6f))
                    {
                        Recycle(i);
                        continue;
                    }
                    pos += toHome.normalized * step;
                }

                f.transform.position = pos;
                f.transform.Rotate(0f, 900f * dt, 0f, Space.World);

                if (enemies == null) continue;
                var alreadyHit = f.returning ? f.hitBack : f.hitOut;
                enemies.Query(pos, HitRadius, hits);
                foreach (var enemy in hits)
                {
                    if (!alreadyHit.Add(enemy)) continue;
                    enemy.TakeDamage(Damage, enemy.transform.position - pos, Knockback, Data.displayName);
                }
            }
        }

        Transform GetModel()
        {
            Transform t = idle.Count > 0 ? idle.Pop() : CreateModel();
            t.position = Origin;
            t.gameObject.SetActive(true);
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null) trail.Clear();
            return t;
        }

        Transform CreateModel()
        {
            // 两根短棍拼成 V 字形。
            var root = new GameObject("Boomerang").transform;
            root.SetParent(container, false);
            var a = Prims.Create(PrimitiveType.Cube, Data.color, new Vector3(0.7f, 0.1f, 0.18f), root, "ArmA", false);
            a.transform.localPosition = new Vector3(0.2f, 0f, 0.12f);
            a.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            var b = Prims.Create(PrimitiveType.Cube, Data.color, new Vector3(0.7f, 0.1f, 0.18f), root, "ArmB", false);
            b.transform.localPosition = new Vector3(-0.2f, 0f, 0.12f);
            b.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
            Vfx.AddTrail(root.gameObject, Data.color, 0.35f, 0.2f);
            return root;
        }

        void Recycle(int index)
        {
            Flying f = flying[index];
            f.transform.gameObject.SetActive(false);
            idle.Push(f.transform);
            flying.RemoveAt(index);
        }

        public override void Cleanup()
        {
            if (container != null) Destroy(container.gameObject);
            flying.Clear();
            idle.Clear();
        }
    }
}
