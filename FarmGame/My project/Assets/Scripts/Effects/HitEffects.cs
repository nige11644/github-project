using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 打击感特效：敌人死亡的卡通烟雾、升级时推开周围敌人的冲击波、开宝箱的光柱。
    /// 全部用对象池复用，用法是调用静态方法，如 HitEffects.Shockwave(位置, 半径)。
    /// </summary>
    public class HitEffects : MonoBehaviour
    {
        static HitEffects instance;

        public Color puffColor = new Color(0.95f, 0.95f, 0.92f);
        public Color shockwaveColor = new Color(0.55f, 0.85f, 1f);
        public Color pillarColor = new Color(1f, 0.85f, 0.3f);

        [Header("升级冲击波")]
        public float shockwaveRadius = 6f;
        public float shockwavePush = 14f;

        EffectPool puffs;
        EffectPool rings;
        EffectPool pillars;
        readonly List<Enemy> hits = new List<Enemy>();

        void Awake()
        {
            instance = this;
            puffs = new EffectPool(() => WithScaler(Prims.Create(PrimitiveType.Sphere, puffColor, Vector3.one, null, "DeathPuff", false)));
            rings = new EffectPool(() => WithScaler(Prims.Create(PrimitiveType.Cylinder, shockwaveColor, Vector3.one, null, "Shockwave", false)));
            pillars = new EffectPool(() =>
            {
                var go = WithScaler(Prims.Create(PrimitiveType.Cylinder, pillarColor, Vector3.one, null, "LightPillar", false));
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = Vfx.SolidMaterial;
                Color glow = pillarColor;
                glow.a = 0.6f;
                Vfx.Tint(r, glow);
                return go;
            });
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            puffs?.DestroyAll();
            rings?.DestroyAll();
            pillars?.DestroyAll();
        }

        void OnEnable() => EnemyManager.EnemyKilled += OnEnemyKilled;
        void OnDisable() => EnemyManager.EnemyKilled -= OnEnemyKilled;

        static GameObject WithScaler(GameObject go)
        {
            go.AddComponent<ScaleOverLife>();
            return go;
        }

        void OnEnemyKilled(Enemy enemy)
        {
            float size = Mathf.Max(0.5f, enemy.Radius * 2f);
            Vector3 center = enemy.transform.position + Vector3.up * size * 0.5f;
            Puff(center, size * 0.7f);
            Vfx.Burst(center, new Color(0.95f, 0.92f, 0.85f), enemy.IsElite || enemy.IsBoss ? 30 : 8, 5f, 0.22f, 0.45f, true);
            if (enemy.IsElite || enemy.IsBoss)
            {
                HitStop.Do(enemy.IsBoss ? 0.15f : 0.07f);
                Vfx.Smoke(enemy.transform.position, enemy.IsBoss ? 14 : 5, new Color(0.3f, 0.28f, 0.3f, 0.55f), enemy.IsBoss ? 2.5f : 1f);
                Vfx.ImpactFlash(enemy.transform.position, enemy.IsBoss ? 5f : 2.5f, new Color(1f, 0.85f, 0.5f));
                CameraFollow.Shake(enemy.IsBoss ? 0.5f : 0.2f, 0.2f);
            }
            Sfx.Death();
        }

        /// <summary>一团先胀大再消失的白色烟雾。</summary>
        public static void Puff(Vector3 position, float size)
        {
            if (instance == null) return;
            TimedHide fx = instance.puffs.Get();
            fx.transform.position = position;
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * size * 0.5f, Vector3.one * size * 1.4f, 0.22f);
            fx.Show(0.22f);
        }

        /// <summary>从 center 向外扩散的圆环，并把范围内的敌人推开。</summary>
        public static void Shockwave(Vector3 center)
        {
            if (instance == null) return;
            float radius = instance.shockwaveRadius;

            Vfx.Ring(center, instance.shockwaveColor, 0.5f, radius, 0.35f);
            Vfx.Burst(center + Vector3.up * 0.5f, instance.shockwaveColor, 24, 7f, 0.22f, 0.4f);

            var enemies = EnemyManager.Instance;
            if (enemies == null) return;
            enemies.Query(center, radius, instance.hits);
            foreach (var e in instance.hits)
                e.Push(e.transform.position - center, instance.shockwavePush);
        }

        /// <summary>开宝箱时一道往上冲的金色光柱。</summary>
        public static void Pillar(Vector3 position)
        {
            if (instance == null) return;
            Vector3 ground = position;
            // 有 Cartoon FX 就用它的光芒爆点，不再用实心金色圆柱
            if (Vfx.Cfx(l => l.cfxLightHit, position + Vector3.up * 0.8f, 1.6f))
            {
                Vfx.Flash(position + Vector3.up * 2f, instance.pillarColor, 8f, 5f, 0.4f);
                ground.y = 0.5f;
                Vfx.Burst(ground, instance.pillarColor, 30, 6f, 0.25f, 0.7f, true);
                return;
            }
            TimedHide fx = instance.pillars.Get();
            position.y = 4f;
            fx.transform.position = position;
            fx.GetComponent<ScaleOverLife>().Play(new Vector3(1.6f, 4f, 1.6f), new Vector3(0.1f, 4f, 0.1f), 0.6f);
            fx.Show(0.6f);
            ground.y = 0.5f;
            Vfx.Burst(ground, instance.pillarColor, 30, 6f, 0.25f, 0.7f, true);
            Vfx.Ring(ground, instance.pillarColor, 0.3f, 2.5f, 0.5f);
        }
    }
}
