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

        protected override string AttackAnimation => PlayerVisual.Throw;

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
                // 第一个子物体是地上的柔光（或旧的实心圆盘），第二个是冒泡粒子。
                Transform glow = model.GetChild(0);
                glow.localScale = glow.name == "Glow" && glow.GetComponent<MeshFilter>().sharedMesh.name == "VfxSpriteQuad"
                    ? new Vector3(radius * 2.6f, radius * 2.6f, 1f)
                    : new Vector3(radius * 2f, 0.02f, radius * 2f);
                // 冒起一团毒雾（Cartoon FX）
                Vfx.Cfx(l => l.cfxPoisonCloud, center + Vector3.up * 0.2f, Mathf.Max(0.6f, radius * 0.45f));
                var bubbles = model.GetComponentInChildren<ParticleSystem>();
                if (bubbles != null)
                {
                    var shape = bubbles.shape;
                    shape.radius = radius * 0.9f;
                    bubbles.Clear();
                    bubbles.Play();
                }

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
                foreach (var enemy in hits) enemy.TakeDamage(damage, Vector3.zero, 0f, Data.displayName);
            }
        }

        Transform CreateModel()
        {
            var root = new GameObject("PoisonPool").transform;
            root.SetParent(container, false);

            // 地上一片边缘渐隐的柔光；没有贴图清单时才退回硬边的实心圆盘
            Color soft = Data.color;
            soft.a = 0.55f;
            if (Vfx.FlatGlow(root, soft) != null)
            {
                Vfx.CreateBubbles(root, Data.color, Current.area);
                return root;
            }
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Glow";
            DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(root, false);
            var renderer = disc.GetComponent<Renderer>();
            renderer.sharedMaterial = Vfx.SolidMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color glow = Data.color;
            glow.a = 0.35f;
            Vfx.Tint(renderer, glow);

            Vfx.CreateBubbles(root, Data.color, Current.area);
            return root;
        }

        public override void Cleanup()
        {
            if (container != null) Destroy(container.gameObject);
            pools.Clear();
            idle.Clear();
        }
    }
}
