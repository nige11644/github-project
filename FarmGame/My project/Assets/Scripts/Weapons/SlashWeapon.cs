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
        EffectPool fx;

        // 挥砍的「数量」是砍几个方向，不受多重卷轴影响。
        protected override bool UsesAmountBonus => false;

        protected override void OnInit()
        {
            fx = new EffectPool(() => Prims.Create(PrimitiveType.Cylinder, Data.color, Vector3.one, null, "SlashFx", false));
        }

        protected override bool Fire()
        {
            float radius = Current.area;
            Vector3 forward = Flat(Facing, Vector3.forward);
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
                if (inArc) enemy.TakeDamage(Damage, toEnemy, Knockback);
            }
        }

        void ShowFx(Vector3 direction, float radius)
        {
            var effect = fx.Get();
            Transform t = effect.transform;
            Vector3 position = transform.position + direction * radius * 0.55f;
            position.y = 0.15f;
            t.position = position;
            t.rotation = Quaternion.LookRotation(direction);
            t.localScale = new Vector3(radius * 1.4f, 0.02f, radius * 1.1f);
            effect.Show(FxTime);
        }

        public override void Cleanup() => fx?.DestroyAll();
    }
}
