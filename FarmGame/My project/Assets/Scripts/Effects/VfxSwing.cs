using UnityEngine;
using UnityEngine.Rendering;

namespace CuteSurvivors
{
    /// <summary>
    /// 3D 挥砍轨迹（3D 动作游戏常用的「武器拖尾」做法）：
    /// 刀光不是一张贴在地上的图，而是一条在空中沿挥砍路径「扫」出来的光带——
    /// 带倾斜角度、刀头最亮、尾巴渐隐，0.1 秒扫完，随后尾巴追上刀头并收掉。
    /// 连续挥砍时左右交替倾斜，像连招。
    /// </summary>
    public static partial class Vfx
    {
        static EffectPool swings;
        static bool nextSwingLeft;

        /// <param name="sweep">扫过的角度，普通挥砍约 150°，旋风斩 360°。</param>
        /// <param name="tilt">光带平面的倾斜角，正负决定从哪边斜劈下来；传 null 时左右交替。</param>
        /// <param name="counterClockwise">从上往下看是否逆时针扫；传 null 时跟着倾斜方向走。</param>
        public static void Swing(Vector3 position, Vector3 direction, float radius, Color color,
                                 float sweep = 150f, float? tilt = null, float swingTime = 0.1f,
                                 bool? counterClockwise = null)
        {
            Init();
            if (swings == null) swings = new EffectPool(CreateSwingObject);
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;

            float t = tilt ?? (nextSwingLeft ? -22f : 22f);
            nextSwingLeft = !nextSwingLeft;

            TimedHide fx = swings.Get();
            fx.transform.position = position;
            fx.transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, t);
            var trail = fx.GetComponent<SwingTrail>();
            trail.Play(radius, sweep, color, swingTime, counterClockwise ?? (t < 0f));
            fx.Show(trail.TotalTime);
        }

        static GameObject CreateSwingObject()
        {
            var go = new GameObject("VFX_Swing");
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = solidMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.AddComponent<SwingTrail>();
            return go;
        }
    }

    /// <summary>每帧重建挥砍光带的网格。</summary>
    public class SwingTrail : MonoBehaviour
    {
        const int Segments = 28;
        const float FadeTime = 0.14f;

        Mesh mesh;
        readonly Vector3[] vertices = new Vector3[(Segments + 1) * 3];
        readonly Color[] colors = new Color[(Segments + 1) * 3];
        float radius, sweep, swingTime, start;
        bool reverse;
        Color color;

        public float TotalTime => swingTime + FadeTime;

        void Awake() => EnsureMesh();

        void EnsureMesh()
        {
            if (mesh != null) return;
            mesh = new Mesh { name = "SwingTrail" };
            mesh.MarkDynamic();
            var triangles = new int[Segments * 12];
            int k = 0;
            for (int i = 0; i < Segments; i++)
            {
                int v = i * 3;
                // 内→中、中→外 两条带
                triangles[k++] = v; triangles[k++] = v + 1; triangles[k++] = v + 4;
                triangles[k++] = v; triangles[k++] = v + 4; triangles[k++] = v + 3;
                triangles[k++] = v + 1; triangles[k++] = v + 2; triangles[k++] = v + 5;
                triangles[k++] = v + 1; triangles[k++] = v + 5; triangles[k++] = v + 4;
            }
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        public void Play(float r, float sweepDegrees, Color c, float seconds, bool fromRight)
        {
            EnsureMesh();
            radius = r;
            sweep = sweepDegrees;
            swingTime = Mathf.Max(0.04f, seconds);
            color = c;
            reverse = fromRight;
            start = Time.time;
            Rebuild();
        }

        void LateUpdate() => Rebuild();

        void Rebuild()
        {
            float age = Time.time - start;
            // 刀头：先快后慢地扫过去
            float p = Mathf.Clamp01(age / swingTime);
            // 整圈旋转时匀速，和身体转速一致；普通挥砍先快后慢更有力
            float head = sweep >= 359f ? p : 1f - (1f - p) * (1f - p) * (1f - p);
            // 尾巴：挥动中拖在刀头后面约 70% 的角度；挥完后在 FadeTime 内追上刀头
            float trailLength = 0.7f;
            float fade = Mathf.Clamp01((age - swingTime) / FadeTime);
            float tail = Mathf.Max(0f, head - trailLength * (1f - fade));
            float alphaMul = 1f - fade * fade;

            float inner = radius * 0.62f, mid = radius * 0.9f;
            Color bright = Color.Lerp(color, Color.white, 0.65f);
            for (int i = 0; i <= Segments; i++)
            {
                float u = (float)i / Segments;                 // 0 = 尾，1 = 头
                float along = Mathf.Lerp(tail, head, u);
                float angle = (-sweep * 0.5f + sweep * along) * (reverse ? -1f : 1f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float a = Mathf.Pow(u, 1.4f) * alphaMul;

                int v = i * 3;
                vertices[v] = dir * inner;
                vertices[v + 1] = dir * mid;
                vertices[v + 2] = dir * radius;
                colors[v] = new Color(color.r, color.g, color.b, 0f);
                colors[v + 1] = new Color(color.r, color.g, color.b, a * 0.55f);
                colors[v + 2] = new Color(bright.r, bright.g, bright.b, a);
            }
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.RecalculateBounds();
        }
    }
}
