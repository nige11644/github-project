using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

namespace CuteSurvivors
{
    /// <summary>
    /// 播放现成的特效预制体（资源商店的 Free Slash VFX、Stylized Slash VFX）。
    /// 每个预制体一个对象池：取出 → 摆好位置朝向 → 重播里面所有粒子 / VFX Graph → 放完自动收回。
    /// 预制体没导入（清单里为空）时返回 false，调用方继续用代码画的刀光。
    /// </summary>
    public static partial class Vfx
    {
        static readonly Dictionary<GameObject, EffectPool> prefabPools = new Dictionary<GameObject, EffectPool>();
        static readonly Dictionary<GameObject, float> prefabLengths = new Dictionary<GameObject, float>();

        /// <summary>普通挥砍刀光，朝 direction 砍，大小跟攻击半径走。push 是刀光中心往前推多远（占半径的比例）。</summary>
        public static bool SlashPrefab(Vector3 position, Vector3 direction, float radius, Color color, float push = 0f)
        {
            var lib = VfxLibrary.Load();
            if (lib == null) return false;
            GameObject prefab = lib.slashPrefab;
            // 偏红偏橙的武器用火焰版，偏青偏紫的用雷电版
            Color.RGBToHSV(color, out float h, out float s, out _);
            if (s > 0.35f && (h < 0.1f || h > 0.95f) && lib.slashFirePrefab != null) prefab = lib.slashFirePrefab;
            else if (s > 0.35f && h > 0.5f && h < 0.8f && lib.slashElectricPrefab != null) prefab = lib.slashElectricPrefab;
            Vector3 flat = direction;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f) position += flat.normalized * radius * push;
            return PlayPrefab(prefab, position, Look(direction) * Quaternion.Euler(lib.slashEuler),
                              Mathf.Max(0.2f, radius * lib.slashScalePerMeter));
        }

        /// <summary>粗刀光（VFX Graph）。dark = 盗贼白黑，否则野蛮人白红。</summary>
        public static bool HeavySlash(Vector3 position, Vector3 direction, float radius, bool dark)
        {
            var lib = VfxLibrary.Load();
            if (lib == null) return false;
            return PlayPrefab(dark ? lib.heavySlashDark : lib.heavySlashRed, position,
                              Look(direction) * Quaternion.Euler(lib.heavyEuler),
                              Mathf.Max(0.2f, radius * lib.heavyScalePerMeter));
        }

        /// <summary>撞击爆点。multiple 为 true 时用「多重撞击」（大范围落地）。</summary>
        public static bool ImpactPrefab(Vector3 position, float size, bool multiple = false)
        {
            var lib = VfxLibrary.Load();
            if (lib == null) return false;
            return PlayPrefab(multiple ? lib.multiImpactPrefab : lib.impactPrefab, position, Quaternion.identity, size);
        }

        static Quaternion Look(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction.normalized) : Quaternion.identity;
        }

        public static bool PlayPrefab(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
        {
            if (prefab == null) return false;
            if (!prefabPools.TryGetValue(prefab, out var pool))
            {
                pool = new EffectPool(() =>
                {
                    var go = Object.Instantiate(prefab);
                    go.name = prefab.name;
                    return go;
                });
                prefabPools[prefab] = pool;
                prefabLengths[prefab] = MeasureLength(prefab);
            }

            TimedHide fx = pool.Get();
            fx.transform.SetPositionAndRotation(position, rotation);
            fx.transform.localScale = Vector3.one * scale;
            fx.Show(prefabLengths[prefab]);

            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                // 只重播最上层的粒子系统，子系统会跟着播
                if (ps.transform.parent != null && ps.transform.parent.GetComponentInParent<ParticleSystem>() != null) continue;
                ps.Clear(true);
                ps.Play(true);
            }
            foreach (var vfx in fx.GetComponentsInChildren<VisualEffect>(true))
            {
                vfx.Reinit();
                vfx.Play();
            }
            return true;
        }

        /// <summary>估算预制体播完要多久：粒子取「时长 + 最长寿命」，VFX Graph 给 1.5 秒。</summary>
        static float MeasureLength(GameObject prefab)
        {
            float longest = 0.3f;
            foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                longest = Mathf.Max(longest, main.startDelay.constantMax + main.startLifetime.constantMax + 0.1f);
            }
            if (prefab.GetComponentInChildren<VisualEffect>(true) != null) longest = Mathf.Max(longest, 1.5f);
            return Mathf.Min(longest, 3f);
        }
    }
}
