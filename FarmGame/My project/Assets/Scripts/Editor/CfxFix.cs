using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors/修复 Cartoon FX 旧网格警告」：
    /// Cartoon FX 免费包里有几个网格文件是旧版 Unity 存的，Unity 6 读的时候会提示「版本旧了」。
    /// 这里把整个包按新格式重新保存一遍，警告就没了（不改变任何效果）。
    /// </summary>
    public static class CfxFix
    {
        const string Folder = "Assets/JMO Assets";

        [MenuItem("CuteSurvivors/修复 Cartoon FX 旧网格警告")]
        static void Run()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                EditorUtility.DisplayDialog("没找到 Cartoon FX", $"项目里没有 {Folder} 文件夹。", "好的");
                return;
            }
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".asset") || path.EndsWith(".prefab") || path.EndsWith(".mat")) paths.Add(path);
            }
            AssetDatabase.ForceReserializeAssets(paths);
            AssetDatabase.SaveAssets();
            Debug.Log($"已按新格式重新保存 Cartoon FX 的 {paths.Count} 个文件");
        }
    }
}
