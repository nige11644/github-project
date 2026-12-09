using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 卡通风格的界面小工具，配合 KayKit 圆润低多边形的模型：
    /// 粗深色描边的圆角面板、带高光和暗面的"糖果"按钮、描边文字、圆形图标、转圈冷却。
    /// 贴图全部用代码生成，不需要额外美术资源。
    /// 所有界面按 1080 高的虚拟分辨率来排版，换分辨率时整体等比缩放。
    /// </summary>
    public static class UiKit
    {
        // ------------------------------------------------------------------
        // 配色：暗紫夜色 + 暖色糖果高光，和墓地主题、卡通模型一致
        // ------------------------------------------------------------------
        public static readonly Color Ink = new Color(0.07f, 0.05f, 0.08f);          // 描边/阴影（近黑）
        public static readonly Color Plum = new Color(0.2f, 0.18f, 0.24f);          // 深色石板面板
        public static readonly Color PlumLight = new Color(0.31f, 0.28f, 0.35f);
        public static readonly Color Stone = new Color(0.38f, 0.35f, 0.42f);        // 普通按钮（墓碑石）
        public static readonly Color Parchment = new Color(0.88f, 0.81f, 0.66f);     // 发黄的旧羊皮纸/骨色
        public static readonly Color Brown = new Color(0.24f, 0.16f, 0.12f);         // 纸上的文字
        public static readonly Color Gold = new Color(1f, 0.74f, 0.28f);             // 烛光金
        public static readonly Color Pumpkin = new Color(1f, 0.5f, 0.1f);            // 南瓜橙（主色调）
        public static readonly Color Hp = new Color(0.86f, 0.14f, 0.18f);            // 血红
        public static readonly Color Xp = new Color(0.48f, 1f, 0.62f);               // 幽灵绿
        public static readonly Color Soul = new Color(0.44f, 0.94f, 1f);
        public static readonly Color Curse = new Color(0.72f, 0.45f, 1f);
        public static readonly Color Green = new Color(0.36f, 0.78f, 0.45f);         // 鬼火绿按钮

        // ------------------------------------------------------------------
        // 缩放：虚拟分辨率高 1080
        // ------------------------------------------------------------------
        public static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.5f, 3f);
        public static float W => Screen.width / Scale;
        public static float H => Screen.height / Scale;
        public static Matrix4x4 BaseMatrix => Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));

        /// <summary>每个 OnGUI 开头调用：设置缩放矩阵。</summary>
        public static void Begin() => GUI.matrix = BaseMatrix;

        /// <summary>以某点为中心缩放接下来画的东西（弹出、悬停放大用），用完调用 EndPop。</summary>
        public static void BeginPop(Vector2 pivot, float scale)
        {
            GUI.matrix = BaseMatrix * Matrix4x4.TRS(pivot, Quaternion.identity, Vector3.one) *
                         Matrix4x4.Scale(new Vector3(scale, scale, 1f)) *
                         Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        }

        public static void EndPop() => GUI.matrix = BaseMatrix;

        public static bool Repaint => Event.current.type == EventType.Repaint;

        // ------------------------------------------------------------------
        // 字体：放一个字体文件到 Resources/UiFont（.ttf/.otf）就会用它；
        // 没有就用 Unity 默认字体（系统会自动补中文字形）。
        // 注意：不要用 Font.CreateDynamicFontFromOSFont，编辑器里会报
        // "Include Font Data" 错误，文字全变成方块。
        // ------------------------------------------------------------------
        static Font font;
        static bool fontTried;

        public static Font Font
        {
            get
            {
                if (fontTried) return font;
                fontTried = true;
                font = Resources.Load<Font>("UiFont");
                return font;
            }
        }

        public static GUIStyle Style(int size, TextAnchor anchor, Color color, bool bold = true, bool wrap = false)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = anchor,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                richText = true,
                wordWrap = wrap,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            if (Font != null) style.font = Font;
            SetColor(style, color);
            return style;
        }

        /// <summary>
        /// 所有状态用同一个颜色：IMGUI 的文字在鼠标悬停时会切到 hover 状态的颜色，
        /// 不统一的话鼠标移上去字会变色。
        /// </summary>
        public static void SetColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.onNormal.textColor = color;
            style.onHover.textColor = color;
            style.onActive.textColor = color;
            style.onFocused.textColor = color;
        }

        // ------------------------------------------------------------------
        // 程序生成的贴图
        // ------------------------------------------------------------------
        const int Tex = 128;       // 圆角面板贴图大小（高分辨率，边缘更细腻）
        const int Slice = 44;      // 九宫格的边
        static Texture2D panelTex, flatTex, shadowTex, circleTex, ringTex, glowTex, vignetteTex;
        static Material glMaterial;

        static Texture2D NewTexture(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        /// <summary>圆角矩形到边缘的有向距离（里面为负）。</summary>
        static float RoundRectDistance(float x, float y, float size, float radius)
        {
            float half = size * 0.5f;
            float qx = Mathf.Abs(x - half) - (half - radius);
            float qy = Mathf.Abs(y - half) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        /// <summary>
        /// 糖果面板：外圈粗描边（不受染色影响，始终是深色），里面上亮下暗，顶部一道高光。
        /// bevel=false 时是纯色填充（进度条的槽、平的底板用）。
        /// </summary>
        static Texture2D MakePanel(bool bevel)
        {
            var tex = NewTexture(Tex);
            var px = new Color[Tex * Tex];
            const float radius = 36f, outline = 8f;
            for (int y = 0; y < Tex; y++)
            for (int x = 0; x < Tex; x++)
            {
                float d = RoundRectDistance(x + 0.5f, y + 0.5f, Tex, radius);
                float alpha = Mathf.Clamp01(0.5f - d);
                Color c;
                if (d > -outline)
                {
                    c = Ink;
                }
                else
                {
                    float v = (y + 0.5f) / Tex; // 0 底 1 顶（贴图 y 向上）
                    float shade = bevel ? Mathf.Lerp(0.66f, 0.9f, Mathf.SmoothStep(0.15f, 0.65f, v)) : 1f;
                    // 石头的斑点质感
                    if (bevel) shade *= 0.9f + 0.1f * Hash(x / 2, y / 2);
                    // 顶部内侧一道高光
                    if (bevel && d > -outline - 5f && v > 0.55f) shade = 1f;
                    // 离边一点的地方刻一圈细线（哥特式的双线边框）
                    if (bevel && d < -outline - 9f && d > -outline - 12f) shade = Mathf.Min(1f, shade + 0.2f);
                    if (bevel && d <= -outline - 12f && d > -outline - 14f) shade *= 0.7f;
                    c = new Color(shade, shade, shade, 1f);
                    // 描边和填充之间做一点抗锯齿过渡
                    c = Color.Lerp(c, Ink, Mathf.Clamp01(d + outline + 0.5f));
                }
                c.a = alpha;
                px[y * Tex + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D MakeShadow()
        {
            var tex = NewTexture(Tex);
            var px = new Color[Tex * Tex];
            for (int y = 0; y < Tex; y++)
            for (int x = 0; x < Tex; x++)
            {
                float d = RoundRectDistance(x + 0.5f, y + 0.5f, Tex, 44f);
                float a = 1f - Mathf.SmoothStep(-16f, 12f, d);
                px[y * Tex + x] = new Color(0f, 0f, 0f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D MakeCircle(bool ringOnly)
        {
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color[size * size];
            const float r = size * 0.5f - 1f, outline = 7f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float alpha = Mathf.Clamp01(0.5f - d);
                Color c;
                if (ringOnly)
                {
                    // 只要一圈描边（叠在图标外面）
                    float inner = Mathf.Clamp01(d + outline + 0.5f);
                    c = Ink;
                    alpha *= inner;
                }
                else if (d > -outline)
                {
                    c = Ink;
                }
                else
                {
                    float v = (y + 0.5f) / size;
                    float shade = Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0.15f, 0.7f, v));
                    // 左上角一块圆形高光
                    float hx = dx + size * 0.18f, hy = dy - size * 0.2f;
                    if (hx * hx + hy * hy < size * size * 0.012f) shade = 1.0f;
                    c = new Color(shade, shade, shade, 1f);
                    c = Color.Lerp(c, Ink, Mathf.Clamp01(d + outline + 0.5f));
                }
                c.a = alpha;
                px[y * size + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D MakeGlow()
        {
            const int size = 64;
            var tex = NewTexture(size);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D MakeVignette()
        {
            const int size = 64;
            var tex = NewTexture(size);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, d));
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        // ---------------- 万圣节小装饰：南瓜灯、蝙蝠、蜘蛛网 ----------------
        static Texture2D pumpkinTex, batTex, webTex;

        static Texture2D MakePumpkin()
        {
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color[size * size];
            var orange = new Color(1f, 0.5f, 0.1f);
            var stem = new Color(0.35f, 0.45f, 0.18f);
            var flame = new Color(1f, 0.88f, 0.35f);
            for (int row = 0; row < size; row++)
            for (int x = 0; x < size; x++)
            {
                float y = size - 1 - row; // 用「y 向下」的坐标画，写回时翻转
                float fx = x + 0.5f, fy = y + 0.5f;
                Color c = Color.clear;

                // 南瓜柄
                if (Mathf.Abs(fx - 66f - (fy - 14f) * -0.3f) < 6f && fy > 6f && fy < 26f)
                    c = fy < 9f || Mathf.Abs(fx - 66f - (fy - 14f) * -0.3f) > 4.5f ? Ink : stem;

                // 南瓜身：五瓣
                float u = (fx - 64f) / 58f, v = (fy - 72f) / 46f;
                float d = u * u + v * v;
                if (d < 1f)
                {
                    float rib = Mathf.Abs(Mathf.Cos(u * Mathf.PI * 2.5f));
                    float shade = (0.62f + 0.38f * Mathf.Pow(rib, 0.6f)) * Mathf.Lerp(1.05f, 0.7f, (v + 1f) * 0.5f);
                    c = orange * Mathf.Clamp01(shade);
                    c.a = 1f;
                    if (d > 0.86f) c = Ink;                            // 描边
                    // 雕出来的脸
                    bool eye = false;
                    foreach (float ex in new[] { 42f, 86f })
                        if (fy > 52f && fy < 70f && Mathf.Abs(fx - ex) <= (fy - 52f) / 18f * 12f) eye = true;
                    bool nose = fy > 74f && fy < 82f && Mathf.Abs(fx - 64f) <= (fy - 74f) / 8f * 5f;
                    float mx = (fx - 64f) / 36f;
                    float mouthTop = 84f + 10f * (1f - mx * mx);
                    bool mouth = Mathf.Abs(mx) < 1f && fy > mouthTop - 4f && fy < mouthTop + 7f;
                    if (mouth && ((fx > 50f && fx < 57f && fy < mouthTop + 1f) || (fx > 71f && fx < 78f && fy > mouthTop + 2f)))
                        mouth = false; // 牙
                    if (d < 0.86f && (eye || nose || mouth)) c = flame;
                }
                c.a = c.a > 0f ? Mathf.Clamp01(c.a) : 0f;
                px[row * size + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D MakeBat()
        {
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color[w * h];
            var body = new Color(0.08f, 0.05f, 0.1f);
            for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
            {
                float y = h - 1 - row + 0.5f, fx = x + 0.5f;
                float dx = Mathf.Abs(fx - 32f);
                bool inside = false;
                if ((dx * dx) / 25f + (y - 17f) * (y - 17f) / 64f < 1f) inside = true;              // 身体
                if (dx < 5f && y > 5f && y < 11f && dx > 1.5f && dx < 1.5f + (y - 5f) * 0.6f) inside = true; // 耳朵
                if (dx >= 4f && dx < 31f)
                {
                    float t = (dx - 4f) / 27f;
                    float top = 14f - 9f * Mathf.Sin(t * Mathf.PI * 0.9f);
                    float bottom = 20f - 3f * t - 4f * Mathf.Abs(Mathf.Sin(dx / 27f * Mathf.PI * 3f));
                    if (y > top && y < bottom) inside = true;
                }
                px[row * w + x] = inside ? body : Color.clear;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>左上角的蜘蛛网（画别的角时翻转贴图坐标）。</summary>
        static Texture2D MakeWeb()
        {
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color[size * size];
            const int spokes = 6;
            float[] rings = { 18f, 36f, 56f, 78f, 102f };
            for (int row = 0; row < size; row++)
            for (int x = 0; x < size; x++)
            {
                float y = size - 1 - row + 0.5f, fx = x + 0.5f; // 角在 (0,0)，y 向下
                float r = Mathf.Sqrt(fx * fx + y * y);
                float a = Mathf.Atan2(y, fx);                   // 0 ~ 90°
                float step = Mathf.PI * 0.5f / (spokes - 1);
                float k = a / step;
                float nearest = Mathf.Round(k) * step;
                float line = Mathf.Abs(a - nearest) * r;         // 到最近一根放射线的距离
                float alpha = Mathf.Clamp01(1.2f - line);
                // 一圈圈往下垂的横线
                float frac = k - Mathf.Floor(k);
                foreach (float ring in rings)
                {
                    float sag = ring * (1f + 0.12f * Mathf.Sin(frac * Mathf.PI));
                    alpha = Mathf.Max(alpha, Mathf.Clamp01(1.2f - Mathf.Abs(r - sag)));
                }
                alpha *= Mathf.Clamp01(1.15f - r / 120f);
                px[row * size + x] = new Color(1f, 1f, 1f, alpha * 0.75f);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static void EnsureTextures()
        {
            if (pumpkinTex == null) { pumpkinTex = MakePumpkin(); batTex = MakeBat(); webTex = MakeWeb(); }
            if (panelTex != null) return;
            panelTex = MakePanel(true);
            flatTex = MakePanel(false);
            shadowTex = MakeShadow();
            circleTex = MakeCircle(false);
            ringTex = MakeCircle(true);
            glowTex = MakeGlow();
            vignetteTex = MakeVignette();
        }

        // ------------------------------------------------------------------
        // 基础绘制
        // ------------------------------------------------------------------

        /// <summary>九宫格绘制：四角不拉伸，corner 是屏幕上角的大小。</summary>
        static void NineSlice(Rect r, Texture2D tex, float corner, Color tint)
        {
            if (!Repaint || r.width <= 0f || r.height <= 0f) return;
            corner = Mathf.Min(corner, r.width * 0.5f, r.height * 0.5f);
            float s = (float)Slice / Tex;
            float[] xs = { r.x, r.x + corner, r.xMax - corner, r.xMax };
            float[] ys = { r.y, r.y + corner, r.yMax - corner, r.yMax };
            float[] us = { 0f, s, 1f - s, 1f };
            float[] vs = { 1f, 1f - s, s, 0f }; // 屏幕 y 向下，贴图 v 向上
            Color old = GUI.color;
            GUI.color = tint * old;
            for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
            {
                // 相邻小块互相压住一点，缩放后不会露出细缝（缝里会透出后面的光，看起来像多余的线）
                float ox = ix < 2 ? 1f : 0f, oy = iy < 2 ? 1f : 0f;
                var dst = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix] + ox, ys[iy + 1] - ys[iy] + oy);
                if (dst.width <= 0f || dst.height <= 0f) continue;
                var uv = new Rect(us[ix], vs[iy + 1], us[ix + 1] - us[ix], vs[iy] - vs[iy + 1]);
                GUI.DrawTextureWithTexCoords(dst, tex, uv, true);
            }
            GUI.color = old;
        }

        public static void Fill(Rect r, Color color)
        {
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = color * old;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>
        /// 立体圆角面板：底下一层深色的"侧面"（像一块有厚度的积木），上面是带高光的正面，再加一圈落地阴影。
        /// shadow=false 时是平贴在别的面板上的小块，没有厚度。depth 小于 0 时按大小自动决定厚度。
        /// </summary>
        public static void Panel(Rect r, Color color, float corner = 16f, bool shadow = true, float depth = -1f)
        {
            EnsureTextures();
            if (depth < 0f) depth = shadow ? Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.07f, 4f, 10f) : 0f;
            if (shadow)
                NineSlice(new Rect(r.x - 6, r.y + depth + 2, r.width + 12, r.height + 10), shadowTex, corner + 8f,
                          new Color(0, 0, 0, 0.5f));
            if (depth > 0f)
            {
                Color side = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.55f, color.a);
                NineSlice(new Rect(r.x, r.y + depth, r.width, r.height), flatTex, corner, side);
            }
            NineSlice(r, panelTex, corner, color);
            // 大面板四角钉上铁铆钉
            if (shadow && r.width >= 220f && r.height >= 120f)
            {
                float inset = Mathf.Max(10f, corner * 0.55f);
                var rivet = new Color(0.55f, 0.5f, 0.52f);
                foreach (var p in new[] { new Vector2(r.x + inset, r.y + inset), new Vector2(r.xMax - inset, r.y + inset),
                                          new Vector2(r.x + inset, r.yMax - inset), new Vector2(r.xMax - inset, r.yMax - inset) })
                    Circle(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), rivet, false);
            }
        }

        /// <summary>嵌进面板里的凹槽（卡片里的羊皮纸）：上沿一道内阴影，看起来是往里凹的。</summary>
        public static void Inset(Rect r, Color color, float corner = 16f)
        {
            EnsureTextures();
            NineSlice(r, panelTex, corner, color);
            Flat(new Rect(r.x + 5, r.y + 4, r.width - 10, 7), new Color(0f, 0f, 0f, 0.16f), 3.5f);
        }

        /// <summary>平的圆角块（进度条槽、内凹的区域）。</summary>
        public static void Flat(Rect r, Color color, float corner = 12f)
        {
            EnsureTextures();
            NineSlice(r, flatTex, corner, color);
        }

        public static void Shadow(Rect r, float corner, float alpha)
        {
            EnsureTextures();
            NineSlice(r, shadowTex, corner, new Color(0, 0, 0, alpha));
        }

        /// <summary>带描边和高光的圆形（图标底座、头像）。</summary>
        public static void Circle(Rect r, Color color, bool shadow = true)
        {
            EnsureTextures();
            if (!Repaint) return;
            Color old = GUI.color;
            if (shadow)
            {
                // 落地阴影 + 深色厚度，让圆像一枚有厚度的硬币
                float d = Mathf.Clamp(r.height * 0.07f, 2f, 8f);
                GUI.color = new Color(0, 0, 0, 0.4f * old.a);
                GUI.DrawTexture(new Rect(r.x + 1, r.y + d + 3, r.width, r.height), circleTex);
                GUI.color = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.55f, color.a * old.a);
                GUI.DrawTexture(new Rect(r.x, r.y + d, r.width, r.height), circleTex);
            }
            GUI.color = color * old;
            GUI.DrawTexture(r, circleTex);
            GUI.color = old;
        }

        public static void Ring(Rect r, float alpha = 1f)
        {
            EnsureTextures();
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha * old.a);
            GUI.DrawTexture(r, ringTex);
            GUI.color = old;
        }

        public static void Glow(Rect r, Color color)
        {
            EnsureTextures();
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = color * old;
            GUI.DrawTexture(r, glowTex);
            GUI.color = old;
        }

        public static void Vignette(Color color)
        {
            EnsureTextures();
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = color * old;
            GUI.DrawTexture(new Rect(0, 0, W, H), vignetteTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>南瓜灯图标；glow &gt; 0 时后面有一圈烛光。</summary>
        public static void PumpkinIcon(Rect r, float glow = 0f)
        {
            EnsureTextures();
            if (glow > 0f && Repaint)
                Glow(new Rect(r.x - r.width * 0.45f, r.y - r.height * 0.35f, r.width * 1.9f, r.height * 1.9f),
                     new Color(1f, 0.55f, 0.15f, 0.55f * glow));
            // 优先用 KayKit 的南瓜灯模型（3D 图标）
            if (IconStudio.Draw(new Rect(r.x - r.width * 0.1f, r.y - r.height * 0.12f, r.width * 1.2f, r.height * 1.2f), "pumpkin_jack")) return;
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f * old.a);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + r.height * 0.06f, r.width, r.height), pumpkinTex);
            GUI.color = old;
            GUI.DrawTexture(r, pumpkinTex);
        }

        /// <summary>蜘蛛网，挂在面板的角上。corner：0 左上 1 右上 2 左下 3 右下。</summary>
        public static void Cobweb(Rect panel, int corner, float size = 90f, float alpha = 0.55f)
        {
            EnsureTextures();
            if (!Repaint) return;
            bool right = corner == 1 || corner == 3, bottom = corner >= 2;
            Rect r = new Rect(right ? panel.xMax - size : panel.x, bottom ? panel.yMax - size : panel.y, size, size);
            var uv = new Rect(right ? 1f : 0f, bottom ? 1f : 0f, right ? -1f : 1f, bottom ? -1f : 1f);
            Color old = GUI.color;
            GUI.color = new Color(0.85f, 0.85f, 0.95f, alpha * old.a);
            GUI.DrawTextureWithTexCoords(r, webTex, uv, true);
            GUI.color = old;
        }

        /// <summary>一只扇着翅膀的蝙蝠，center 是中心，size 是翼展。</summary>
        public static void Bat(Vector2 center, float size, float flap)
        {
            EnsureTextures();
            if (!Repaint) return;
            float h = size * 0.5f * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(flap)));
            GUI.DrawTexture(new Rect(center.x - size / 2f, center.y - h / 2f, size, h), batTex, ScaleMode.StretchToFill, true);
        }

        /// <summary>
        /// 墓地氛围背景层：底部飘动的紫绿雾、缓缓升起的鬼火、偶尔飞过的蝙蝠。
        /// 画在遮罩之上、面板之下。
        /// </summary>
        public static void Spooky(float strength = 1f)
        {
            if (!Repaint) return;
            EnsureTextures();
            float t = Time.unscaledTime;
            float w = W, h = H;

            // 雾：几团很宽的柔光在底部慢慢左右漂
            for (int i = 0; i < 4; i++)
            {
                float drift = Mathf.Sin(t * 0.08f + i * 1.7f) * w * 0.15f;
                float fw = w * 0.9f, fh = h * 0.45f;
                Color c = i % 2 == 0 ? new Color(0.45f, 0.25f, 0.6f, 0.22f * strength) : new Color(0.25f, 0.6f, 0.4f, 0.12f * strength);
                Glow(new Rect(w * (i * 0.33f - 0.3f) + drift, h - fh * 0.55f, fw, fh), c);
            }

            // 鬼火
            for (int i = 0; i < 16; i++)
            {
                float seed = i * 12.9898f;
                float speed = 0.025f + 0.02f * Mathf.Repeat(seed * 0.37f, 1f);
                float f = Mathf.Repeat(t * speed + Mathf.Repeat(seed * 0.71f, 1f), 1f);
                float x = Mathf.Repeat(seed * 53.7f, 1f) * w + Mathf.Sin(t * 0.7f + i) * 30f;
                float y = h * (1.05f - f * 1.1f);
                float s = (10f + 14f * Mathf.Repeat(seed * 0.13f, 1f)) * Mathf.Sin(f * Mathf.PI);
                Glow(new Rect(x - s, y - s, s * 2f, s * 2f), new Color(0.5f, 1f, 0.65f, 0.55f * strength));
            }

            // 蝙蝠：每只隔一段时间从一边飞到另一边
            for (int i = 0; i < 3; i++)
            {
                float period = 11f + i * 3.3f;
                float f = Mathf.Repeat(t + i * 4.1f, period) / 6f;
                if (f > 1f) continue;
                bool leftToRight = i % 2 == 0;
                float x = Mathf.Lerp(-80f, w + 80f, leftToRight ? f : 1f - f);
                float y = h * (0.12f + 0.09f * i) + Mathf.Sin(f * Mathf.PI * 3f + i) * 40f;
                Bat(new Vector2(x, y), 46f + i * 10f, t * 14f + i);
            }
        }

        // ------------------------------------------------------------------
        // 文字
        // ------------------------------------------------------------------
        static readonly Regex ColorTag = new Regex("</?color[^>]*>");

        /// <summary>带深色描边的文字（卡通游戏常用，压在任何背景上都看得清）。</summary>
        public static void Text(Rect r, string text, GUIStyle style, float outline = 2f, Color? outlineColor = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            // 小字描边太粗会糊成一团，按字号收细
            outline = Mathf.Min(outline, Mathf.Max(1f, style.fontSize * 0.08f));
            if (outline > 0f && Repaint)
            {
                Color main = style.normal.textColor;
                Color oc = outlineColor ?? Ink;
                oc.a *= main.a;
                string plain = ColorTag.Replace(text, "");
                SetColor(style, oc);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var o = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * outline;
                    GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), plain, style);
                }
                // 下方再加一层厚一点的投影，像 KayKit 封面字那样有体积感
                GUI.Label(new Rect(r.x, r.y + outline + 1.5f, r.width, r.height), plain, style);
                SetColor(style, main);
            }
            GUI.Label(r, text, style);
        }

        public static void Text(Rect r, string text, GUIStyle style, Color color, float outline = 2f)
        {
            Color old = style.normal.textColor;
            SetColor(style, color);
            Text(r, text, style, outline);
            SetColor(style, old);
        }

        // ------------------------------------------------------------------
        // 组件
        // ------------------------------------------------------------------

        /// <summary>胶囊进度条：深色槽 + 彩色填充（上亮下暗）+ 可选的延迟残影。</summary>
        public static void Bar(Rect r, float value, Color color, float ghost = -1f, Color? ghostColor = null)
        {
            float corner = r.height * 0.5f;
            Panel(r, Ink, corner, false);
            Rect inner = new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8);
            Flat(inner, new Color(0.07f, 0.05f, 0.09f), inner.height * 0.5f);
            float ic = inner.height * 0.5f;
            if (ghost > value)
            {
                float gw = Mathf.Max(inner.height, inner.width * Mathf.Clamp01(ghost));
                Flat(new Rect(inner.x, inner.y, gw, inner.height), ghostColor ?? new Color(1f, 0.95f, 0.85f, 0.9f), ic);
            }
            if (value > 0.001f)
            {
                float fw = Mathf.Max(inner.height, inner.width * Mathf.Clamp01(value));
                Rect fill = new Rect(inner.x, inner.y, fw, inner.height);
                EnsureTextures();
                NineSlice(fill, flatTex, ic, color * new Color(0.85f, 0.85f, 0.85f, 1f));
                // 填充上半部分一道亮光
                Flat(new Rect(fill.x + ic * 0.6f, fill.y + 2, Mathf.Max(0f, fill.width - ic * 1.2f), inner.height * 0.28f),
                     new Color(1f, 1f, 1f, 0.35f), inner.height * 0.14f);
            }
        }

        /// <summary>
        /// 转圈冷却：从 12 点方向顺时针盖上一块扇形暗影，remaining=1 全盖住，0 全露出。
        /// 用 GL 画扇形（IMGUI 没有扇形填充）。
        /// </summary>
        public static void Pie(Rect r, float remaining, Color color)
        {
            if (!Repaint || remaining <= 0.001f) return;
            if (glMaterial == null)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null) return;
                glMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                glMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                glMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                glMaterial.SetInt("_Cull", 0);
                glMaterial.SetInt("_ZWrite", 0);
                glMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            // 当前 GUI 矩阵（含缩放/弹出）下的屏幕坐标
            Matrix4x4 m = GUI.matrix;
            Vector2 center = m.MultiplyPoint3x4(r.center);
            float radius = (r.width * 0.5f - 3f) * m.m00;

            glMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.TRIANGLES);
            GL.Color(color);
            int segments = Mathf.Max(3, Mathf.CeilToInt(64 * remaining));
            float sweep = remaining * Mathf.PI * 2f;
            // 盖住的部分：从 12 点开始，逆时针方向的 remaining 部分（露出的部分顺时针增长）
            float start = Mathf.PI * 0.5f;
            Vector2 c = new Vector2(center.x, Screen.height - center.y);
            for (int i = 0; i < segments; i++)
            {
                float a0 = start + sweep * i / segments;
                float a1 = start + sweep * (i + 1) / segments;
                GL.Vertex3(c.x, c.y, 0f);
                GL.Vertex3(c.x + Mathf.Cos(a0) * radius, c.y + Mathf.Sin(a0) * radius, 0f);
                GL.Vertex3(c.x + Mathf.Cos(a1) * radius, c.y + Mathf.Sin(a1) * radius, 0f);
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary>
        /// 糖果按钮：悬停变亮放大一点，按下时往下沉。返回是否点击。
        /// </summary>
        public static bool Button(Rect r, string text, Color color, GUIStyle style, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            bool down = hover && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
            Color c = enabled ? (hover ? Color.Lerp(color, Color.white, 0.18f) : color) : new Color(0.45f, 0.42f, 0.48f);
            Rect body = down ? new Rect(r.x, r.y + 3, r.width, r.height - 3) : r;
            // 按钮下沿的"厚度"
            // 按下时正面往下沉，厚度变薄
            float corner = Mathf.Min(16f, r.height * 0.45f);
            Rect face = down ? new Rect(r.x, r.y + 4, r.width, r.height) : (hover ? new Rect(r.x, r.y - 2, r.width, r.height) : r);
            Panel(face, c, corner, true, down ? 3f : hover ? 9f : 7f);
            body = face;
            Color old = style.normal.textColor;
            if (!enabled) SetColor(style, new Color(1f, 1f, 1f, 0.55f));
            Text(body, text, style, 2f);
            SetColor(style, old);
            if (!enabled) return false;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>小键帽：「Q」「1」这类按键提示。</summary>
        public static void KeyCap(Rect r, string key, GUIStyle style)
        {
            Panel(r, new Color(0.96f, 0.93f, 0.98f), 8f, true, 4f);
            Text(r, key, style, Ink, 0f);
        }

        /// <summary>自己画的滑条（IMGUI 默认滑条和卡通风格不搭）。</summary>
        public static float Slider(Rect r, float value, Color color)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (r.Contains(e.mousePosition)) { GUIUtility.hotControl = id; value = Value(r, e); e.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { value = Value(r, e); e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
            }
            Rect track = new Rect(r.x, r.center.y - 11, r.width, 22);
            Bar(track, value, color);
            float kx = r.x + r.width * value;
            Circle(new Rect(kx - 17, r.center.y - 17, 34, 34), new Color(0.98f, 0.96f, 1f));
            return value;
        }

        static float Value(Rect r, Event e) => Mathf.Clamp01((e.mousePosition.x - r.x) / r.width);

        /// <summary>武器/道具没有图标，用颜色圆 + 名字第一个字代替。</summary>
        public static string Glyph(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);

        // ------------------------------------------------------------------
        // 缓动
        // ------------------------------------------------------------------
        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
    }
}
