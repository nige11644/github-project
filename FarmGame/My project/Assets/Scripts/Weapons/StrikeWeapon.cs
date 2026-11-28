using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>落雷：从附近（area 米内）随机挑几只敌人，各劈一道雷。</summary>
    public class StrikeWeapon : WeaponBase
    {
        const float FxTime = 0.12f;

        readonly List<Enemy> candidates = new List<Enemy>();
        EffectPool fx;

        protected override void OnInit()
        {
            fx = new EffectPool(() =>
                Prims.Create(PrimitiveType.Cylinder, Data.color, new Vector3(0.25f, 4f, 0.25f), null, "LightningFx", false));
        }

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
                target.TakeDamage(Damage, Vector3.zero, 0f);
            }
            return true;
        }

        void ShowFx(Vector3 position)
        {
            var effect = fx.Get();
            effect.transform.position = new Vector3(position.x, 4f, position.z);
            effect.Show(FxTime);
        }

        public override void Cleanup() => fx?.DestroyAll();
    }
}
