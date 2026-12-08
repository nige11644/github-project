using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>落雷：从附近（area 米内）随机挑几只敌人，各劈一道雷。</summary>
    public class StrikeWeapon : WeaponBase
    {
        const float FxTime = 0.12f;

        readonly List<Enemy> candidates = new List<Enemy>();

        protected override void OnInit()
        {
            // 闪电由 Vfx.Lightning 统一复用。
        }

        protected override string AttackAnimation => PlayerVisual.Raise;

        protected override bool Fire()
        {
            var enemies = EnemyManager.Instance;
            if (enemies == null) return false;

            enemies.Query(transform.position, Current.area, candidates);
            if (candidates.Count == 0) return false;

            int count = Mathf.Min(Amount, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                // 从剩下的候选里随机挑一只，挑过的换到末尾移除，保证不重复。
                int pick = Random.Range(0, candidates.Count);
                Enemy target = candidates[pick];
                candidates[pick] = candidates[candidates.Count - 1];
                candidates.RemoveAt(candidates.Count - 1);

                Vector3 position = target.transform.position;
                ShowFx(position);
                target.TakeDamage(Damage, Vector3.zero, 0f, Data.displayName);
            }
            return true;
        }

        void ShowFx(Vector3 position)
        {
            position.y = 0f;
            Vfx.Lightning(position, Data.color);
            CameraFollow.Shake(0.06f, 0.08f);
        }

        public override void Cleanup() { }
    }
}
