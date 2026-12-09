using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 战锤（野蛮人）：抡锤砸地，震伤身边一圈的敌人并把它们掀开。数量 ≥2 时隔 0.25 秒再砸一下。
    /// </summary>
    public class QuakeWeapon : WeaponBase
    {
        const float Knockback = 6f;
        readonly List<Enemy> hits = new List<Enemy>();

        protected override bool UsesAmountBonus => false;
        protected override string AttackAnimation => PlayerVisual.Slash;

        float nextSlamAt = -1f;

        protected override bool Fire()
        {
            Slam();
            if (Amount >= 2) nextSlamAt = Time.time + 0.25f;
            return true;
        }

        protected override void Update()
        {
            base.Update();
            if (nextSlamAt > 0f && Time.time >= nextSlamAt && Playing)
            {
                nextSlamAt = -1f;
                Slam();
            }
        }

        void Slam()
        {
            Vector3 at = transform.position;
            at.y = 0f;
            float radius = Current.area;
            Vfx.Ring(at, Data.color, 0.4f, radius, 0.3f);
            Vfx.ImpactFlash(at, radius * 0.9f, Data.color, 0.18f);
            Vfx.Debris(at, new Color(0.42f, 0.37f, 0.33f), 8, 3.5f);
            Vfx.Smoke(at, 3, new Color(0.35f, 0.32f, 0.3f, 0.5f), radius * 0.4f);
            CameraFollow.Shake(0.08f, 0.1f);

            var enemies = EnemyManager.Instance;
            if (enemies == null) return;
            enemies.Query(at, radius, hits);
            foreach (var e in hits)
            {
                if (e == null || !e.IsAlive) continue;
                Vector3 d = e.transform.position - at;
                d.y = 0f;
                if (d.magnitude > radius + e.Radius) continue;
                e.TakeDamage(Damage, d, Knockback, Data.displayName);
            }
        }
    }
}
