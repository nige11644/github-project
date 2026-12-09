using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>挥砍：向面朝方向扇形挥一下，打中范围内所有敌人。数量 ≥2 时前后都砍。</summary>
    public class SlashWeapon : WeaponBase
    {
        const float HalfAngle = 60f;
        const float Knockback = 3f;
        const float FxTime = 0.12f;

        readonly List<Enemy> hits = new List<Enemy>();

        // 挥砍的「数量」是砍几个方向，不受多重卷轴影响。
        protected override bool UsesAmountBonus => false;

        protected override void OnInit()
        {
            // 刀光由 Vfx.Arc 统一复用，这里不用再建特效对象。
        }

        protected override string AttackAnimation => PlayerVisual.Slash;

        protected override bool Fire()
        {
            float radius = Current.area;
            // 朝最近的敌人砍（背后有怪会回身砍），附近没怪才朝面朝方向
            Vector3 forward = AimDirection(radius + 2.5f);
            aimUsed = forward;
            int sides = Amount >= 2 ? 2 : 1;
            for (int i = 0; i < sides; i++)
            {
                Vector3 direction = i == 0 ? forward : -forward;
                HitArc(direction, radius);
                ShowFx(direction, radius);
            }
            return true; // 没打到也照样挥，手感更好
        }

        void HitArc(Vector3 direction, float radius)
        {
            var enemies = EnemyManager.Instance;
            if (enemies == null) return;

            Vector3 origin = Origin;
            float minDot = Mathf.Cos(HalfAngle * Mathf.Deg2Rad);
            enemies.Query(origin, radius, hits);
            foreach (var enemy in hits)
            {
                Vector3 toEnemy = enemy.transform.position - origin;
                toEnemy.y = 0f;
                bool inArc = toEnemy.sqrMagnitude < 0.25f || Vector3.Dot(toEnemy.normalized, direction) >= minDot;
                if (inArc) enemy.TakeDamage(Damage, toEnemy, Knockback, Data.displayName);
            }
        }

        void ShowFx(Vector3 direction, float radius)
        {
            Vector3 position = transform.position;
            position.y = 0.6f;
            Vfx.Arc(position, direction, radius, Data.color, FxTime + 0.05f);
            Vfx.Burst(position + direction * radius * 0.8f, Data.color, 6, 5f, 0.15f, 0.25f);
        }

        public override void Cleanup() { }
    }
}
