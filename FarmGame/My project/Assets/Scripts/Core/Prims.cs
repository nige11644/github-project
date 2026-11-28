using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CuteSurvivors
{
    /// <summary>
    /// 原型阶段用基本几何体当美术：创建去掉碰撞体的方块、球体等，同色物体共用一个材质。
    /// 阶段 4 换成 KayKit 模型后基本不再需要。
    /// </summary>
    public static class Prims
    {
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public static GameObject Create(PrimitiveType type, Color color, Vector3 scale, Transform parent = null,
                                        string name = null, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localScale = scale;

            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial(color, renderer.sharedMaterial);
            if (!castShadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Material GetMaterial(Color color, Material template)
        {
            if (!materials.TryGetValue(color, out var material) || material == null)
            {
                material = new Material(template) { color = color };
                materials[color] = material;
            }
            return material;
        }
    }

    /// <summary>特效对象的简单复用池：取一个隐藏着的，没有就新建。</summary>
    public class EffectPool
    {
        readonly Func<GameObject> factory;
        readonly List<TimedHide> items = new List<TimedHide>();

        public EffectPool(Func<GameObject> factory)
        {
            this.factory = factory;
        }

        public TimedHide Get()
        {
            foreach (var item in items)
                if (item != null && !item.gameObject.activeSelf) return item;

            var go = factory();
            go.SetActive(false);
            var hide = go.AddComponent<TimedHide>();
            items.Add(hide);
            return hide;
        }

        public void DestroyAll()
        {
            foreach (var item in items)
                if (item != null) Object.Destroy(item.gameObject);
            items.Clear();
        }
    }
}
