using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuteSurvivors
{
    /// <summary>
    /// 贴图特效（Kenney Particle Pack，CC0）：一张发光贴图 + 放大淡出，0.1~0.3 秒。
    /// - HitStar   打中敌人的四角星光（star_06），朝向镜头
    /// - SlashArc  近战挥砍时躺在地上的月牙刀光（slash_04），月牙朝攻击方向
    /// - Scratch   爪痕 / 连斩的斜三道（scratch_01），朝向镜头
    /// - Bolt      从天劈下的竖直闪电（spark_05），只绕竖轴转向镜头
    /// - Muzzle    远程攻击出手时的火舌（muzzle_02），躺在地上朝射击方向
    /// 没有生成贴图清单（VfxLibrary）时这些方法什么都不做，原来的代码特效照常显示。
    /// </summary>
    public static partial class Vfx
    {
        enum Facing { Camera, Ground, Upright }

        static Material vfxTemplate;
        static Mesh spriteQuad;
        static readonly Dictionary<Texture2D, EffectPool> spritePools = new Dictionary<Texture2D, EffectPool>();
        static readonly Dictionary<Texture2D, Material> spriteMaterials = new Dictionary<Texture2D, Material>();
        static Transform cameraTransform;
        static int hitStarFrame, hitStarsThisFrame;

        public static void HitStar(Vector3 position, Color color, float size = 0.9f)
        {
            if (Time.frameCount != hitStarFrame) { hitStarFrame = Time.frameCount; hitStarsThisFrame = 0; }
            if (++hitStarsThisFrame > 6) return; // 几百只怪同时挨打时不刷屏
            var lib = VfxLibrary.Load();
            Sprite(lib != null ? lib.hitStar : null, position, Vector3.forward, Facing.Camera, color,
                   size * 0.5f, size * 1.1f, 0.12f, Random.Range(0f, 90f));
        }

        public static void SlashArc(Vector3 position, Vector3 direction, float radius, Color color, float seconds = 0.16f)
        {
            var lib = VfxLibrary.Load();
            Sprite(lib != null ? lib.slashArc : null, position + direction.normalized * radius * 0.25f, direction,
                   Facing.Ground, color, radius * 1.5f, radius * 2.2f, seconds, 0f);
        }

        public static void Scratch(Vector3 position, Color color, float size = 1.6f)
        {
            var lib = VfxLibrary.Load();
            Sprite(lib != null ? lib.scratch : null, position, Vector3.forward, Facing.Camera, color,
                   size * 0.8f, size * 1.15f, 0.18f, Random.Range(-30f, 30f));
        }

        public static void Bolt(Vector3 ground, Color color, float height = 8f)
        {
            var lib = VfxLibrary.Load();
            Sprite(lib != null ? lib.bolt : null, ground + Vector3.up * height * 0.5f, Vector3.forward, Facing.Upright,
                   color, height, height, 0.14f, Random.value < 0.5f ? 0f : 180f);
        }

        static readonly Dictionary<Texture2D, Material> orbMaterials = new Dictionary<Texture2D, Material>();

        /// <summary>
        /// 发光法球 / 魂晶：外面一团柔光，中间一颗慢慢转的四角星，永远正对镜头（不是方块，暗处一眼能看见）。
        /// 挂在 parent 下面，返回 false 表示贴图清单还没生成。
        /// </summary>
        public static bool GlowOrb(Transform parent, Color color, float size)
        {
            var lib = VfxLibrary.Load();
            if (lib == null || lib.softGlow == null || lib.hitStar == null) return false;
            Init();
            AddBillboard(parent, OrbMaterial(lib.softGlow), color * 0.9f, size * 2.2f, 0f);
            AddBillboard(parent, OrbMaterial(lib.hitStar), Color.Lerp(color, Color.white, 0.5f), size * 1.3f, 40f);
            return true;
        }

        /// <summary>掉落物底下的一圈柔光（经验遗骸用），颜色区分档位，暗处也看得见。</summary>
        public static bool GlowHalo(Transform parent, Color color, float size, float height = 0f)
        {
            var lib = VfxLibrary.Load();
            if (lib == null || lib.softGlow == null) return false;
            Init();
            AddBillboard(parent, OrbMaterial(lib.softGlow), color * 0.75f, size, 0f);
            if (height != 0f) parent.GetChild(parent.childCount - 1).localPosition = Vector3.up * height;
            return true;
        }

        static Material OrbMaterial(Texture2D texture)
        {
            if (orbMaterials.TryGetValue(texture, out var m) && m != null) return m;
            m = new Material(vfxTemplate) { name = "VFX_Orb_" + texture.name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            m.mainTexture = texture;
            m.SetFloat("_Cull", 0f);
            orbMaterials[texture] = m;
            return m;
        }

        static void AddBillboard(Transform parent, Material material, Color color, float size, float spin)
        {
            var go = new GameObject(material.name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = SpriteQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Tint(r, color);
            go.AddComponent<FaceCamera>().spin = spin;
        }

        /// <summary>
        /// 剑气：一弯平躺的发光月牙（slash_04），月牙朝 parent 的前方，再垫一团柔光。挂在飞行物下面跟着飞。
        /// </summary>
        public static bool SwordWave(Transform parent, Color color, float size)
        {
            var lib = VfxLibrary.Load();
            if (lib == null || lib.slashArc == null || lib.softGlow == null) return false;
            Init();
            var arc = new GameObject("WaveArc");
            arc.transform.SetParent(parent, false);
            arc.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            arc.transform.localScale = new Vector3(size * 2.2f, size * 1.6f, 1f);
            arc.AddComponent<MeshFilter>().sharedMesh = SpriteQuad;
            var r = arc.AddComponent<MeshRenderer>();
            r.sharedMaterial = OrbMaterial(lib.slashArc);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Tint(r, Color.Lerp(color, Color.white, 0.35f));
            AddBillboard(parent, OrbMaterial(lib.softGlow), color * 0.7f, size * 1.6f, 0f);
            return true;
        }

        /// <summary>平铺在地上的一片柔光（边缘渐隐，代替硬边的实心圆盘）。返回挂好的物体，没有贴图返回 null。</summary>
        public static Transform FlatGlow(Transform parent, Color color)
        {
            var lib = VfxLibrary.Load();
            if (lib == null || lib.softGlow == null) return null;
            Init();
            var go = new GameObject("Glow");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = SpriteQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = OrbMaterial(lib.softGlow);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Tint(r, color);
            return go.transform;
        }

        /// <summary>地裂：以落点为中心裂开一圈发光的裂纹，慢慢熄灭（叠加发光，黑的部分不显示）。</summary>
        public static bool GroundCrack(Vector3 center, float radius, Color color, float seconds = 0.9f)
        {
            var lib = VfxLibrary.Load();
            if (lib == null || lib.groundCrack == null) return false;
            Vector3 randomDir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Sprite(lib.groundCrack, center + Vector3.up * 0.04f, randomDir, Facing.Ground, color,
                   radius * 1.7f, radius * 2.1f, seconds, 0f);
            return true;
        }

        public static void Muzzle(Vector3 position, Vector3 direction, Color color, float size = 1.3f)
        {
            var lib = VfxLibrary.Load();
            Sprite(lib != null ? lib.muzzle : null, position + direction.normalized * size * 0.35f, direction,
                   Facing.Ground, color, size * 0.6f, size, 0.09f, 0f);
        }

        /// <param name="roll">贴图绕自身法线转的角度。</param>
        static void Sprite(Texture2D texture, Vector3 position, Vector3 direction, Facing facing, Color color,
                           float fromSize, float toSize, float seconds, float roll)
        {
            if (texture == null) return;
            Init();
            // 静态缓存会跨局保留（项目关了「进入播放模式时重载代码」），上一局的材质可能已被销毁，要重建
            if (!spritePools.TryGetValue(texture, out var pool) || !spriteMaterials.TryGetValue(texture, out var cached) || cached == null)
            {
                var material = new Material(vfxTemplate) { name = "VFX_" + texture.name };
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                material.mainTexture = texture;
                material.SetFloat("_Cull", 0f);
                pool = new EffectPool(() => CreateSpriteObject(material));
                spritePools[texture] = pool;
                spriteMaterials[texture] = material;
            }

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            Quaternion rotation;
            switch (facing)
            {
                case Facing.Ground:
                    // 平躺在地上，贴图的「上」朝攻击方向
                    rotation = Quaternion.LookRotation(Vector3.down, direction.normalized);
                    position.y = Mathf.Max(position.y, 0.03f);
                    break;
                case Facing.Upright:
                    Vector3 toCamera = CameraForward();
                    toCamera.y = 0f;
                    if (toCamera.sqrMagnitude < 0.0001f) toCamera = Vector3.forward;
                    rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
                    break;
                default:
                    var cam = CameraTransform();
                    rotation = cam != null ? cam.rotation : Quaternion.identity;
                    break;
            }

            TimedHide fx = pool.Get();
            fx.transform.SetPositionAndRotation(position, rotation * Quaternion.Euler(0f, 0f, roll));
            fx.GetComponent<ScaleOverLife>().Play(Vector3.one * fromSize, Vector3.one * toSize, seconds);
            fx.GetComponent<FadeOverLife>().Play(color, seconds);
            fx.Show(seconds);
        }

        static GameObject CreateSpriteObject(Material material)
        {
            var go = new GameObject(material.name);
            go.AddComponent<MeshFilter>().sharedMesh = SpriteQuad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.AddComponent<ScaleOverLife>();
            go.AddComponent<FadeOverLife>();
            return go;
        }

        /// <summary>立着的 1×1 方片（XY 平面），双面显示。</summary>
        static Mesh SpriteQuad
        {
            get
            {
                if (spriteQuad != null) return spriteQuad;
                spriteQuad = new Mesh { name = "VfxSpriteQuad" };
                spriteQuad.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                };
                spriteQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                spriteQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                spriteQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                spriteQuad.RecalculateBounds();
                return spriteQuad;
            }
        }

        static Transform CameraTransform()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            return cameraTransform;
        }

        static Vector3 CameraForward()
        {
            var cam = CameraTransform();
            return cam != null ? cam.forward : Vector3.forward;
        }
    }
}
