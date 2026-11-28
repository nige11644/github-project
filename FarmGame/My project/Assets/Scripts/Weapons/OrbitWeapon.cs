using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 旋转飞斧：转一段时间（duration），停一段时间（cooldown），再转。
    /// 同一只敌人每 0.5 秒最多被砍一次。
    /// </summary>
    public class OrbitWeapon : WeaponBase
    {
        const float SpinSpeed = 220f;   // 度/秒
        const float BladeRadius = 0.5f;
        const float HitInterval = 0.5f;
        const float Knockback = 2f;

        readonly List<Transform> blades = new List<Transform>();
        readonly List<Enemy> hits = new List<Enemy>();
        readonly Dictionary<Enemy, float> lastHitTime = new Dictionary<Enemy, float>();
        Transform container;
        bool spinning;
        float phaseEndsAt;
        float angle;

        protected override void OnInit()
        {
            container = new GameObject($"Blades_{Data.id}").transform;
            spinning = false;
            phaseEndsAt = 0f;
        }

        // 飞斧自己管节奏（转 / 停），不走基类的冷却。
        protected override void Update()
        {
            if (Data == null || !Playing) return;

            float now = Time.time;
            if (now >= phaseEndsAt)
            {
                spinning = !spinning;
                phaseEndsAt = now + (spinning ? Current.duration : Cooldown);
                if (spinning) ShowBlades(Amount);
                else
                {
                    ShowBlades(0);
                    lastHitTime.Clear();
                }
            }

            if (spinning) Spin(now);
        }

        protected override bool Fire() => false; // 不使用

        void Spin(float now)
        {
            angle = Mathf.Repeat(angle + SpinSpeed * Time.deltaTime, 360f);
            int count = 0;
            foreach (var b in blades) if (b.gameObject.activeSelf) count++;
            if (count == 0) return;

            var enemies = EnemyManager.Instance;
            Vector3 center = Origin;
            for (int i = 0; i < count; i++)
            {
                float a = angle + 360f * i / count;
                Vector3 offset = Quaternion.Euler(0f, a, 0f) * Vector3.forward * Current.area;
                Transform blade = blades[i];
                blade.position = center + offset;
                blade.rotation = Quaternion.Euler(0f, a * 3f, 0f);

                if (enemies == null) continue;
                enemies.Query(blade.position, BladeRadius, hits);
                foreach (var enemy in hits)
                {
                    if (lastHitTime.TryGetValue(enemy, out float last) && now - last < HitInterval) continue;
                    lastHitTime[enemy] = now;
                    enemy.TakeDamage(Damage, offset, Knockback);
                }
            }
        }

        void ShowBlades(int count)
        {
            while (blades.Count < count)
            {
                var blade = Prims.Create(PrimitiveType.Cube, Data.color, new Vector3(0.7f, 0.15f, 0.35f),
                                         container, "Axe", false);
                blades.Add(blade.transform);
            }
            for (int i = 0; i < blades.Count; i++)
                blades[i].gameObject.SetActive(i < count);
        }

        protected override void OnLevelChanged()
        {
            // 正在转的话，立刻补上新增的飞斧。
            if (spinning) ShowBlades(Amount);
        }

        public override void Cleanup()
        {
            if (container != null) Destroy(container.gameObject);
            blades.Clear();
            lastHitTime.Clear();
        }
    }
}
