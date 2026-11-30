using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 空间网格：把地面切成小格，记录每格里有哪些敌人。
    /// 「找附近的敌人」只查周围几格，不用遍历全部，也不用物理碰撞。
    /// 每帧由 EnemyManager 重建一次。
    /// </summary>
    public class SpatialGrid
    {
        readonly float cellSize;
        readonly Dictionary<long, List<Enemy>> cells = new Dictionary<long, List<Enemy>>();
        readonly Stack<List<Enemy>> spareLists = new Stack<List<Enemy>>();

        public SpatialGrid(float cellSize)
        {
            this.cellSize = cellSize;
        }

        public void Clear()
        {
            foreach (var list in cells.Values)
            {
                list.Clear();
                spareLists.Push(list);
            }
            cells.Clear();
        }

        public void Add(Enemy enemy)
        {
            Vector3 p = enemy.transform.position;
            long key = Key(Cell(p.x), Cell(p.z));
            if (!cells.TryGetValue(key, out var list))
            {
                list = spareLists.Count > 0 ? spareLists.Pop() : new List<Enemy>();
                cells[key] = list;
            }
            list.Add(enemy);
        }

        /// <summary>
        /// 找出与圆（center, radius）相交的活着的敌人，只看水平面距离。结果写进 results（会先清空）。
        /// </summary>
        public void Query(Vector3 center, float radius, List<Enemy> results)
        {
            results.Clear();
            int x0 = Cell(center.x - radius - 1f);
            int x1 = Cell(center.x + radius + 1f);
            int z0 = Cell(center.z - radius - 1f);
            int z1 = Cell(center.z + radius + 1f);

            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    if (!cells.TryGetValue(Key(x, z), out var list)) continue;
                    foreach (var enemy in list)
                    {
                        if (!enemy.IsAlive) continue;
                        Vector3 d = enemy.transform.position - center;
                        float r = radius + enemy.Radius;
                        if (d.x * d.x + d.z * d.z <= r * r) results.Add(enemy);
                    }
                }
            }
        }

        int Cell(float v) => Mathf.FloorToInt(v / cellSize);

        static long Key(int x, int z) => ((long)x << 32) | (uint)z;
    }
}
