using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 战锤（野蛮人）：朝面前抡锤砸地。先是一道从上往下的粗刀光（抡锤），0.1 秒后锤子落地：
    /// 落点在身前，炸开撞击特效、焦痕、碎石，震伤落点一圈的敌人并掀开；贴身的敌人也会被锤柄扫到。
    /// 数量 ≥2 时隔 0.3 秒再砸一下（第二锤稍微偏一点角度）。
    /// </summary>
    public class QuakeWeapon : WeaponBase
    {
        const float Knockback = 7f;
        const float ImpactDelay = 0.1f;
        readonly List<Enemy> hits = new List<Enemy>();

        protected override bool UsesAmountBonus => false;
        protected override string AttackAnimation => PlayerVisual.Slash;

        float nextSwingAt = -1f;
        float impactAt = -1f;
        Vector3 impactDir;

        protected override bool Fire()
        {
            Swing(Facing);
            if (Amount >= 2) nextSwingAt = Time.time + 0.3f;
            return true;
        }

        protected override void Update()
        {
            base.Update();
            if (!Playing) return;
            if (impactAt > 0f && Time.time >= impactAt)
            {
                impactAt = -1f;
                Impact(impactDir);
            }
            if (nextSwingAt > 0f && Time.time >= nextSwingAt)
            {
                nextSwingAt = -1f;
                Swing(Quaternion.Euler(0f, 20f, 0f) * Facing);
            }
        }

        /// <summary>抡锤：身前一道从上往下的粗刀光，落地在 ImpactDelay 秒后。</summary>
        void Swing(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();
            float radius = Current.area;
            Vector3 front = transform.position + dir * radius * 0.45f + Vector3.up * 1.1f;
            if (!Vfx.HeavySlash(front, dir, radius * 0.8f, false))
                Vfx.Swing(transform.position + Vector3.up * 0.6f, dir, radius * 0.9f, Data.color, 120f, null, 0.1f);
            impactDir = dir;
            impactAt = Time.time + ImpactDelay;
        }

        /// <summary>锤子落地：落点在身前，范围伤害 + 撞击特效。</summary>
        void Impact(Vector3 dir)
        {
            float radius = Current.area;
            Vector3 at = transform.position + dir * radius * 0.55f;
            at.y = 0f;
            float blast = radius * 0.7f;

            if (!Vfx.ImpactPrefab(at + Vector3.up * 0.25f, blast * 0.45f))
                Vfx.ImpactFlash(at, blast, Data.color, 0.18f);
            Vfx.Ring(at, Data.color, 0.3f, blast, 0.25f);
            Vfx.Scorch(at, blast * 0.6f, new Color(0.08f, 0.06f, 0.05f, 0.7f), 2.5f);
            Vfx.Debris(at, new Color(0.42f, 0.37f, 0.33f), 10, 4.5f);
            Vfx.Smoke(at, 4, new Color(0.38f, 0.34f, 0.3f, 0.55f), blast * 0.5f);
            CameraFollow.Shake(0.12f, 0.12f);

            var enemies = EnemyManager.Instance;
            if (enemies == null) return;
            // 落点一圈 + 主角身边一小圈（贴身的敌人被锤柄扫到）
            Vector3 self = transform.position;
            self.y = 0f;
            enemies.Query((at + self) * 0.5f, radius + 1f, hits);
            bool any = false;
            foreach (var e in hits)
            {
                if (e == null || !e.IsAlive) continue;
                Vector3 p = e.transform.position;
                p.y = 0f;
                bool inBlast = (p - at).magnitude <= blast + e.Radius;
                bool inReach = (p - self).magnitude <= 1.3f + e.Radius && Vector3.Dot(p - self, dir) > -0.3f;
                if (!inBlast && !inReach) continue;
                Vector3 push = inBlast ? p - at : dir;
                e.TakeDamage(Damage, push, Knockback, Data.displayName);
                any = true;
            }
            if (any) HitStop.Do(0.03f);
        }
    }
}
