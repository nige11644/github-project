using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 回旋镖模型（KayKit 没有回旋镖，这里用代码生成一个弯弯的扁镖）。
    /// 扔出去的回旋镖和游侠手里拿的是同一个模型。
    /// 网格平放在 XZ 平面、厚度沿 Y，中心在原点（扔出去时绕 Y 轴转）。
    /// </summary>
    public static class BoomerangModel
    {
        public static readonly Color Wood = new Color(1f, 0.7f, 0.3f);
        const float Span = 0.9f; // 两个尖之间的距离（网格单位）

        static Mesh mesh;

        public static Mesh Mesh
        {
            get
            {
                if (mesh == null) mesh = Build();
                return mesh;
            }
        }

        /// <summary>造一个回旋镖物体（带颜色材质，不投影子）。</summary>
        public static GameObject Create(Transform parent, Color color, string name = "Boomerang")
        {
            var go = Prims.Create(PrimitiveType.Cube, color, Vector3.one, parent, name, false);
            go.GetComponent<MeshFilter>().sharedMesh = Mesh;
            return go;
        }

        /// <summary>游侠：右手握一个回旋镖。模型刚生成、还没缩放时调用。</summary>
        public static void EquipHero(GameObject model, string heroId)
        {
            if (model == null || heroId != "ranger") return;

            // 旧版设置会给游侠挂一把弓，这里直接拿掉（不用重跑设置菜单也生效）
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t != model.transform && t.name.ToLowerInvariant().StartsWith("bow"))  // 注意不能用 Contains：骨骼 elbow 里也有 bow
                {
                    t.gameObject.SetActive(false);
                    Object.Destroy(t.gameObject);
                }

            Transform slot = FindDeep(model.transform, "handslot.r");
            if (slot == null || slot.Find("Boomerang") != null) return;

            // 按角色身高定大小：两尖之间约为身高的 0.28
            float height = 1.8f;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                height = Mathf.Max(0.1f, b.size.y);
            }
            float worldScale = height * 0.28f / Span;

            // 先让动画摆出待机姿势（刚生成时是 T 字姿势，手的朝向和待机时完全不同）
            var animator = model.GetComponentInChildren<Animator>();
            var library = ModelLibrary.Load();
            if (animator != null && library != null && library.HeroController(heroId) != null)
                animator.runtimeAnimatorController = library.HeroController(heroId);
            if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            // 按角色自己的朝向摆（手骨的坐标轴不好猜，直接用模型的上/前/右来定）：
            // 握住一只臂的末端，镖身朝上、稍微朝前竖着，平面对着左右
            Transform body = model.transform;
            Vector3 along = (body.up * 0.85f + body.forward * 0.5f).normalized;   // 网格 +X（两尖连线）
            Vector3 flat = body.right;                                           // 网格 +Y（厚度方向）
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, flat), flat);

            var go = Create(null, Wood);
            go.transform.rotation = rotation;
            go.transform.localScale = Vector3.one * worldScale;
            Vector3 grip = new Vector3(-Span * 0.42f, 0f, -0.2f);               // 靠近一个尖的地方当握把
            go.transform.position = slot.position - rotation * (grip * worldScale);
            go.transform.SetParent(slot, true);
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>沿一条弯曲的中线挤出：中间宽、两头收成圆尖，上下两面 + 两条侧边 + 两个尖头。</summary>
        static Mesh Build()
        {
            const int n = 24;
            const float thickness = 0.045f;
            Vector3 tipA = new Vector3(-Span * 0.5f, 0f, -0.16f);
            Vector3 control = new Vector3(0f, 0f, 0.42f);
            Vector3 tipB = new Vector3(Span * 0.5f, 0f, -0.16f);

            var center = new Vector3[n];
            var side = new Vector3[n];
            var width = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float u = 1f - t;
                center[i] = u * u * tipA + 2f * u * t * control + t * t * tipB - new Vector3(0f, 0f, 0.08f);
                Vector3 tangent = (2f * u * (control - tipA) + 2f * t * (tipB - control)).normalized;
                side[i] = new Vector3(-tangent.z, 0f, tangent.x);
                float k = Mathf.Abs(t * 2f - 1f);                 // 0 在拐角，1 在尖上
                width[i] = 0.15f * Mathf.Sqrt(Mathf.Max(0.04f, 1f - k * k * k * k)); // 两头收圆
            }

            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            // 每条面带都做正反两份（各用各的顶点），不管绕序对不对两面都看得见、法线也正确
            void Strip(System.Func<int, Vector3> a, System.Func<int, Vector3> b, bool unused)
            {
                for (int copy = 0; copy < 2; copy++)
                {
                    int start = verts.Count;
                    for (int i = 0; i < n; i++) { verts.Add(a(i)); verts.Add(b(i)); }
                    for (int i = 0; i < n - 1; i++)
                    {
                        int p = start + i * 2, q = p + 2;
                        if (copy == 0) tris.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                        else tris.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q });
                    }
                }
            }

            Vector3 Up(float h) => new Vector3(0f, h, 0f);
            float half = thickness * 0.5f;
            // 上面中间稍微鼓起一点，有木头削出来的感觉
            Strip(i => center[i] + side[i] * width[i] * 0.5f + Up(half), i => center[i] - side[i] * width[i] * 0.5f + Up(half), false);
            Strip(i => center[i] + side[i] * width[i] * 0.5f - Up(half), i => center[i] - side[i] * width[i] * 0.5f - Up(half), true);
            Strip(i => center[i] + side[i] * width[i] * 0.5f + Up(half), i => center[i] + side[i] * width[i] * 0.5f - Up(half), true);
            Strip(i => center[i] - side[i] * width[i] * 0.5f + Up(half), i => center[i] - side[i] * width[i] * 0.5f - Up(half), false);

            // 两个尖头的封口
            foreach (int i in new[] { 0, n - 1 })
            {
                for (int copy = 0; copy < 2; copy++)
                {
                    int s = verts.Count;
                    verts.Add(center[i] + side[i] * width[i] * 0.5f + Up(half));
                    verts.Add(center[i] - side[i] * width[i] * 0.5f + Up(half));
                    verts.Add(center[i] - side[i] * width[i] * 0.5f - Up(half));
                    verts.Add(center[i] + side[i] * width[i] * 0.5f - Up(half));
                    if (copy == 0) tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                    else tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            }

            var m = new Mesh { name = "Boomerang" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
