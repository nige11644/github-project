using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 美术资源清单：主角、各种骷髅的预制体，以及地牢的地板、墙、道具模型。
    /// 由菜单「CuteSurvivors → 设置 KayKit 模型和动画」自动生成在 Assets/Resources/ModelLibrary.asset。
    /// 游戏运行时如果找到它就用 KayKit 模型，找不到就继续用几何体原型。
    /// </summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Model Library", fileName = "ModelLibrary")]
    public class ModelLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("对应角色或 EnemyData 的 id，如 hero_mage、skeleton_minion")]
            public string id;
            public GameObject prefab;
            [Tooltip("模型缩放（已包含统一尺寸换算）")]
            public float scale = 1f;
            [Tooltip("模型朝向修正（度）。如果角色倒着走，改成 180")]
            public float yaw;
            [Tooltip("这个角色专用的动画控制器（如游侠用拿弓的待机）；为空就用通用的")]
            public RuntimeAnimatorController controller;
        }

        [Serializable]
        public class Icon
        {
            [Tooltip("武器/被动的 id，道具是 item_ 加道具 id，另外还有 heal、pumpkin_jack 等")]
            public string id;
            public GameObject model;
        }

        [Header("图标模型（升级卡片、道具格子上显示的 3D 小模型）")]
        public List<Icon> icons = new List<Icon>();

        public GameObject FindIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var icon in icons)
                if (icon != null && icon.id == id) return icon.model;
            return null;
        }

        [Header("角色")]
        public List<Entry> characters = new List<Entry>();
        [Tooltip("玩家用哪个勇者")]
        public string playerHero = "hero_mage";

        [Header("地牢场景")]
        [Tooltip("地牢模型的统一缩放，和角色保持同一比例")]
        public float worldScale = 1f;
        public List<GameObject> floorTiles = new List<GameObject>();
        public GameObject wall;
        public List<GameObject> props = new List<GameObject>();
        [Tooltip("墓地场景零件（KayKit Halloween Bits，按模型名查找）")]
        public List<GameObject> graveyardParts = new List<GameObject>();
        [Tooltip("搭场景用的各种地牢零件（按模型名查找）")]
        public List<GameObject> dungeonParts = new List<GameObject>();

        [Header("动画控制器")]
        [Tooltip("勇者用的动画控制器，运行时会再给模型套一次，防止预制体里的引用失效")]
        public RuntimeAnimatorController heroController;
        [Header("选角色卡上的展示动作（只在主菜单用，游戏里还是普通待机）")]
        public AnimationClip knightShowcase;
        public AnimationClip mageShowcase;
        public AnimationClip rangerShowcase;
        public RuntimeAnimatorController skeletonController;

        [Header("武器模型")]
        [Tooltip("旋转飞斧用的斧头")]
        public GameObject axe;

        [Header("拾取物")]
        public GameObject chest;
        public GameObject food;

        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in characters)
                if (e != null && e.id == id && e.prefab != null) return e;
            return null;
        }

        static ModelLibrary cached;
        static bool looked;

        /// <summary>从 Resources 读取模型库，没有就返回 null（继续用几何体）。</summary>
        /// <summary>角色该用的动画控制器：有专用的用专用的，否则用通用勇者控制器。</summary>
        public RuntimeAnimatorController HeroControllerFor(Entry entry) => heroController;

        [System.NonSerialized] Dictionary<string, AnimatorOverrideController> showcase;

        /// <summary>
        /// 选角色卡用的动画控制器：在通用控制器基础上把待机换成该英雄的展示动作
        /// （骑士举盾、法师施法、游侠欢呼），其余状态和参数不变。没有展示动作就用通用的。
        /// </summary>
        public RuntimeAnimatorController ShowcaseController(string heroId)
        {
            AnimationClip clip = heroId == "knight" ? knightShowcase : heroId == "mage" ? mageShowcase :
                                 heroId == "ranger" ? rangerShowcase : null;
            if (clip == null || heroController == null) return heroController;
            if (showcase == null) showcase = new Dictionary<string, AnimatorOverrideController>();
            if (showcase.TryGetValue(heroId, out var cached) && cached != null) return cached;

            var controller = new AnimatorOverrideController(heroController) { name = "Showcase_" + heroId };
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
                if (pairs[i].Key != null && pairs[i].Key.name == "Idle_A")
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, clip);
            controller.ApplyOverrides(pairs);
            showcase[heroId] = controller;
            return controller;
        }

        public static ModelLibrary Load()
        {
            if (!looked || cached == null)
            {
                cached = Resources.Load<ModelLibrary>("ModelLibrary");
                looked = true;
            }
            return cached;
        }

        /// <summary>把模型放到父物体下，按条目设置缩放和朝向。</summary>
        public static GameObject Spawn(Entry entry, Transform parent, float extraScale = 1f)
        {
            var model = Instantiate(entry.prefab, parent);
            model.name = entry.prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, entry.yaw, 0f);
            model.transform.localScale = Vector3.one * entry.scale * extraScale;
            return model;
        }
    }
}
