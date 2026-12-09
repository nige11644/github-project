using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CuteSurvivors
{
    /// <summary>
    /// 3D 图标：把 KayKit 小模型（武器、药水、南瓜灯……）摆在远处的一面「图标墙」上，
    /// 用一台正交相机实时拍成一张图集，界面上按格子取出来画。图标会轻轻转动，有真实的光影。
    /// 也提供 SpawnModel 给 3D 卡片直接摆真模型。
    /// </summary>
    public class IconStudio : MonoBehaviour
    {
        const int Layer = Ui3DStage.Layer;
        static readonly Vector3 Origin = new Vector3(0f, -3000f, 0f);
        const int Cells = 8, CellPx = 128;

        static IconStudio instance;
        Camera cam;
        RenderTexture rt;
        Transform wall;
        readonly Dictionary<string, int> cellOf = new Dictionary<string, int>();
        readonly List<Transform> holders = new List<Transform>();
        readonly HashSet<string> missing = new HashSet<string>();
        int lastUseFrame = -10;
        bool failed;

        // ------------------------------------------------------------------
        // 对外
        // ------------------------------------------------------------------

        /// <summary>升级选项对应的图标 id。</summary>
        public static string IdFor(UpgradeOption option)
        {
            if (option == null) return null;
            if (option.weapon != null) return option.weapon.id;
            if (option.passive != null) return option.passive.id;
            if (option.talent != null) return option.talent.iconId;
            return option.kind == UpgradeOption.Kind.Heal ? "heal" : null;
        }

        public static string IdForItem(PlayerItems.ItemDef item) => item != null ? "item_" + item.id : null;

        /// <summary>在 IMGUI 里画一个 3D 图标；没有这个模型时返回 false（调用方画后备图形）。</summary>
        public static bool Draw(Rect r, string id)
        {
            var studio = Get();
            if (studio == null || string.IsNullOrEmpty(id)) return false;
            int cell = studio.CellFor(id);
            if (cell < 0) return false;
            studio.lastUseFrame = Time.frameCount;
            if (!studio.cam.enabled) studio.cam.enabled = true;
            if (Event.current.type != EventType.Repaint || studio.rt == null) return true;
            int cx = cell % Cells, cy = cell / Cells;
            var uv = new Rect(cx / (float)Cells, 1f - (cy + 1) / (float)Cells, 1f / Cells, 1f / Cells);
            GUI.DrawTextureWithTexCoords(r, studio.rt, uv, true);
            return true;
        }

        /// <summary>
        /// 在 parent 下生成这个 id 的模型，缩放到最长边等于 size（世界单位），中心对准 parent 原点。
        /// 没有模型返回 null。
        /// </summary>
        public static GameObject SpawnModel(string id, Transform parent, float size)
        {
            if (string.IsNullOrEmpty(id)) return null;
            GameObject go;
            if (id == "boomerang")
            {
                go = BoomerangModel.Create(null, BoomerangModel.Wood);
                go.transform.rotation = Quaternion.Euler(-70f, 0f, 0f); // 立起来给镜头看
            }
            else
            {
                var library = ModelLibrary.Load();
                var prefab = library != null ? library.FindIcon(id) : null;
                if (prefab == null) return null;
                go = Instantiate(prefab);
            }
            go.name = "Icon_" + id;

            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    b.Encapsulate(r.bounds);
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float k = longest > 0.0001f ? size / longest : 1f;
                Vector3 offset = go.transform.position - b.center;
                go.transform.localScale *= k;
                go.transform.position = parent.position + parent.rotation * Vector3.zero + offset * k;
            }
            // 套一层壳，旋转都在壳上做，模型中心正好在壳的原点
            var shell = new GameObject("IconShell").transform;
            shell.SetParent(parent, false);
            go.transform.SetParent(shell, true);
            SetLayer(shell, Layer);
            return shell.gameObject;
        }

        // ------------------------------------------------------------------
        // 英雄头像：每个英雄一台小相机，对准真模型的脑袋拍（模型会播待机动作）
        // ------------------------------------------------------------------

        class Portrait
        {
            public Camera cam;
            public RenderTexture rt;
            public Animator animator;
            public int lastUse;
        }

        readonly Dictionary<string, Portrait> portraits = new Dictionary<string, Portrait>();
        readonly HashSet<string> missingPortraits = new HashSet<string>();

        /// <summary>画英雄的 3D 头像（KayKit 英雄模型的脑袋特写）；没有模型时返回 false。</summary>
        public static bool DrawPortrait(Rect r, string heroId)
        {
            var studio = Get();
            if (studio == null || string.IsNullOrEmpty(heroId)) return false;
            var p = studio.PortraitFor(heroId);
            if (p == null) return false;
            p.lastUse = Time.frameCount;
            if (!p.cam.enabled) p.cam.enabled = true;
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(r, p.rt, ScaleMode.StretchToFill, true);
            return true;
        }

        Portrait PortraitFor(string heroId)
        {
            if (portraits.TryGetValue(heroId, out var cached)) return cached;
            if (missingPortraits.Contains(heroId)) return null;

            var library = ModelLibrary.Load();
            var entry = library != null ? library.Find("hero_" + heroId) : null;
            if (entry == null) { missingPortraits.Add(heroId); return null; }

            // 每个头像放在离图标墙很远的地方，互相拍不到
            Vector3 origin = Origin + new Vector3(30f + portraits.Count * 20f, 0f, 0f);
            var holder = new GameObject("Portrait_" + heroId).transform;
            holder.SetParent(transform, false);
            holder.position = origin;
            var model = ModelLibrary.Spawn(entry, holder);
            model.transform.localRotation = Quaternion.Euler(0f, entry.yaw + 180f + 18f, 0f); // 正脸稍微侧一点
            if (heroId == "ranger") BoomerangModel.EquipHero(model, heroId, library.HeroControllerFor(entry));
            SetLayer(holder, Layer);

            var renderers = model.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(origin, Vector3.one);
            foreach (var r in renderers)
            {
                b.Encapsulate(r.bounds);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                var controller = library.HeroControllerFor(entry);
                if (controller != null) animator.runtimeAnimatorController = controller;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
            }

            // KayKit 是大头卡通比例：脑袋大约占身高的上 40%，中心在顶往下 20% 处
            float height = Mathf.Max(0.1f, b.size.y);
            Vector3 head = new Vector3(origin.x, b.max.y - height * 0.22f, origin.z);
            var camGo = new GameObject("Portrait Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = head + new Vector3(0f, 0f, -6f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = height * 0.26f;
            cam.aspect = 1f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 12f;
            cam.allowHDR = false;
            cam.depth = -60;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Portrait_" + heroId };
            rt.Create();
            cam.targetTexture = rt;

            // 头像自己的灯：暖色正面光 + 紫色轮廓光
            AddLight(head - origin + new Vector3(-2f, 2f, -4f) + (origin - Origin), new Color(1f, 0.92f, 0.8f), 2.4f);
            AddLight(head - origin + new Vector3(2.5f, 1f, 2f) + (origin - Origin), new Color(0.6f, 0.45f, 1f), 1.8f);

            var p = new Portrait { cam = cam, rt = rt, animator = animator, lastUse = Time.frameCount };
            portraits[heroId] = p;
            return p;
        }

        // ------------------------------------------------------------------

        static IconStudio Get()
        {
            if (instance != null) return instance.failed ? null : instance;
            var go = new GameObject("UI Icon Studio");
            instance = go.AddComponent<IconStudio>();
            instance.Init();
            return instance.failed ? null : instance;
        }

        void Init()
        {
            if (ModelLibrary.Load() == null) { failed = true; return; }
            wall = new GameObject("Icon Wall").transform;
            wall.SetParent(transform, false);
            wall.position = Origin;

            var camGo = new GameObject("Icon Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = Origin + new Vector3(0f, 0f, -10f);
            cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Cells * 0.5f;
            cam.aspect = 1f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 25f;
            cam.allowHDR = false;
            cam.depth = -60;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            rt = new RenderTexture(Cells * CellPx, Cells * CellPx, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Icons" };
            rt.Create();
            cam.targetTexture = rt;
            cam.enabled = false;

            // 暖色主光 + 冷紫色补光（墓地氛围）
            AddLight(new Vector3(-4f, 5f, -7f), new Color(1f, 0.9f, 0.75f), 3.2f);
            AddLight(new Vector3(5f, -3f, -4f), new Color(0.55f, 0.45f, 1f), 1.6f);
        }

        void AddLight(Vector3 offset, Color color, float intensity)
        {
            var light = new GameObject("Icon Light").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = Origin + offset;
            light.type = LightType.Point;
            light.range = 40f;
            light.color = color;
            light.intensity = intensity;
            light.cullingMask = 1 << Layer;
        }

        int CellFor(string id)
        {
            if (cellOf.TryGetValue(id, out int cell)) return cell;
            if (missing.Contains(id) || holders.Count >= Cells * Cells) return -1;
            cell = holders.Count;
            var holder = new GameObject("Cell_" + id).transform;
            holder.SetParent(wall, false);
            int cx = cell % Cells, cy = cell / Cells;
            holder.localPosition = new Vector3(cx + 0.5f - Cells * 0.5f, Cells * 0.5f - (cy + 0.5f), 0f);
            if (SpawnModel(id, holder, 0.82f) == null)
            {
                Destroy(holder.gameObject);
                missing.Add(id);
                return -1;
            }
            holders.Add(holder);
            cellOf[id] = cell;
            return cell;
        }

        void Update()
        {
            if (failed || cam == null) return;
            foreach (var p in portraits.Values)
                if (p.cam.enabled && Time.frameCount - p.lastUse > 2) p.cam.enabled = false;
            if (Time.frameCount - lastUseFrame > 2) { if (cam.enabled) cam.enabled = false; return; }
            var main = Camera.main;
            if (main != null) main.cullingMask &= ~(1 << Layer);
            // 每个图标斜着摆、轻轻左右转
            float t = Time.unscaledTime;
            for (int i = 0; i < holders.Count; i++)
                // KayKit 模型正面朝 +Z，相机从 -Z 看过来，所以先转 180° 让正面（南瓜脸、头骨脸）朝镜头
                holders[i].localRotation = Quaternion.Euler(14f, 180f + 28f + Mathf.Sin(t * 0.9f + i * 0.7f) * 22f, -6f);
        }

        void OnDestroy()
        {
            foreach (var p in portraits.Values) if (p.rt != null) p.rt.Release();
            if (rt != null) rt.Release();
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }
    }
}
