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
        static Material sparkMaterial, slashMaterial, magicMaterial, impactMaterial, electricMaterial, smokeMaterial;
        static bool hasSlashTexture;
        static Texture2D dotTexture, ringTexture;
        static Mesh arcMesh, quadMesh;
        static ParticleSystem sparks;
        static EffectPool lines, rings, arcs;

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
            hasSlashTexture = lib != null && lib.slash != null;
            slashMaterial = hasSlashTexture ? WithTexture(template, lib.slash, "VFX_Slash") : null;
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
        public static void Arc(Vector3 position, Vector3 direction, float radius, Color color, float duration = 0.15f)
        {
            Init();
            if (arcs == null) arcs = new EffectPool(CreateArcObject);
            TimedHide fx = arcs.Get();
            fx.transform.position = position;
            if (hasSlashTexture)
            {
                // Kenney 月牙贴图：月牙鼓起的一侧朝攻击方向，贴图边长约为半径的 2.6 倍
                fx.transform.rotation = Quaternion.LookRotation(-direction);
                fx.GetComponent<ScaleOverLife>().Play(Vector3.one * radius * 2.1f, Vector3.one * radius * 2.7f, duration);
            }
            else
            {
                fx.transform.rotation = Quaternion.LookRotation(direction);
                fx.GetComponent<ScaleOverLife>().Play(Vector3.one * radius * 0.75f, Vector3.one * radius * 1.05f, duration);
            }
            fx.GetComponent<FadeOverLife>().Play(color, duration);
            fx.Show(duration);
        }

        static GameObject CreateArcObject()
        {
            if (hasSlashTexture) return CreateFlatObject("VFX_Slash", slashMaterial);
            if (arcMesh == null) arcMesh = BuildArcMesh(130f, 0.45f, 1f, 24);
            var go = new GameObject("VFX_SlashArc");
            go.AddComponent<MeshFilter>().sharedMesh = arcMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = solidMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ScaleOverLife>();
            go.AddComponent<FadeOverLife>();
            return go;
        }

        /// <summary>一个平躺在地上的扇环，中间亮、两端和内圈淡。</summary>
        /// <summary>
        /// 平躺在地上的扇环刀光。学自 z4gon 的斩击：沿挥动方向做渐变——刀尖最亮、刀尾渐隐，
        /// 外缘一道亮边、内侧发虚，看起来像一道「划过去」的弧光，而不是一块扇形贴片。
        /// </summary>
        static Mesh BuildArcMesh(float angle, float inner, float outer, int segments)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            float mid = Mathf.Lerp(inner, outer, 0.72f);
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = (-angle * 0.5f + angle * t) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                // 刀尾(t=0)几乎透明，往刀尖越来越亮，最尖端收一点圆角
                float sweep = Mathf.Pow(t, 1.6f) * Mathf.Clamp01((1f - t) * 10f);
                vertices.Add(dir * inner);
                colors.Add(new Color(1f, 1f, 1f, 0f));
                vertices.Add(dir * mid);
                colors.Add(new Color(1f, 1f, 1f, 0.45f * sweep));
                vertices.Add(dir * outer);
                colors.Add(new Color(1f, 1f, 1f, sweep));
                if (i == segments) break;
                int v = i * 3;
                triangles.AddRange(new[] { v, v + 1, v + 4, v, v + 4, v + 3 });
                triangles.AddRange(new[] { v + 1, v + 2, v + 5, v + 1, v + 5, v + 4 });
            }
            var mesh = new Mesh { name = "SlashArc" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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

        /// <summary>地上一圈从 fromRadius 扩散到 toRadius 并淡出的光环。</summary>
        public static void Ring(Vector3 center, Color color, float fromRadius, float toRadius, float duration)
        {
            Init();
            if (rings == null) rings = new EffectPool(CreateRingObject);
            TimedHide fx = rings.Get();
            center.y = 0.08f;
            fx.transform.position = center;
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * fromRadius * 2f, Vector3.one * toRadius * 2f, duration);
            fx.GetComponent<FadeOverLife>().Play(color, duration);
            fx.Show(duration);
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
