using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuteSurvivors
{
    /// <summary>
    /// 代码生成的发光特效：火花爆发、拖尾、扇形刀光、闪电、光环。
    /// 全部用一个「叠加发光」的粒子材质（Assets/Resources/VfxParticle.mat，编辑器里自动生成，保证打包后也有），
    /// 贴图在运行时用代码画（柔光圆点、圆环）。不需要任何特效素材。
    /// </summary>
    public static partial class Vfx
    {
        static Material dotMaterial, ringMaterial, solidMaterial, alphaMaterial;
        // Kenney 贴图材质（没有贴图时退回代码画的）
        static Material sparkMaterial, magicMaterial, impactMaterial, electricMaterial, smokeMaterial;
        static Texture2D dotTexture, ringTexture;
        static Mesh quadMesh;
        static ParticleSystem sparks;
        static EffectPool lines, rings;

        static int hitSparkFrame;
        static int hitSparksThisFrame;

        // ---------------- 材质 ----------------

        public static Material GlowMaterial
        {
            get { Init(); return dotMaterial; }
        }

        /// <summary>纯色发光材质（刀光、闪电、拖尾、毒池用），颜色用 Tint 或顶点色控制。</summary>
        public static Material SolidMaterial
        {
            get { Init(); return solidMaterial; }
        }

        /// <summary>把材质设成「透明 + 叠加发光 + 双面」。编辑器生成材质时也调用它。</summary>
        public static void ConfigureAdditive(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void Init()
        {
            if (dotMaterial != null && solidMaterial != null && ringMaterial != null && alphaMaterial != null) return;

            Material template = Resources.Load<Material>("VfxParticle");
            if (template == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                template = new Material(shader);
                ConfigureAdditive(template);
            }
            vfxTemplate = template;

            dotTexture = MakeDotTexture(64);
            ringTexture = MakeRingTexture(128);
            var lib = VfxLibrary.Load();
            Texture2D Pick(Texture2D kenney, Texture2D fallback) => kenney != null ? kenney : fallback;

            dotMaterial = WithTexture(template, dotTexture, "VFX_Dot");
            ringMaterial = WithTexture(template, Pick(lib != null ? lib.ring : null, ringTexture), "VFX_Ring");
            sparkMaterial = WithTexture(template, Pick(lib != null ? lib.spark : null, dotTexture), "VFX_Spark");
            magicMaterial = WithTexture(template, Pick(lib != null ? lib.magicCircle : null, ringTexture), "VFX_Magic");
            impactMaterial = WithTexture(template, Pick(lib != null ? lib.impact : null, dotTexture), "VFX_Impact");
            electricMaterial = WithTexture(template, Pick(lib != null ? lib.electric : null, dotTexture), "VFX_Electric");
            solidMaterial = WithTexture(template, Texture2D.whiteTexture, "VFX_Solid");

            // 半透明（非叠加）版本：能把地面压暗，用于焦痕、裂痕。
            alphaMaterial = WithTexture(template, Pick(lib != null ? lib.scorch : null, dotTexture), "VFX_AlphaScorch");
            alphaMaterial.SetFloat("_Blend", 0f);
            alphaMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            alphaMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            alphaMaterial.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            alphaMaterial.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            alphaMaterial.renderQueue = (int)RenderQueue.Transparent - 10;

            smokeMaterial = new Material(alphaMaterial) { name = "VFX_Smoke" };
            smokeMaterial.mainTexture = Pick(lib != null ? lib.smoke : null, dotTexture);
            if (smokeMaterial.HasProperty("_BaseMap")) smokeMaterial.SetTexture("_BaseMap", smokeMaterial.mainTexture);
            smokeMaterial.renderQueue = (int)RenderQueue.Transparent;
        }

        static Material WithTexture(Material template, Texture texture, string name)
        {
            var m = new Material(template) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            m.mainTexture = texture;
            return m;
        }

        static Texture2D MakeDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return tex;
        }

        static Texture2D MakeRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                // 靠外圈的一道亮环，内侧有一点淡淡的光
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.12f);
                float inner = d < 0.85f ? 0.15f * d : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ring + inner)));
            }
            tex.Apply();
            return tex;
        }

        // ---------------- 火花爆发 ----------------

        static void EnsureSparks()
        {
            Init();
            if (sparks != null) return;

            var go = new GameObject("VFX_Sparks");
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparks.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.4f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.maxParticles = 3000;
            main.gravityModifier = 0.5f;

            var emission = sparks.emission;
            emission.rateOverTime = 0f;

            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var shrink = sparks.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            sparks.Play();
        }

        /// <summary>在 position 迸出一团发光粒子。upward 为 true 时粒子主要往上飞。</summary>
        public static void Burst(Vector3 position, Color color, int count, float speed = 4f, float size = 0.2f,
                                 float lifetime = 0.4f, bool upward = false)
        {
            EnsureSparks();
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,
                startColor = color,
                startSize = size,
                startLifetime = lifetime,
            };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                if (upward) dir.y = Mathf.Abs(dir.y) * 2f + 0.5f;
                else dir.y = Mathf.Abs(dir.y) * 0.8f;
                p.velocity = dir.normalized * speed * Random.Range(0.4f, 1f);
                p.startSize = size * Random.Range(0.6f, 1.2f);
                sparks.Emit(p, 1);
            }
        }

        /// <summary>打中敌人的小火花。同一帧最多迸十几次，几百只怪同时被打也不会卡。</summary>
        public static void HitSpark(Vector3 position)
        {
            if (Time.frameCount != hitSparkFrame)
            {
                hitSparkFrame = Time.frameCount;
                hitSparksThisFrame = 0;
            }
            if (++hitSparksThisFrame > 14) return;
            Burst(position, new Color(1f, 0.92f, 0.6f), 4, 5f, 0.16f, 0.22f);
            HitStar(position, new Color(1f, 0.9f, 0.6f), 0.8f);
        }

        // ---------------- 拖尾 ----------------

        public static TrailRenderer AddTrail(GameObject go, Color color, float width, float time)
        {
            Init();
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = solidMaterial;
            trail.time = time;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = width;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            return trail;
        }

        // ---------------- 扇形刀光 ----------------

        /// <summary>在 position 朝 direction 显示一道扇形刀光，半径 radius。</summary>
        /// <summary>
        /// 挥砍刀光。现在用 3D 挥砍轨迹（见 VfxSwing），连续挥砍左右交替；
        /// 原来平铺在地上的扇形/月牙贴片在 3D 镜头里像贴纸，已不再使用。
        /// </summary>
        public static void Arc(Vector3 position, Vector3 direction, float radius, Color color, float duration = 0.15f)
        {
            // 导入了 Free Slash VFX 就用它的现成刀光，没有再用代码画的
            if (SlashPrefab(position, direction, radius * 1.15f, color, 0.45f)) return; // 往前推一些，别贴在身上
            Swing(position + Vector3.up * 0.35f, direction, radius * 0.95f, color, 150f, null, Mathf.Clamp(duration * 0.6f, 0.07f, 0.14f));
            SlashArc(position, direction, radius * 0.9f, color);
        }

        // ---------------- 闪电 ----------------

        /// <summary>从天上劈到 target 的一道锯齿闪电，落地迸火花。</summary>
        public static void Lightning(Vector3 target, Color color)
        {
            Init();
            if (lines == null) lines = new EffectPool(CreateLineObject);
            TimedHide fx = lines.Get();
            var line = fx.GetComponent<LineRenderer>();

            const int points = 9;
            line.positionCount = points;
            Vector3 top = target + new Vector3(Random.Range(-1f, 1f), 9f, Random.Range(-1f, 1f));
            for (int i = 0; i < points; i++)
            {
                float t = (float)i / (points - 1);
                Vector3 p = Vector3.Lerp(top, target, t);
                if (i > 0 && i < points - 1) p += new Vector3(Random.Range(-0.45f, 0.45f), 0f, Random.Range(-0.45f, 0.45f));
                line.SetPosition(i, p);
            }
            line.startColor = Color.white;
            line.endColor = color;
            line.widthMultiplier = 0.35f;
            fx.Show(0.12f);

            Bolt(target, color);
            Cfx(l => l.cfxElectricHit, target + Vector3.up * 0.4f, 1f); // Cartoon FX 电击爆点
            Burst(target + Vector3.up * 0.2f, color, 14, 6f, 0.25f, 0.35f, true);
            Flash(target + Vector3.up * 1.5f, color, 7f, 4f, 0.15f);
            GroundDecal(ref electrics, "VFX_Electric", electricMaterial, target, 1.8f, color, 0.18f, false);
        }

        /// <summary>一道直线光束（箭雨落下的箭影等），很快消失。</summary>
        public static void Streak(Vector3 from, Vector3 to, Color color, float width)
        {
            Init();
            if (lines == null) lines = new EffectPool(CreateLineObject);
            TimedHide fx = lines.Get();
            var line = fx.GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startColor = new Color(color.r, color.g, color.b, 0f);
            line.endColor = Color.white;
            line.widthMultiplier = width;
            fx.Show(0.1f);
        }

        static GameObject CreateLineObject()
        {
            var go = new GameObject("VFX_Lightning");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = solidMaterial;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.35f;
            line.widthCurve = AnimationCurve.Linear(0f, 0.6f, 1f, 1f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return go;
        }

        // ---------------- 光环 ----------------

        /// <summary>
        /// 冲击波：沿着圆周扬起一圈带颜色的烟尘，再向四周飞散一把火星。
        /// （原来是一张圆环贴图放大淡出，边缘硬、看着廉价，换成了软的烟尘）
        /// </summary>
        public static void Ring(Vector3 center, Color color, float fromRadius, float toRadius, float duration)
        {
            Init();
            center.y = 0.15f;
            float radius = Mathf.Lerp(fromRadius, toRadius, 0.65f);
            int puffs = Mathf.Clamp(Mathf.RoundToInt(toRadius * 2.4f), 6, 18);
            Color mist = Color.Lerp(color, new Color(0.55f, 0.52f, 0.5f), 0.25f);
            mist.a = Mathf.Min(color.a, 0.5f);
            float start = Random.value * 360f;
            for (int i = 0; i < puffs; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, start + i * 360f / puffs, 0f) * Vector3.forward;
                Smoke(center + dir * radius, 1, mist, 0.25f + toRadius * 0.04f);
            }
            Burst(center, color, Mathf.Clamp(puffs, 6, 14), Mathf.Max(2f, toRadius / Mathf.Max(0.1f, duration) * 0.5f),
                  0.13f, Mathf.Clamp(duration, 0.25f, 0.6f), false);
        }

        static GameObject CreateRingObject()
        {
            if (quadMesh == null) quadMesh = BuildFlatQuad();
            var go = new GameObject("VFX_Ring");
            go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ringMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ScaleOverLife>();
            go.AddComponent<FadeOverLife>();
            return go;
        }

        static Mesh BuildFlatQuad()
        {
            var mesh = new Mesh { name = "FlatQuad" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f),
            });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            mesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- 持续粒子（毒池冒泡等） ----------------

        /// <summary>挂在 parent 下、在一个圆面上持续往上冒的粒子。</summary>
        public static ParticleSystem CreateBubbles(Transform parent, Color color, float radius)
        {
            Init();
            var go = new GameObject("VFX_Bubbles");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // 圆面躺平，粒子朝上

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startColor = color;
            main.maxParticles = 300;

            var emission = ps.emission;
            emission.rateOverTime = 18f * Mathf.Max(1f, radius);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dotMaterial;
            ps.Play();
            return ps;
        }

        /// <summary>给发光材质的物体上色（含透明度）。</summary>
        public static void Tint(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(ShaderIds.BaseColor, color);
            renderer.SetPropertyBlock(block);
        }
    }
}
