using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 毒池：在主角脚下留下一片区域，存在 duration 秒，每 0.5 秒对里面的敌人造成伤害。
    /// damage 是每秒伤害。数量 >1 时其余毒池放在主角周围。
    /// </summary>
    public class AreaWeapon : WeaponBase
    {
        const float TickInterval = 0.5f;

        class Pool
        {
            public Transform transform;
            public Vector3 center;
            public float radius;
            public float endsAt;
            public float nextTick;
        }

        readonly List<Pool> pools = new List<Pool>();
        readonly Stack<Transform> idle = new Stack<Transform>();
        readonly List<Enemy> hits = new List<Enemy>();
        Transform container;

        protected override void OnInit()
        {
            container = new GameObject($"Pools_{Data.id}").transform;
        }

        protected override bool Fire()
        {
            int count = Amount;
            float radius = Current.area;
            for (int i = 0; i < count; i++)
            {
                Vector3 center = transform.position;
                if (i > 0)
                {
                    Vector2 offset = Random.insideUnitCircle.normalized * radius * 1.5f;
                    center += new Vector3(offset.x, 0f, offset.y);
                }
                center.y = 0.03f;

                Transform model = idle.Count > 0 ? idle.Pop() : CreateModel();
                model.gameObject.SetActive(true);
                model.position = center;
                model.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);

                pools.Add(new Pool
                {
                    transform = model,
                    center = center,
                    radius = radius,
                    endsAt = Time.time + Current.duration,
                    nextTick = Time.time,
                });
            }
            return true;
        }

        protected override void Update()
        {
            base.Update();
            if (!Playing) return;

            float now = Time.time;
            var enemies = EnemyManager.Instance;
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                Pool p = pools[i];
                if (now >= p.endsAt)
                {
                    p.transform.gameObject.SetActive(false);
                    idle.Push(p.transform);
                    pools.RemoveAt(i);
                    continue;
                }

                if (enemies == null || now < p.nextTick) continue;
                p.nextTick = now + TickInterval;
                enemies.Query(p.center, p.radius, hits);
                float damage = Damage * TickInterval;
                foreach (var enemy in hits) enemy.TakeDamage(damage, Vector3.zero, 0f);
            }
        }

        Transform CreateModel()
        {
            var go = Prims.Create(PrimitiveType.Cylinder, Data.color, Vector3.one, container, "PoisonPool", false);
            return go.transform;
        }

        public override void Cleanup()
        {
            if (container != null) Destroy(container.gameObject);
            pools.Clear();
            idle.Clear();
        }
    }
}
