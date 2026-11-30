using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 计算「画面边缘外」对应的地面位置。斜俯视镜头下画面上边对应的地面更远、下边更近，
    /// 所以用镜头射线打到地面来算，而不是用固定半径。
    /// </summary>
    public static class ScreenEdges
    {
        public enum Side { Top, Bottom, Left, Right }

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        /// <summary>画面某条边外侧的一个点。t 是沿这条边的位置（0–1）。</summary>
        public static bool PointOnEdge(Side side, float t, float margin, out Vector3 point)
        {
            float lo = -margin;
            float hi = 1f + margin;
            float along = Mathf.Lerp(lo, hi, t);
            Vector2 viewport;
            switch (side)
            {
                case Side.Top: viewport = new Vector2(along, hi); break;
                case Side.Bottom: viewport = new Vector2(along, lo); break;
                case Side.Left: viewport = new Vector2(lo, along); break;
                default: viewport = new Vector2(hi, along); break;
            }
            return ViewportToGround(viewport, out point);
        }

        /// <summary>画面四周随机一个点，按边长比例挑边，分布更均匀。</summary>
        public static bool RandomOffscreenPoint(float margin, out Vector3 point)
        {
            Camera cam = Camera.main;
            point = Vector3.zero;
            if (cam == null) return false;

            for (int attempt = 0; attempt < 4; attempt++)
            {
                float width = cam.aspect;
                float pick = Random.Range(0f, 2f * width + 2f);
                Side side = pick < width ? Side.Top
                          : pick < 2f * width ? Side.Bottom
                          : pick < 2f * width + 1f ? Side.Left
                          : Side.Right;
                if (PointOnEdge(side, Random.value, margin, out point)) return true;
            }
            return false;
        }

        /// <summary>以 center 为圆心、完全在画面外的最小圆半径（用画面四个角算）。</summary>
        public static float OffscreenRadius(Vector3 center, float margin, float fallback = 25f)
        {
            float lo = -margin;
            float hi = 1f + margin;
            Vector2[] corners = { new Vector2(lo, lo), new Vector2(hi, lo), new Vector2(lo, hi), new Vector2(hi, hi) };
            float max = 0f;
            foreach (var c in corners)
            {
                if (!ViewportToGround(c, out Vector3 p)) return fallback;
                Vector3 d = p - center;
                d.y = 0f;
                max = Mathf.Max(max, d.magnitude);
            }
            return max > 0f ? max : fallback;
        }

        static bool ViewportToGround(Vector2 viewport, out Vector3 point)
        {
            point = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            if (!Ground.Raycast(ray, out float distance)) return false;
            point = ray.GetPoint(distance);
            return true;
        }
    }
}
