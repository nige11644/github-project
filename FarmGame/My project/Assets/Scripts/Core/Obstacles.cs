using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 场景里的实心障碍物（墓碑、树干、石头、陵墓、围栏……），用一串圆来近似它们的占地。
    /// 主角和敌人每帧移动后调用 Resolve 把自己推出障碍物，不用物理引擎，几百只骷髅也很便宜。
    /// 长条形的东西（围栏、棺材、长椅）沿长边摆一排小圆。
    /// </summary>
    public static class Obstacles
    {
        struct Circle
        {
            public Vector2 center;
            public float radius;
        }

        const float Cell = 6f;
        static readonly List<Circle> circles = new List<Circle>();
        static readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();

        public static int Count => circles.Count;

        public static void Clear()
        {
            circles.Clear();
            grid.Clear();
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public static void AddCircle(Vector3 center, float radius)
        {
            if (radius < 0.15f) return;
            int index = circles.Count;
            circles.Add(new Circle { center = new Vector2(center.x, center.z), radius = radius });
            // 登记时多算 2 米（最大的敌人半径），站在相邻格子里也能查到
            float reach = radius + 2f;
            int x0 = Mathf.FloorToInt((center.x - reach) / Cell), x1 = Mathf.FloorToInt((center.x + reach) / Cell);
            int z0 = Mathf.FloorToInt((center.z - reach) / Cell), z1 = Mathf.FloorToInt((center.z + reach) / Cell);
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                long key = Key(x, z);
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                list.Add(index);
            }
        }

        /// <summary>
        /// 按一个模型的占地（本地包围盒，已含缩放）登记障碍：短边做圆的直径，沿长边排一串。
        /// shrink &lt; 1 让碰撞比模型略小一点，走起来不卡手。
        /// </summary>
        public static void AddFootprint(Vector3 position, Quaternion rotation, Bounds localBounds, float shrink = 0.8f)
        {
            float ex = localBounds.extents.x, ez = localBounds.extents.z;
            Vector3 center = position + rotation * new Vector3(localBounds.center.x, 0f, localBounds.center.z);
            Vector3 longAxis = rotation * (ex >= ez ? Vector3.right : Vector3.forward);
            longAxis.y = 0f;
            longAxis = longAxis.sqrMagnitude > 0.0001f ? longAxis.normalized : Vector3.right;
            float half = Mathf.Max(ex, ez), radius = Mathf.Min(ex, ez) * shrink;
            if (radius < 0.15f) return;
            float along = Mathf.Max(0f, half * shrink - radius);
            int extra = Mathf.CeilToInt(along / Mathf.Max(0.3f, radius * 1.2f));
            if (extra <= 0) { AddCircle(center, radius); return; }
            for (int i = -extra; i <= extra; i++)
                AddCircle(center + longAxis * (along * i / extra), radius);
        }

        /// <summary>把半径为 radius 的圆从所有障碍里推出来。返回是否被推动过。</summary>
        public static bool Resolve(ref Vector3 position, float radius)
        {
            if (circles.Count == 0) return false;
            int cx = Mathf.FloorToInt(position.x / Cell), cz = Mathf.FloorToInt(position.z / Cell);
            if (!grid.TryGetValue(Key(cx, cz), out var list)) return false;
            bool moved = false;
            Vector2 p = new Vector2(position.x, position.z);
            foreach (int index in list)
            {
                Circle c = circles[index];
                Vector2 d = p - c.center;
                float min = c.radius + radius;
                float sqr = d.sqrMagnitude;
                if (sqr >= min * min) continue;
                float dist = Mathf.Sqrt(sqr);
                Vector2 dir = dist > 0.0001f ? d / dist : Vector2.right;
                p = c.center + dir * min;
                moved = true;
            }
            if (moved)
            {
                position.x = p.x;
                position.z = p.y;
            }
            return moved;
        }

        /// <summary>这个点是否在某个障碍物里面（刷怪、掉落物找空地用）。</summary>
        public static bool IsBlocked(Vector3 position, float radius)
        {
            Vector3 p = position;
            return Resolve(ref p, radius);
        }
    }
}
