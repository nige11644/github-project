using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CuteSurvivors
{
    /// <summary>
    /// 真 3D 的卡片界面（选角色、升级三选一）。
    /// 卡片是代码生成的带倒角的圆角厚板（外加一圈深色描边壳），图标是会转的 3D 硬币，
    /// 选角色时卡片上站着真正的 KayKit 英雄模型（播待机动作，鼠标移上去放技能动作）。
    /// 鼠标悬停时卡片会朝鼠标倾斜、抬起；出现时一张张翻过来。
    ///
    /// 做法：在场景很远的地方（Origin）摆一个只拍 UI 层的相机，渲染到一张和屏幕一样大的透明贴图，
    /// 再由 IMGUI 在合适的层级把贴图画到屏幕上（压在遮罩上、按钮下面），点击仍由 IMGUI 判断。
    /// </summary>
    public class Ui3DStage : MonoBehaviour
    {
        public const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(0f, -2000f, 0f);
        const float CameraDistance = 14f, Fov = 40f;

        /// <summary>一张卡片要显示的内容（由 HUD / 主菜单填）。</summary>
        public class CardSpec
        {
            public Color frame;
            public string header;          // 卡片顶部边框上的白字（稀有度）
            public Color coin;
            public string glyph;           // 硬币上的字（没有图标模型时用）
            public string iconId;          // 图标模型 id（见 IconStudio），有的话卡上摆真模型
            public string badge;           // 「新！」「Lv 2 → 3」
            public Color badgeColor;
            public string title;
            public string body;            // 支持 <color> 富文本
            public string[] rows;          // 角色卡的信息行
            public string key;             // 底部键帽
            public string footer;          // 未解锁说明
            public string heroId;          // 不为空时卡片上站英雄模型
            public string heroTrigger;     // 悬停时播的技能动作
            public bool locked;
            public bool shiny;             // 传说：边框发光
        }

        class Card
        {
            public Transform root;
            public Vector3 basePos;
            public float delay, hover;
            public Vector2 tilt;
            public Transform coin;
            public bool model;             // coin 是真模型（整圈慢慢转）
            public Renderer frameRenderer;
            public Color frameColor;
            public bool shiny;
            public Animator hero;
            public ShowcaseAnimator showcase;  // 轮播动作（有就用它，没有退回动画触发器）
            public string trigger;
            public bool wasHovered;
        }

        static Ui3DStage instance;
        Camera cam;
        RenderTexture rt;
        Transform world;
        Material material;
        Font font;
        MaterialPropertyBlock block;
        readonly List<Card> cards = new List<Card>();
        string builtKey;
        float shownAt;
        int lastDrawFrame = -10;
        Vector2 mouse;
        Rect[] rects = new Rect[0];
        bool failed;

        /// <summary>取得（必要时创建）舞台；着色器找不到时返回 null，调用方退回 2D 卡片。</summary>
        public static Ui3DStage Get()
        {
            if (instance != null) return instance.failed ? null : instance;
            var go = new GameObject("UI 3D Stage");
            instance = go.AddComponent<Ui3DStage>();
            instance.Init();
            return instance.failed ? null : instance;
        }

        void Init()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) { failed = true; return; }

            // 不受灯光影响的不透明顶点色材质：明暗直接烘在顶点颜色里，保证卡通感和稳定的颜色
            var template = Resources.Load<Material>("VfxParticle");
            material = template != null ? new Material(template) : new Material(shader);
            material.name = "UI3D_Solid";
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_Cull", 0f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)RenderQueue.Geometry;
            material.mainTexture = Texture2D.whiteTexture;
            block = new MaterialPropertyBlock();

            font = UiKit.Font;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) { failed = true; return; }

            world = new GameObject("World").transform;
            world.SetParent(transform, false);
            world.position = Origin;

            var camGo = new GameObject("UI 3D Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = Origin + new Vector3(0f, 0f, -CameraDistance);
            camGo.transform.rotation = Quaternion.identity;
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 40f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.depth = -50;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            cam.enabled = false;

            // 英雄模型用的灯（卡片本身不受灯光影响）
            var light = new GameObject("UI Key Light").AddComponent<Light>();
            light.transform.SetParent(world, false);
            light.type = LightType.Point;
            light.range = 30f;
            light.intensity = 2.2f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.transform.localPosition = new Vector3(-3f, 4f, -7f);
            light.cullingMask = 1 << Layer;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }

        // ==================================================================
        // 对外：每帧在 OnGUI 里调用
        // ==================================================================

        /// <summary>
        /// 在当前 GUI 层级画出 3D 卡片。key 变了就重建卡片；rects 是卡片在虚拟坐标里的位置（同时用于悬停判断）。
        /// 返回每张卡片是否已经完全出现（可以点）。
        /// </summary>
        public float Draw(string key, IList<CardSpec> specs, Rect[] cardRects)
        {
            lastDrawFrame = Time.frameCount;
            rects = cardRects;
            mouse = Event.current.mousePosition;
            if (key != builtKey) Build(key, specs, cardRects);
            if (!cam.enabled) cam.enabled = true;
            EnsureTarget();
            if (UiKit.Repaint && rt != null)
                GUI.DrawTexture(new Rect(0, 0, UiKit.W, UiKit.H), rt, ScaleMode.StretchToFill, true);
            return Time.unscaledTime - shownAt;
        }

        /// <summary>第 i 张卡片是否已经翻好可以点。</summary>
        public bool Ready(int i) => i >= 0 && i < cards.Count && Time.unscaledTime - shownAt - cards[i].delay > 0.35f;

        void EnsureTarget()
        {
            int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "UI3D" };
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
        }

        void Update()
        {
            if (failed || cam == null) return;
            // 两帧没人画就收起来
            if (Time.frameCount - lastDrawFrame > 2)
            {
                if (cam.enabled) { cam.enabled = false; Clear(); }
                return;
            }

            var main = Camera.main;
            if (main != null && main != cam) main.cullingMask &= ~(1 << Layer);

            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < cards.Count; i++)
            {
                Card c = cards[i];
                float t = now - shownAt - c.delay;
                if (t < 0f) { c.root.gameObject.SetActive(false); continue; }
                c.root.gameObject.SetActive(true);
                float appear = UiKit.EaseOutBack(t / 0.45f);
                float flip = UiKit.EaseOut(t / 0.5f);

                bool hovered = i < rects.Length && rects[i].Contains(mouse) && t > 0.3f;
                c.hover = Mathf.MoveTowards(c.hover, hovered ? 1f : 0f, dt * 6f);

                // 朝鼠标倾斜
                Vector2 target = Vector2.zero;
                if (hovered)
                {
                    Rect r = rects[i];
                    target = new Vector2((mouse.x - r.center.x) / (r.width * 0.5f), (mouse.y - r.center.y) / (r.height * 0.5f));
                }
                c.tilt = Vector2.Lerp(c.tilt, target, 1f - Mathf.Exp(-dt * 10f));

                float bob = Mathf.Sin(now * 1.6f + i * 1.3f) * 0.04f;
                Vector3 pos = c.basePos + new Vector3(0f, bob - (1f - appear) * 1.6f, -0.6f * c.hover);
                c.root.position = pos;
                c.root.rotation = Quaternion.Euler(c.tilt.y * 12f, -c.tilt.x * 14f + (1f - flip) * 180f, -c.tilt.x * 2f);
                c.root.localScale = Vector3.one * (1f + 0.05f * c.hover);

                if (c.coin != null && c.model)
                    c.coin.localRotation = Quaternion.Euler(12f, now * (35f + 120f * c.hover) + i * 40f, 0f);
                else if (c.coin != null)
                    c.coin.localRotation = Quaternion.Euler(0f, Mathf.Sin(now * 1.8f + i) * 28f + c.hover * Mathf.Sin(now * 9f) * 12f, 0f);

                if (c.shiny && c.frameRenderer != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4f);
                    Tint(c.frameRenderer, Color.Lerp(c.frameColor, Color.white, 0.15f + 0.3f * pulse));
                }

                if (hovered && !c.wasHovered)
                {
                    if (c.showcase != null) c.showcase.PlaySignature();
                    else if (c.hero != null && !string.IsNullOrEmpty(c.trigger)) Trigger(c.hero, c.trigger);
                }
                c.wasHovered = hovered;
            }
        }

        static void Trigger(Animator animator, string trigger)
        {
            if (animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters)
                if (p.name == trigger && p.type == AnimatorControllerParameterType.Trigger) { animator.SetTrigger(trigger); return; }
        }

        // ==================================================================
        // 搭卡片
        // ==================================================================

        float PxToWorld => 2f * CameraDistance * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / UiKit.H;

        Vector3 ToWorld(Vector2 v) =>
            Origin + new Vector3((v.x - UiKit.W * 0.5f) * PxToWorld, (UiKit.H * 0.5f - v.y) * PxToWorld, 0f);

        void Clear()
        {
            foreach (var c in cards) if (c.root != null) Destroy(c.root.gameObject);
            cards.Clear();
            builtKey = null;
        }

        void Build(string key, IList<CardSpec> specs, Rect[] cardRects)
        {
            Clear();
            builtKey = key;
            shownAt = Time.unscaledTime;
            for (int i = 0; i < specs.Count && i < cardRects.Length; i++)
            {
                var card = BuildCard(specs[i], cardRects[i]);
                card.delay = 0.08f + i * 0.09f;
                card.root.gameObject.SetActive(false);
                cards.Add(card);
            }
        }

        Card BuildCard(CardSpec spec, Rect rect)
        {
            float s = PxToWorld;
            float w = rect.width, h = rect.height;
            var card = new Card { frameColor = spec.frame, shiny = spec.shiny, trigger = spec.heroTrigger };
            card.root = new GameObject("Card").transform;
            card.root.SetParent(world, false);
            card.basePos = ToWorld(rect.center);
            card.root.position = card.basePos;
            card.root.gameObject.layer = Layer;

            // 所有尺寸用「虚拟像素」写，乘 s 变成世界单位；z 负数朝向镜头
            Vector3 P(float x, float y, float z) => new Vector3(x * s, y * s, z * s);
            const float depth = 26f;
            float front = -depth * 0.5f;

            // 极简风：深紫圆角卡，外面只留一道细的彩色边（稀有度 / 角色色），没有黑描边、没有羊皮纸
            Color stone = Color.Lerp(CardBase, spec.frame, 0.1f);
            card.frameRenderer = Solid(card.root, "Rim", RoundedBox(w + 8f, h + 8f, 30f, depth - 6f, 3f, s), P(0, 0, 3f),
                                       Color.Lerp(spec.frame, CardBase, 0.25f));
            Solid(card.root, "Frame", RoundedBox(w, h, 26f, depth, 6f, s), Vector3.zero, stone);

            bool hero = !string.IsNullOrEmpty(spec.heroId) || spec.rows != null;
            float top = h * 0.5f, bottom = -h * 0.5f;
            Color paper = spec.locked ? new Color(0.13f, 0.12f, 0.15f) : Color.Lerp(CardPanel, spec.frame, 0.06f);

            if (!string.IsNullOrEmpty(spec.header))
                Label(card.root, spec.header, P(0, top - 25f, front - 2f), 29f, Color.Lerp(spec.frame, Color.white, 0.65f), TextAnchor.MiddleCenter, true, true);

            if (hero)
            {
                // ---------- 角色卡：上半是小舞台，英雄站在上面 ----------
                float winTop = top - 14f, winBottom = top - 214f;
                float winH = winTop - winBottom;
                Solid(card.root, "Stage", RoundedBox(w - 24f, winH, 18f, 10f, 4f, s),
                      P(0, (winTop + winBottom) * 0.5f, front - 3f), Color.Lerp(new Color(0.07f, 0.05f, 0.1f), spec.frame, 0.22f));
                // 舞台地面
                // 舞台地面：在英雄脚后面，不挡住脚
                Solid(card.root, "Floor", RoundedBox(w - 70f, 34f, 17f, 10f, 4f, s),
                      P(0, winBottom + 26f, front - 9f), Color.Lerp(new Color(0.05f, 0.03f, 0.08f), spec.frame, 0.12f));

                float paperTop = winBottom - 10f, paperBottom = bottom + 14f;
                Solid(card.root, "Paper", RoundedBox(w - 24f, paperTop - paperBottom, 18f, 8f, 4f, s),
                      P(0, (paperTop + paperBottom) * 0.5f, front - 4f), paper);
                float z = front - 10f;

                // 英雄离卡面太远会被透视往屏幕边上推、显得过大，所以只往前站一点，并按透视把位置和大小拉回来，
                // 保证看上去正好站在舞台窗口正中、整个人都在窗口里
                const float standOut = 30f;
                float keep = (CameraDistance - standOut * s) / CameraDistance;
                Vector3 axis = card.basePos - Origin;
                Vector3 feet = P(0, winBottom + 16f, front - standOut);
                feet.x = (feet.x + axis.x) * keep - axis.x;
                feet.y = (feet.y + axis.y) * keep - axis.y;
                if (spec.locked || string.IsNullOrEmpty(spec.heroId) || !SpawnHero(card, spec.heroId, feet, (winH - 34f) * s * keep))
                    Label(card.root, "?", P(0, (winTop + winBottom) * 0.5f, front - 8f), 110f, Color.white, TextAnchor.MiddleCenter, true, true);

                float y = paperTop - 26f;
                Label(card.root, spec.title, P(0, y, z), 36f, CardInk, TextAnchor.MiddleCenter, true, false);
                y -= 34f;
                string body = Wrap(spec.body, w - 56f, 22f);
                Label(card.root, body, P(0, y, z), 22f, CardBody, TextAnchor.UpperCenter, true, false);
                y -= 26f + 24f * body.Split('\n').Length;
                if (spec.rows != null)
                    foreach (var row in spec.rows)
                    {
                        string wrapped = Wrap(row, w - 56f, 21f);
                        int lines = wrapped.Split('\n').Length;
                        Label(card.root, wrapped, P(-w * 0.5f + 30f, y - (lines - 1) * 12f, z), 21f, CardBody, TextAnchor.MiddleLeft, true, false);
                        y -= 30f + (lines - 1) * 24f;
                    }
                if (!string.IsNullOrEmpty(spec.footer))
                {
                    Solid(card.root, "Lock", RoundedBox(w - 60f, 38f, 19f, 10f, 4f, s), P(0, bottom + 44f, front - 9f), new Color(0.05f, 0.03f, 0.08f));
                    Label(card.root, spec.footer, P(0, bottom + 44f, front - 16f), 17f, Color.white, TextAnchor.MiddleCenter, true, false);
                }
            }
            else
            {
                // ---------- 升级卡：羊皮纸 + 3D 硬币图标 ----------
                float paperTop = top - 48f, paperBottom = bottom + 14f;
                Solid(card.root, "Paper", RoundedBox(w - 24f, paperTop - paperBottom, 18f, 8f, 4f, s),
                      P(0, (paperTop + paperBottom) * 0.5f, front - 4f), paper);
                float z = front - 10f;

                float coinY = paperTop - 70f;
                // 图标：优先摆真模型（站在一个发光的小底座前面慢慢转），没有模型才用硬币
                var iconSpot = new GameObject("IconSpot").transform;
                iconSpot.SetParent(card.root, false);
                iconSpot.localPosition = P(0, coinY, front - 60f);
                iconSpot.gameObject.layer = Layer;
                var model = IconStudio.SpawnModel(spec.iconId, iconSpot, 128f * s);
                if (model != null)
                {
                    card.coin = model.transform;
                    card.model = true;
                    // 背后一块带一点物品颜色的深色圆盘，细细一圈彩色边
                    Solid(card.root, "IconRim", RoundedBox(124f, 124f, 62f, 8f, 3f, s), P(0, coinY, front - 7f), Color.Lerp(spec.frame, CardBase, 0.35f));
                    Solid(card.root, "IconBack", RoundedBox(118f, 118f, 59f, 10f, 4f, s), P(0, coinY, front - 10f), Color.Lerp(new Color(0.07f, 0.05f, 0.1f), spec.coin, 0.18f));
                }
                else
                {
                    card.coin = new GameObject("Coin").transform;
                    card.coin.SetParent(card.root, false);
                    card.coin.localPosition = P(0, coinY, front - 26f);
                    card.coin.gameObject.layer = Layer;
                    Solid(card.coin, "Rim", RoundedBox(112f, 112f, 56f, 16f, 3f, s), P(0, 0, 3f), CardBase);
                    Solid(card.coin, "Face", RoundedBox(104f, 104f, 52f, 22f, 10f, s), Vector3.zero, spec.coin);
                    Label(card.coin, spec.glyph, P(0, 2f, -13f), 54f, Color.white, TextAnchor.MiddleCenter, true, true);
                }

                float y = coinY - 66f;
                if (!string.IsNullOrEmpty(spec.badge))
                {
                    float bw = Measure(spec.badge) * 17f + 34f;
                    Solid(card.root, "Badge", RoundedBox(bw, 32f, 14f, 12f, 4f, s), P(0, y, front - 12f), spec.badgeColor);
                    Label(card.root, spec.badge, P(0, y, front - 19f), 17f, Color.white, TextAnchor.MiddleCenter, true, true);
                }
                y -= 42f;
                // 深色卡面上用白色标题 + 淡紫说明，字号保持加大（12-09 反馈「字不明显」）
                Label(card.root, spec.title, P(0, y, z), 38f, CardInk, TextAnchor.MiddleCenter, true, false);
                y -= 34f;
                Label(card.root, Wrap(spec.body, w - 52f, 24f), P(0, y, z), 24f, CardBody, TextAnchor.UpperCenter, true, false);
            }

            // 键帽
            if (!string.IsNullOrEmpty(spec.key))
            {
                Solid(card.root, "Key", RoundedBox(44f, 32f, 16f, 10f, 4f, s), P(0, bottom + 2f, front - 16f), new Color(0.95f, 0.93f, 0.98f));
                Label(card.root, spec.key, P(0, bottom + 2f, front - 22f), 20f, UiKit.Ink, TextAnchor.MiddleCenter, true, false);
            }
            return card;
        }

        bool SpawnHero(Card card, string heroId, Vector3 feet, float height)
        {
            var library = ModelLibrary.Load();
            var entry = library != null ? library.Find("hero_" + heroId) : null;
            if (entry == null) return false;

            var holder = new GameObject("Hero").transform;
            holder.SetParent(card.root, false);
            holder.localPosition = feet;
            var model = ModelLibrary.Spawn(entry, holder);
            model.transform.localRotation = Quaternion.Euler(0f, entry.yaw + 180f, 0f); // 面朝镜头
            SetLayer(model.transform);

            // 按包围盒缩放到想要的高度，脚踩在 feet
            // 只按身体（蒙皮网格）量大小和中心，手里的弓、锤子不算，不然人会被往武器反方向挪
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            Renderer[] renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (renderers.Length == 0) renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float k = b.size.y > 0.01f ? height / b.size.y : 1f;
                Vector3 offset = model.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
                model.transform.localScale *= k;
                model.transform.position = holder.position + offset * k;
            }

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                // 优先用轮播动作（待机 + 随机招牌动作）；没有就退回原来的单个展示动作
                var set = library.FindShowcase(heroId);
                if (set != null && set.idle != null)
                    card.showcase = ShowcaseAnimator.Attach(animator, holder, set.idle, set.actions);
                else
                {
                    var controller = library.ShowcaseController(heroId);
                    if (controller != null) animator.runtimeAnimatorController = controller;
                }
            }
            card.hero = animator;
            return true;
        }

        /// <summary>3D 南瓜灯：带棱的扁球 + 柄 + 发光的眼睛和嘴。size 是直径（世界单位）。</summary>
        void AddPumpkin(Transform parent, Vector3 localPos, float size, bool lit)
        {
            var root = new GameObject("Pumpkin") { layer = Layer }.transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, -18f, 8f);
            // 有 KayKit 的南瓜灯模型就用它
            var kaykit = IconStudio.SpawnModel(lit ? "pumpkin_jack" : "pumpkin_yellow_jack", root, size * 1.15f);
            if (kaykit != null)
            {
                kaykit.transform.localRotation = Quaternion.Euler(-8f, 180f, 0f); // 南瓜脸朝镜头
                return;
            }
            float r = size * 0.5f;
            Solid(root, "Body", PumpkinMesh(), Vector3.zero, new Color(1f, 0.52f, 0.12f)).transform.localScale = Vector3.one * r;
            var stemR = Solid(root, "Stem", RoundedBox(14f, 26f, 6f, 14f, 3f, 1f), new Vector3(0f, r * 0.82f, 0f), new Color(0.4f, 0.45f, 0.2f));
            stemR.transform.localScale = Vector3.one * (r / 40f);
            stemR.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);

            // 脸：贴在正面（-Z）的发光小块
            Color fire = lit ? new Color(1f, 0.85f, 0.3f) : new Color(0.25f, 0.12f, 0.05f);
            float z = -r * 1.0f;
            Solid(root, "EyeL", TriangleMesh(), new Vector3(-r * 0.32f, r * 0.12f, z), fire).transform.localScale = Vector3.one * r * 0.26f;
            Solid(root, "EyeR", TriangleMesh(), new Vector3(r * 0.32f, r * 0.12f, z), fire).transform.localScale = Vector3.one * r * 0.26f;
            var mouth = Solid(root, "Mouth", RoundedBox(60f, 14f, 7f, 4f, 1f, 1f), new Vector3(0f, -r * 0.3f, z), fire);
            mouth.transform.localScale = Vector3.one * (r / 60f);
        }

        static Mesh pumpkinMesh, triangleMesh;

        /// <summary>单位半径的南瓜：经线方向 8 道棱，上下压扁，顶部凹进去一点。</summary>
        static Mesh PumpkinMesh()
        {
            if (pumpkinMesh != null) return pumpkinMesh;
            const int lat = 14, lon = 40;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float v = i / (float)lat;
                float theta = v * Mathf.PI;                           // 0 顶 π 底
                for (int j = 0; j <= lon; j++)
                {
                    float phi = j / (float)lon * Mathf.PI * 2f;
                    float rib = Mathf.Abs(Mathf.Cos(phi * 4f));       // 8 道棱
                    float radius = 1f - 0.1f * (1f - Mathf.Sqrt(rib));
                    float y = Mathf.Cos(theta) * 0.78f;
                    if (theta < 0.5f) y -= (0.5f - theta) * 0.35f;    // 顶上凹下去
                    float ring = Mathf.Sin(theta) * radius;
                    verts.Add(new Vector3(Mathf.Cos(phi) * ring, y, Mathf.Sin(phi) * ring));
                    // 棱沟暗、正面朝左上的地方亮
                    float light = 0.55f + 0.3f * Mathf.Sqrt(rib) + 0.15f * Mathf.Cos(theta) - 0.12f * Mathf.Sin(phi);
                    colors.Add(new Color(light, light, light, 1f));
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j, b = a + lon + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            pumpkinMesh = new Mesh { name = "UI3D_Pumpkin" };
            pumpkinMesh.SetVertices(verts);
            pumpkinMesh.SetColors(colors);
            pumpkinMesh.SetTriangles(tris, 0);
            pumpkinMesh.RecalculateNormals();
            pumpkinMesh.RecalculateBounds();
            return pumpkinMesh;
        }

        /// <summary>尖朝上的小三角（南瓜灯的眼睛），边长约 1。</summary>
        static Mesh TriangleMesh()
        {
            if (triangleMesh != null) return triangleMesh;
            triangleMesh = new Mesh { name = "UI3D_Triangle" };
            triangleMesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.4f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, -0.4f, 0f) });
            triangleMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white });
            triangleMesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            triangleMesh.RecalculateNormals();
            triangleMesh.RecalculateBounds();
            return triangleMesh;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform child in t) SetLayer(child);
        }

        Renderer Solid(Transform parent, string name, Mesh mesh, Vector3 localPos, Color color)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Tint(r, color);
            return r;
        }

        void Tint(Renderer r, Color color)
        {
            block.Clear();
            block.SetColor(ShaderIds.BaseColor, color);
            r.SetPropertyBlock(block);
        }

        /// <summary>极简深色卡：卡底深紫、内衬稍亮；标题白、说明淡紫（深底上对比够，远看也清楚）。</summary>
        static readonly Color CardBase = new Color(0.1f, 0.07f, 0.14f);
        static readonly Color CardPanel = new Color(0.15f, 0.11f, 0.2f);
        static readonly Color CardInk = new Color(1f, 0.97f, 0.93f);
        static readonly Color CardBody = new Color(0.86f, 0.82f, 0.93f);

        /// <summary>3D 文字。height 是一行字的高度（虚拟像素）；shadow 时下面垫一层深色字当描边投影。</summary>
        void Label(Transform parent, string text, Vector3 localPos, float height, Color color, TextAnchor anchor, bool bold, bool shadow)
        {
            if (string.IsNullOrEmpty(text)) return;
            float s = PxToWorld;
            if (shadow)
            {
                string plain = System.Text.RegularExpressions.Regex.Replace(text, "</?color[^>]*>", "");
                foreach (var o in new[] { new Vector2(0f, -3f), new Vector2(2f, -1f), new Vector2(-2f, -1f), new Vector2(0f, 1.5f) })
                    MakeText(parent, plain, localPos + new Vector3(o.x * s, o.y * s, 0.6f * s), height, UiKit.Ink, anchor, bold);
            }
            MakeText(parent, text, localPos, height, color, anchor, bold);
        }

        void MakeText(Transform parent, string text, Vector3 localPos, float height, Color color, TextAnchor anchor, bool bold)
        {
            var go = new GameObject("Text") { layer = Layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            // TextMesh：一行字高 ≈ fontSize × characterSize × 0.1 个单位
            tm.characterSize = height * PxToWorld * 10f / 64f;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.richText = true;
            tm.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            tm.lineSpacing = 1.05f;
            tm.color = color;
            tm.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ==================================================================
        // 文字换行（TextMesh 不会自动换行）
        // ==================================================================

        static float CharWidth(char ch) => ch < 128 ? (ch == ' ' ? 0.3f : 0.55f) : 1f;

        static float Measure(string text)
        {
            float n = 0f;
            bool tag = false;
            foreach (char ch in text)
            {
                if (ch == '<') tag = true;
                if (!tag) n += CharWidth(ch);
                if (ch == '>') tag = false;
            }
            return n;
        }

        static string Wrap(string text, float widthPx, float heightPx)
        {
            if (string.IsNullOrEmpty(text)) return text;
            float max = widthPx / (heightPx * 0.95f);
            var sb = new StringBuilder();
            float line = 0f;
            bool tag = false;
            foreach (char ch in text)
            {
                if (ch == '<') tag = true;
                if (tag) { sb.Append(ch); if (ch == '>') tag = false; continue; }
                if (ch == '\n') { sb.Append(ch); line = 0f; continue; }
                float cw = CharWidth(ch);
                if (line + cw > max && line > 0f)
                {
                    sb.Append('\n');
                    line = 0f;
                    if (ch == ' ') continue;
                }
                sb.Append(ch);
                line += cw;
            }
            return sb.ToString();
        }

        // ==================================================================
        // 网格：带倒角的圆角厚板，明暗烘在顶点颜色里
        // ==================================================================

        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

        /// <summary>w/h/radius/depth/bevel 都是虚拟像素，s 换算成世界单位。正面朝 -Z。</summary>
        static Mesh RoundedBox(float w, float h, float radius, float depth, float bevel, float s)
        {
            string key = $"{w:0.#}|{h:0.#}|{radius:0.#}|{depth:0.#}|{bevel:0.#}|{s:0.#####}";
            if (meshCache.TryGetValue(key, out var cached) && cached != null) return cached;

            radius = Mathf.Min(radius, Mathf.Min(w, h) * 0.5f);
            bevel = Mathf.Min(bevel, radius * 0.9f);
            const int seg = 8;
            var outer = new List<Vector2>();
            var normals = new List<Vector2>();
            Vector2[] centers =
            {
                new Vector2(w * 0.5f - radius, h * 0.5f - radius), new Vector2(-w * 0.5f + radius, h * 0.5f - radius),
                new Vector2(-w * 0.5f + radius, -h * 0.5f + radius), new Vector2(w * 0.5f - radius, -h * 0.5f + radius)
            };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    normals.Add(n);
                    outer.Add(centers[c] + n * radius);
                }

            int count = outer.Count;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            Vector2 light = new Vector2(-0.45f, 0.9f).normalized;
            float zf = -depth * 0.5f, zb = depth * 0.5f;

            Color Gray(float v) => new Color(v, v, v, 1f);
            float FrontShade(float y) => Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(-h * 0.5f, h * 0.5f, y));

            // 正面：内圈扇形
            int centerIndex = verts.Count;
            verts.Add(new Vector3(0f, 0f, zf) * s);
            colors.Add(Gray(FrontShade(0f)));
            int innerStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = outer[i] - normals[i] * bevel;
                verts.Add(new Vector3(p.x, p.y, zf) * s);
                colors.Add(Gray(FrontShade(p.y)));
            }
            for (int i = 0; i < count; i++)
                tris.AddRange(new[] { centerIndex, innerStart + i, innerStart + (i + 1) % count });

            // 倒角：朝左上的边亮，朝右下的边暗
            int bevelStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                float shade = Mathf.Clamp01(0.78f + 0.3f * Vector2.Dot(normals[i], light));
                Vector2 pi = outer[i] - normals[i] * bevel;
                verts.Add(new Vector3(pi.x, pi.y, zf) * s);
                verts.Add(new Vector3(outer[i].x, outer[i].y, zf + bevel * 0.8f) * s);
                colors.Add(Gray(shade));
                colors.Add(Gray(shade * 0.92f));
            }
            for (int i = 0; i < count; i++)
            {
                int a = bevelStart + i * 2, b = bevelStart + ((i + 1) % count) * 2;
                tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            // 侧面
            int sideStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                float shade = 0.5f + 0.16f * Vector2.Dot(normals[i], light);
                verts.Add(new Vector3(outer[i].x, outer[i].y, zf + bevel * 0.8f) * s);
                verts.Add(new Vector3(outer[i].x, outer[i].y, zb) * s);
                colors.Add(Gray(shade));
                colors.Add(Gray(shade * 0.8f));
            }
            for (int i = 0; i < count; i++)
            {
                int a = sideStart + i * 2, b = sideStart + ((i + 1) % count) * 2;
                tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            // 背面
            int backCenter = verts.Count;
            verts.Add(new Vector3(0f, 0f, zb) * s);
            colors.Add(Gray(0.42f));
            int backStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                verts.Add(new Vector3(outer[i].x, outer[i].y, zb) * s);
                colors.Add(Gray(0.42f));
            }
            for (int i = 0; i < count; i++)
                tris.AddRange(new[] { backCenter, backStart + (i + 1) % count, backStart + i });

            var mesh = new Mesh { name = "UI3D_RoundedBox" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshCache[key] = mesh;
            return mesh;
        }
    }
}
