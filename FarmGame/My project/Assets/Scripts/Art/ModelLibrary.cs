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
        public AnimationClip barbarianShowcase;
        public AnimationClip rogueShowcase;
        [Header("选角色卡上的轮播动作（待机 + 几个招牌动作，第一个是鼠标悬停时做的）")]
        public List<ShowcaseSet> showcaseSets = new List<ShowcaseSet>();

        [System.Serializable]
        public class ShowcaseSet
        {
            public string heroId;
            public AnimationClip idle;
            public AnimationClip[] actions;
        }

        public ShowcaseSet FindShowcase(string heroId)
        {
            foreach (var set in showcaseSets) if (set != null && set.heroId == heroId) return set;
            return null;
        }

        [Header("游侠拿弓的待机和跑步（游戏里用）")]
        public AnimationClip rangerIdle;
        public AnimationClip rangerRun;
        public RuntimeAnimatorController skeletonController;

        [Header("武器模型")]
        [Tooltip("旋转飞斧用的斧头")]
        public GameObject axe;

        [Header("拾取物")]
        public GameObject chest;
        [Tooltip("经验掉落：小 / 中 / 大（KayKit Resource Bits 的矿石块，游戏里按档位染色）")]
        public GameObject gemSmall, gemMedium, gemLarge;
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
        [System.NonSerialized] Dictionary<string, AnimatorOverrideController> overrides;

        /// <summary>游戏里用的控制器：游侠换成拿弓的待机和跑步，其他英雄用通用控制器。</summary>
        public RuntimeAnimatorController HeroControllerFor(Entry entry)
        {
            if (entry == null || entry.id != "hero_ranger") return heroController;
            return Override("game_ranger", ("Idle_A", rangerIdle), ("Running_A", rangerRun));
        }

        /// <summary>
        /// 选角色卡用的控制器：待机换成该英雄的展示动作（骑士举盾、法师施法、游侠欢呼、野蛮人双手持锤、盗贼潜行）。
        /// </summary>
        public RuntimeAnimatorController ShowcaseController(string heroId)
        {
            AnimationClip clip = heroId == "knight" ? knightShowcase : heroId == "mage" ? mageShowcase :
                                 heroId == "ranger" ? rangerShowcase : heroId == "barbarian" ? barbarianShowcase :
                                 heroId == "rogue" ? rogueShowcase : null;
            return Override("showcase_" + heroId, ("Idle_A", clip));
        }

        RuntimeAnimatorController Override(string key, params (string from, AnimationClip to)[] swaps)
        {
            if (heroController == null) return null;
            bool any = false;
            foreach (var s in swaps) if (s.to != null) any = true;
            if (!any) return heroController;
            if (overrides == null) overrides = new Dictionary<string, AnimatorOverrideController>();
            if (overrides.TryGetValue(key, out var cachedController) && cachedController != null) return cachedController;

            var controller = new AnimatorOverrideController(heroController) { name = key };
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
                foreach (var s in swaps)
                    if (s.to != null && pairs[i].Key != null && pairs[i].Key.name == s.from)
                        pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, s.to);
            controller.ApplyOverrides(pairs);
            overrides[key] = controller;
            return controller;
        }

        /// <summary>
        /// 生成一个图标模型（武器、箭、飞刀……）并把它最长的一边对准 +Z、长度缩放到 length，
        /// 中心在返回物体的原点。给飞行物、手持物用。没有这个模型返回 null。
        /// </summary>
        public GameObject SpawnAligned(string iconId, Transform parent, float length)
        {
            var prefab = FindIcon(iconId);
            if (prefab == null) return null;
            var pivot = new GameObject(iconId).transform;
            pivot.SetParent(parent, false);
            var model = Instantiate(prefab);
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.identity;
            var renderers = model.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers)
            {
                b.Encapsulate(r.bounds);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 size = b.size;
            Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float k = longest > 0.0001f ? length / longest : 1f;
            Quaternion rot = Quaternion.FromToRotation(axis, Vector3.forward);
            model.transform.SetParent(pivot, false);
            model.transform.localRotation = rot;
            model.transform.localScale = Vector3.one * k;
            model.transform.localPosition = -(rot * b.center) * k;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            return pivot.gameObject;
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
