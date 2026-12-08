using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuteSurvivors
{
    /// <summary>
    /// 「大招级」特效积木，思路学自 Unity 官方 VFX Graph 陨石示例和 z4gon 的冰霜/斩击特效：
    /// 一个好的冲击特效 = 预警 → 本体 → 撞击瞬间（闪光、冲击环、震屏）→ 余波（碎石、焦痕、残留）。
    /// 这里提供：预警圈、闪光点光源、地面焦痕、碎石飞溅、冰晶尖刺。全部对象池复用。
    /// </summary>
    public static partial class Vfx
    {
        static EffectPool discs, decals, spikes, impacts, magics, electrics;
        static ParticleSystem smoke;
        static readonly List<LightFlash> flashLights = new List<LightFlash>();
        static ParticleSystem debris;
        static Mesh crystalMesh;
        static readonly Dictionary<Color, Material> spikeMaterials = new Dictionary<Color, Material>();

        // ---------------- 预警 ----------------

        /// <summary>
        /// 地面预警：外圈固定在 radius，里面一块光斑在 seconds 内从中心长满。
        /// 光斑填满的一刻就是落地的一刻，玩家一眼能看懂「哪里、多久」。
        /// </summary>
        public static void Telegraph(Vector3 center, float radius, Color color, float seconds)
        {
            Init();
            center.y = 0.06f;
            if (rings == null) rings = new EffectPool(CreateRingObject);
            TimedHide ring = rings.Get();
            ring.transform.position = center;
            ring.GetComponent<ScaleOverLife>().Play(Vector3.one * radius * 2f, Vector3.one * radius * 2f, seconds);
            Color edge = color;
            edge.a = 0.8f;
            ring.GetComponent<FadeOverLife>().Play(edge, seconds * 3f); // 用较长的淡出时长，保持接近不透明
            ring.Show(seconds);

            if (discs == null) discs = new EffectPool(() => CreateFlatObject("VFX_TelegraphFill", dotMaterial));
            TimedHide fill = discs.Get();
            fill.transform.position = center + Vector3.up * 0.01f;
            fill.GetComponent<ScaleOverLife>().Play(Vector3.zero, Vector3.one * radius * 2.2f, seconds);
            Color inner = color;
            inner.a = 0.45f;
            fill.GetComponent<FadeOverLife>().Play(inner, seconds * 3f);
            fill.Show(seconds);
        }

        // ---------------- 闪光 ----------------

        /// <summary>撞击瞬间的点光源闪一下，把周围地面和怪物照亮。最多同时 6 盏，多了就跳过。</summary>
        public static void Flash(Vector3 position, Color color, float range, float intensity, float seconds)
        {
            LightFlash free = null;
            foreach (var f in flashLights)
                if (f != null && !f.gameObject.activeSelf) { free = f; break; }
            if (free == null)
            {
                if (flashLights.Count >= 6) return;
                var go = new GameObject("VFX_Flash");
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                free = go.AddComponent<LightFlash>();
                flashLights.Add(free);
            }
            free.transform.position = position;
            free.gameObject.SetActive(true);
            free.Play(color, range, intensity, seconds);
        }

        // ---------------- 焦痕 ----------------

        /// <summary>地上留一块慢慢淡掉的深色痕迹（陨石坑、砸地裂痕）。</summary>
        public static void Scorch(Vector3 center, float radius, Color color, float seconds)
        {
            Init();
            if (decals == null) decals = new EffectPool(() => CreateFlatObject("VFX_Scorch", alphaMaterial));
            TimedHide fx = decals.Get();
            center.y = 0.04f;
            fx.transform.position = center;
            fx.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float size = radius * 2f;
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * size * 0.7f, Vector3.one * size, 0.15f);
            fx.GetComponent<FadeOverLife>().Play(color, seconds);
            fx.Show(seconds);
        }

        // ---------------- 碎石 ----------------

        /// <summary>撞击点飞出一把小石块，抛物线落地后弹一下再消失。</summary>
        public static void Debris(Vector3 position, Color color, int count, float force)
        {
            EnsureDebris();
            var p = new ParticleSystem.EmitParams { position = position + Vector3.up * 0.3f, startColor = color };
            for (int i = 0; i < count; i++)
            {
                Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(0.4f, 1f);
                p.velocity = new Vector3(flat.x, Random.Range(1.2f, 2.2f), flat.y) * force;
                p.startSize = Random.Range(0.12f, 0.32f);
                p.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                p.angularVelocity3D = Random.insideUnitSphere * 400f;
                p.startLifetime = Random.Range(0.9f, 1.4f);
                debris.Emit(p, 1);
            }
        }

        static void EnsureDebris()
        {
            if (debris != null) return;
            var go = new GameObject("VFX_Debris");
            debris = go.AddComponent<ParticleSystem>();
            debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = debris.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.gravityModifier = 2.2f;
            main.startRotation3D = true;
            main.maxParticles = 600;
            var emission = debris.emission;
            emission.rateOverTime = 0f;
            var shape = debris.shape;
            shape.enabled = false;

            // 落到地面（y=0 的平面）会弹一下
            var floor = new GameObject("DebrisFloor").transform;
            floor.SetParent(go.transform, false);
            var collision = debris.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, floor);
            collision.bounce = 0.3f;
            collision.dampen = 0.5f;
            collision.radiusScale = 0.5f;

            var shrink = debris.sizeOverLifetime;
            shrink.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f));
            shrink.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = CrystalMesh();
            // 用 URP 粒子着色器的不透明版本，粒子颜色决定石块颜色
            var template = Resources.Load<Material>("VfxParticle");
            var material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.name = "VFX_Debris";
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)RenderQueue.Geometry;
            material.mainTexture = Texture2D.whiteTexture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;

            debris.Play();
        }

        // ---------------- 冰晶尖刺 ----------------

        /// <summary>
        /// 从地面「噌」地冒出一根冰晶（学自 z4gon 冰霜攻击：分波出现、随机角度、越往外越倾斜），
        /// 停留一会儿后缩回地下。tilt 是向外倾斜的角度。
        /// </summary>
        public static void Spike(Vector3 position, Vector3 outward, float tilt, float height, float width, Color color, float life)
        {
            Init();
            if (spikes == null) spikes = new EffectPool(CreateSpikeObject);
            TimedHide fx = spikes.Get();
            position.y = 0f;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.001f) outward = Vector3.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, outward.normalized);
            fx.transform.position = position;
            fx.transform.rotation = Quaternion.AngleAxis(tilt, axis) * Quaternion.Euler(0f, Random.Range(0f, 90f), 0f);

            fx.GetComponent<Renderer>().sharedMaterial = SpikeMaterial(color);
            fx.GetComponent<SpikeLife>().Play(new Vector3(width, height, width), life);
            fx.Show(life);
        }

        static GameObject CreateSpikeObject()
        {
            var go = new GameObject("VFX_IceSpike");
            go.AddComponent<MeshFilter>().sharedMesh = CrystalMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.On;
            go.AddComponent<SpikeLife>();
            return go;
        }

        static Material SpikeMaterial(Color color)
        {
            if (spikeMaterials.TryGetValue(color, out var m) && m != null) return m;
            // 借用 Prims 的不透明受光材质，冰晶就有明暗面
            var probe = Prims.Create(PrimitiveType.Cube, color, Vector3.one, null, "probe", false);
            m = probe.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(probe);
            spikeMaterials[color] = m;
            return m;
        }

        /// <summary>四棱锥晶体：底面边长 1，高 1，底面在 y=0。也拿来当碎石。</summary>
        static Mesh CrystalMesh()
        {
            if (crystalMesh != null) return crystalMesh;
            Vector3 top = new Vector3(0f, 1f, 0f);
            Vector3 a = new Vector3(-0.5f, 0f, -0.5f), b = new Vector3(0.5f, 0f, -0.5f);
            Vector3 c = new Vector3(0.5f, 0f, 0.5f), d = new Vector3(-0.5f, 0f, 0.5f);
            // 每个面独立顶点，法线分明，像切面晶体
            var v = new List<Vector3> { a, top, b, b, top, c, c, top, d, d, top, a, a, b, c, a, c, d };
            var t = new List<int>();
            for (int i = 0; i < v.Count; i++) t.Add(i);
            crystalMesh = new Mesh { name = "Crystal" };
            crystalMesh.SetVertices(v);
            crystalMesh.SetTriangles(t, 0);
            crystalMesh.RecalculateNormals();
            crystalMesh.RecalculateBounds();
            return crystalMesh;
        }

        // ---------------- Kenney 贴图特效 ----------------

        /// <summary>撞击瞬间地面上炸开的星形爆光（很快放大、淡出）。</summary>
        public static void ImpactFlash(Vector3 center, float radius, Color color, float seconds = 0.22f)
        {
            Init();
            GroundDecal(ref impacts, "VFX_Impact", impactMaterial, center, radius, color, seconds, true);
        }

        /// <summary>施法时脚下的旋转魔法阵。</summary>
        public static void MagicCircle(Vector3 center, float radius, Color color, float seconds)
        {
            Init();
            if (magics == null)
                magics = new EffectPool(() =>
                {
                    var go = CreateFlatObject("VFX_MagicCircle", magicMaterial);
                    go.AddComponent<Spin>();
                    return go;
                });
            TimedHide fx = magics.Get();
            center.y = 0.07f;
            fx.transform.position = center;
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * radius * 1.4f, Vector3.one * radius * 2.1f, Mathf.Min(0.25f, seconds));
            fx.GetComponent<FadeOverLife>().Play(color, seconds * 1.3f);
            fx.Show(seconds);
        }

        /// <summary>平铺在地面上的一次性贴花：从 70% 放大到 100%（grow 时到 130%）并淡出。</summary>
        static void GroundDecal(ref EffectPool pool, string name, Material material, Vector3 center, float radius,
                                Color color, float seconds, bool grow)
        {
            Init();
            if (pool == null) pool = new EffectPool(() => CreateFlatObject(name, material));
            TimedHide fx = pool.Get();
            center.y = 0.08f;
            fx.transform.position = center;
            fx.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float size = radius * 2f;
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * size * 0.7f, Vector3.one * size * (grow ? 1.3f : 1f), seconds);
            fx.GetComponent<FadeOverLife>().Play(color, seconds);
            fx.Show(seconds);
        }

        /// <summary>冒一团慢慢上升、变大、淡去的烟尘。</summary>
        public static void Smoke(Vector3 position, int count, Color color, float spread = 1f)
        {
            Init();
            if (smoke == null)
            {
                var go = new GameObject("VFX_Smoke");
                smoke = go.AddComponent<ParticleSystem>();
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = smoke.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startSpeed = 0f;
                main.maxParticles = 400;
                var emission = smoke.emission;
                emission.rateOverTime = 0f;
                var shape = smoke.shape;
                shape.enabled = false;
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
                var fade = smoke.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = smokeMaterial;
                smoke.Play();
            }

            var p = new ParticleSystem.EmitParams { startColor = color };
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle * spread;
                p.position = position + new Vector3(o.x, Random.Range(0.2f, 0.8f), o.y);
                p.velocity = new Vector3(o.x * 0.4f, Random.Range(0.6f, 1.3f), o.y * 0.4f);
                p.startSize = Random.Range(1.2f, 2.2f) * Mathf.Max(0.6f, spread);
                p.startLifetime = Random.Range(1.1f, 1.8f);
                p.rotation = Random.Range(0f, 360f);
                p.angularVelocity = Random.Range(-40f, 40f);
                smoke.Emit(p, 1);
            }
        }

        // ---------------- 场景用 ----------------

        /// <summary>
        /// 一直留在地上的发光圆圈（地图地点的范围圈、读条填充）。ring 为 true 用圆环贴图，否则用柔光圆斑。
        /// 返回渲染器，可以用 Vfx.Tint 改颜色、改 transform.localScale 改大小。
        /// </summary>
        public static Renderer CreateGroundDecal(Transform parent, float radius, Color color, bool ring)
        {
            Init();
            var go = new GameObject(ring ? "AreaRing" : "AreaFill");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, ring ? 0.07f : 0.06f, 0f);
            go.transform.localScale = Vector3.one * radius * 2f;
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ring ? ringMaterial : dotMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Tint(r, color);
            return r;
        }

        /// <summary>悬浮的发光水晶（上下两个四棱锥拼成的八面体），会缓慢旋转、上下浮动。</summary>
        public static GameObject CreateCrystal(Transform parent, Vector3 localPosition, float size, Color color)
        {
            Init();
            var root = new GameObject("Crystal");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            for (int i = 0; i < 2; i++)
            {
                var half = new GameObject(i == 0 ? "Top" : "Bottom");
                half.transform.SetParent(root.transform, false);
                half.transform.localRotation = i == 0 ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
                half.transform.localScale = new Vector3(size * 0.7f, size, size * 0.7f);
                half.AddComponent<MeshFilter>().sharedMesh = CrystalMesh();
                var r = half.AddComponent<MeshRenderer>();
                r.sharedMaterial = solidMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                Tint(r, color);
            }
            root.AddComponent<Floater>();
            return root;
        }

        /// <summary>一道从天而降的淡淡光柱（半透明叠加的圆柱）。</summary>
        public static GameObject CreateBeam(Transform parent, float radius, float height, Color color)
        {
            Init();
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "LightBeam";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = solidMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Tint(r, color);
            return go;
        }

        /// <summary>一团发光的光球（给雕像头骨、法器加光晕）。</summary>
        public static GameObject CreateGlowOrb(Transform parent, Vector3 localPosition, float size, Color color)
        {
            Init();
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "GlowOrb";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Tint(r, color);
            go.AddComponent<Floater>().bob = 0.08f;
            return go;
        }

        /// <summary>地上一个慢慢旋转的魔法阵（Kenney 魔法阵贴图）。</summary>
        public static GameObject CreateMagicCircle(Transform parent, float radius, Color color)
        {
            Init();
            var go = new GameObject("MagicCircle");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            go.transform.localScale = Vector3.one * radius * 2f;
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = magicMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Tint(r, color);
            go.AddComponent<Spin>().degreesPerSecond = 20f;
            return go;
        }

        /// <summary>地面贴花用的平面网格（1×1，躺平）。</summary>
        public static Mesh FlatQuad
        {
            get { if (quadMesh == null) quadMesh = BuildFlatQuad(); return quadMesh; }
        }

        /// <summary>生成一个固定颜色的深色污渍材质（半透明，Kenney 焦痕贴图），给场景铺地面细节用。</summary>
        public static Material CreateStainMaterial(Color color)
        {
            Init();
            if (alphaMaterial == null) return null;
            var m = new Material(alphaMaterial) { name = "DungeonStain" };
            m.SetColor(ShaderIds.BaseColor, color);
            return m;
        }

        // ---------------- 工具 ----------------

        static GameObject CreateFlatObject(string name, Material material)
        {
            if (quadMesh == null) quadMesh = BuildFlatQuad();
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ScaleOverLife>();
            go.AddComponent<FadeOverLife>();
            return go;
        }
    }

    /// <summary>缓慢旋转并上下浮动（悬浮水晶、光球）。</summary>
    public class Floater : MonoBehaviour
    {
        public float bob = 0.25f;
        public float spin = 60f;
        Vector3 basePosition;
        float seed;

        void Start()
        {
            basePosition = transform.localPosition;
            seed = Random.value * 10f;
        }

        void Update()
        {
            transform.localPosition = basePosition + Vector3.up * Mathf.Sin(Time.time * 2f + seed) * bob;
            transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.Self);
        }
    }

    /// <summary>绕竖直轴慢慢转（魔法阵用）。</summary>
    public class Spin : MonoBehaviour
    {
        public float degreesPerSecond = 90f;
        void Update() => transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
    }

    /// <summary>闪光点光源：瞬间亮起再快速熄灭，结束后自己隐藏回池。</summary>
    public class LightFlash : MonoBehaviour
    {
        Light lightSource;
        float start, duration, peak;

        public void Play(Color color, float range, float intensity, float seconds)
        {
            if (lightSource == null) lightSource = GetComponent<Light>();
            lightSource.color = color;
            lightSource.range = range;
            peak = intensity;
            duration = Mathf.Max(0.02f, seconds);
            start = Time.time;
            lightSource.intensity = peak;
        }

        void Update()
        {
            float t = (Time.time - start) / duration;
            if (t >= 1f) { gameObject.SetActive(false); return; }
            lightSource.intensity = peak * (1f - t) * (1f - t);
        }
    }

    /// <summary>冰晶生长：0.08 秒冒出（略微冲过头再回弹），停留，最后 0.25 秒缩回地下。</summary>
    public class SpikeLife : MonoBehaviour
    {
        Vector3 size;
        float start, life;

        public void Play(Vector3 targetSize, float seconds)
        {
            size = targetSize;
            life = Mathf.Max(0.4f, seconds);
            start = Time.time;
            transform.localScale = new Vector3(size.x, 0.01f, size.z);
        }

        void Update()
        {
            float age = Time.time - start;
            float k;
            if (age < 0.08f) k = Mathf.Lerp(0f, 1.15f, age / 0.08f);
            else if (age < 0.16f) k = Mathf.Lerp(1.15f, 1f, (age - 0.08f) / 0.08f);
            else if (age > life - 0.25f) k = Mathf.Clamp01((life - age) / 0.25f);
            else k = 1f;
            transform.localScale = new Vector3(size.x, Mathf.Max(0.01f, size.y * k), size.z);
        }
    }
}
