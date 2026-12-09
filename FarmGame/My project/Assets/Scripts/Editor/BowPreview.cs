using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors/预览游侠拿弓（截图）」：把游侠摆成拿弓待机、放箭两个姿势，
    /// 弓分别用 4 种朝向（列），从正面和右侧各拍一张（行），拼成 项目/Logs/bow_preview.png。
    /// 用来挑出弓在手里的正确朝向。
    /// </summary>
    public static class BowPreview
    {
        const int Cell = 320;

        [MenuItem("CuteSurvivors/预览游侠拿弓（截图）")]
        static void Run()
        {
            var lib = Resources.Load<ModelLibrary>("ModelLibrary");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Generated/hero_ranger.prefab");
            if (lib == null || prefab == null) { Debug.LogWarning("没找到游侠预制体，先点「设置 KayKit 模型和动画」"); return; }

            var set = lib.FindShowcase("ranger");
            var poses = new List<(string name, AnimationClip clip, float t)>
            {
                ("拿弓待机", set != null && set.idle != null ? set.idle : lib.rangerIdle, 0.3f),
                ("放箭", set != null && set.actions != null && set.actions.Length > 0 ? set.actions[0] : null, 0.35f),
            };
            poses.RemoveAll(p => p.clip == null);
            if (poses.Count == 0) { Debug.LogWarning("没找到拿弓动作"); return; }

            string[] variantNames = { "A 不转（KayKit 原样）", "B 绕最长轴转半圈（现在用的）", "C 绕第二根轴转半圈", "D 绕第三根轴转半圈" };
            int rows = poses.Count * 2, cols = variantNames.Length;
            var sheet = new Texture2D(cols * Cell, rows * Cell, TextureFormat.RGB24, false);
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };

            for (int p = 0; p < poses.Count; p++)
                for (int view = 0; view < 2; view++)
                    for (int v = 0; v < cols; v++)
                    {
                        Render(prefab, poses[p].clip, poses[p].t, v, view == 1, rt);
                        RenderTexture.active = rt;
                        int row = p * 2 + view;
                        sheet.ReadPixels(new Rect(0, 0, Cell, Cell), v * Cell, (rows - 1 - row) * Cell);
                        RenderTexture.active = null;
                    }
            sheet.Apply();
            rt.Release();

            var log = new StringBuilder();
            log.AppendLine("列：" + string.Join(" | ", variantNames));
            for (int p = 0; p < poses.Count; p++)
                log.AppendLine($"第 {p * 2 + 1} 行：{poses[p].name} 正面；第 {p * 2 + 2} 行：{poses[p].name} 右侧（{poses[p].clip.name}）");
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "bow_preview.png"), sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(dir, "bow_preview.txt"), log.ToString());
            Object.DestroyImmediate(sheet);
            Debug.Log("游侠拿弓预览已保存到 Logs/bow_preview.png\n" + log);
        }

        static void Render(GameObject prefab, AnimationClip clip, float t, int variant, bool side, RenderTexture rt)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = go.GetComponentInChildren<Animator>();
                GameObject animated = animator != null ? animator.gameObject : go;
                clip.SampleAnimation(animated, clip.length * t);

                // 找到左手上的弓，按方案设朝向
                Transform bow = null;
                foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                    if (tr.name.ToLowerInvariant().Contains("bow") && tr.parent != null && tr.parent.name.ToLowerInvariant().Contains("handslot"))
                    { bow = tr; break; }
                if (bow != null)
                {
                    bow.localRotation = Quaternion.identity;
                    Vector3 longAxis = KayKitSetup.LongestAxis(bow);
                    Vector3 second = longAxis == Vector3.right ? Vector3.up : Vector3.right;
                    Vector3 third = Vector3.Cross(longAxis, second);
                    if (variant == 1) bow.localRotation = Quaternion.AngleAxis(180f, longAxis);
                    if (variant == 2) bow.localRotation = Quaternion.AngleAxis(180f, second);
                    if (variant == 3) bow.localRotation = Quaternion.AngleAxis(180f, third);
                }

                // 量身高，镜头对准胸口
                var renderers = go.GetComponentsInChildren<Renderer>();
                Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.up, Vector3.one);
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                Vector3 look = b.center;
                float dist = Mathf.Max(b.size.y, 1f) * 1.9f;

                var lightGo = new GameObject("Light");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                lightGo.transform.rotation = Quaternion.Euler(35f, side ? -60f : 200f, 0f);

                var camGo = new GameObject("Cam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.2f, 0.22f, 0.26f);
                cam.fieldOfView = 30f;
                Vector3 facing = go.transform.forward;
                Vector3 offset = side ? go.transform.right * dist : facing * dist;
                cam.transform.position = look + offset + Vector3.up * 0.15f * dist;
                cam.transform.LookAt(look);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
