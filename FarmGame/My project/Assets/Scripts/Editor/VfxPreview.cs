using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors/预览攻击特效（截图）」：
    /// 在一个看不见的预览场景里，按游戏镜头的角度把每个刀光预制体播到几个时间点并截图，
    /// 拼成一张图存到 项目/Logs/vfx_preview.png（每行一个特效，前三列是游戏视角的 3 个时刻，最后一列是俯视）。
    /// 图里白色胶囊是主角，红色长条指向攻击方向（+Z），用来检查刀光朝向对不对。
    /// </summary>
    public static class VfxPreview
    {
        const int Cell = 300;
        static readonly float[] Times = { 0.08f, 0.16f, 0.3f };

        [MenuItem("CuteSurvivors/预览攻击特效（截图）")]
        static void Run()
        {
            var lib = Resources.Load<VfxLibrary>("VfxLibrary");
            if (lib == null) { Debug.LogWarning("还没有特效清单 VfxLibrary"); return; }

            var items = new List<(string name, GameObject prefab, Quaternion rot, float scale, float height)>
            {
                ("slash", lib.slashPrefab, Quaternion.Euler(lib.slashEuler), 2.5f * lib.slashScalePerMeter, 0.6f),
                ("slashFire", lib.slashFirePrefab, Quaternion.Euler(lib.slashEuler), 2.5f * lib.slashScalePerMeter, 0.6f),
                ("slashElectric", lib.slashElectricPrefab, Quaternion.Euler(lib.slashEuler), 2.5f * lib.slashScalePerMeter, 0.6f),
                ("impact", lib.impactPrefab, Quaternion.identity, 1f, 0.3f),
                ("multiImpact", lib.multiImpactPrefab, Quaternion.identity, 1.5f, 0.3f),
                ("heavyDark", lib.heavySlashDark, Quaternion.Euler(lib.heavyEuler), 2f * lib.heavyScalePerMeter, 0.8f),
                ("heavyRed", lib.heavySlashRed, Quaternion.Euler(lib.heavyEuler), 2f * lib.heavyScalePerMeter, 0.8f),
            };
            items.RemoveAll(i => i.prefab == null);
            if (items.Count == 0) { Debug.LogWarning("清单里还没有刀光预制体，先点「重新生成特效材质和贴图」"); return; }

            int cols = Times.Length + 1;
            var sheet = new Texture2D(cols * Cell, items.Count * Cell, TextureFormat.RGB24, false);
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var log = new StringBuilder();

            for (int row = 0; row < items.Count; row++)
            {
                var item = items[row];
                log.AppendLine($"第 {row + 1} 行：{item.name}（{item.prefab.name}）");
                for (int col = 0; col < cols; col++)
                {
                    float t = col < Times.Length ? Times[col] : Times[1];
                    bool top = col == Times.Length;
                    RenderOne(item.prefab, item.rot, item.scale, item.height, t, top, rt);
                    RenderTexture.active = rt;
                    // 从上往下排：第一行在图片最上面
                    sheet.ReadPixels(new Rect(0, 0, Cell, Cell), col * Cell, (items.Count - 1 - row) * Cell);
                    RenderTexture.active = null;
                }
            }
            sheet.Apply();
            rt.Release();

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "vfx_preview.png"), sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(dir, "vfx_preview.txt"), log.ToString());
            Object.DestroyImmediate(sheet);
            Debug.Log("特效预览已保存到 Logs/vfx_preview.png\n" + log);
        }

        static void RenderOne(GameObject prefab, Quaternion rot, float scale, float height, float time, bool top, RenderTexture rt)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                GameObject Prim(PrimitiveType type, Vector3 pos, Vector3 size, Color color)
                {
                    var go = GameObject.CreatePrimitive(type);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = pos;
                    go.transform.localScale = size;
                    var m = new Material(unlit);
                    m.SetColor("_BaseColor", color);
                    go.GetComponent<Renderer>().sharedMaterial = m;
                    return go;
                }
                Prim(PrimitiveType.Quad, Vector3.zero, new Vector3(12f, 12f, 1f), new Color(0.16f, 0.15f, 0.18f))
                    .transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Prim(PrimitiveType.Capsule, new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0.5f), new Color(0.85f, 0.85f, 0.85f));
                Prim(PrimitiveType.Cube, new Vector3(0f, 0.05f, 1.5f), new Vector3(0.12f, 0.05f, 3f), new Color(0.9f, 0.15f, 0.1f));

                var fx = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                fx.transform.SetPositionAndRotation(new Vector3(0f, height, 0f), rot);
                fx.transform.localScale = Vector3.one * scale;
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (ps.transform.parent != null && ps.transform.parent.GetComponentInParent<ParticleSystem>() != null) continue;
                    ps.Simulate(time, true, true, false);
                }
                foreach (var vfx in fx.GetComponentsInChildren<VisualEffect>(true))
                {
                    vfx.Reinit();
                    vfx.Simulate(1f / 60f, (uint)Mathf.Max(1, Mathf.RoundToInt(time * 60f)));
                }

                var camGo = new GameObject("PreviewCamera");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.07f, 0.1f);
                cam.fieldOfView = 40f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;
                // 和游戏镜头同一个角度（CameraFollow.offset = 0,16,-11），只是拉近
                Vector3 offset = top ? new Vector3(0f, 9f, 0.01f) : new Vector3(0f, 16f, -11f).normalized * 9f;
                cam.transform.position = offset;
                cam.transform.rotation = Quaternion.LookRotation(-offset);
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
