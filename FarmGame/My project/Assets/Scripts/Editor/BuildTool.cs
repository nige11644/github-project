using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors → 打包 Windows 版」：把当前场景打包成 Windows 可执行程序，
    /// 输出到项目文件夹下的 Builds/Windows（已在 .gitignore 里，不会上传）。
    /// 打包好的整个文件夹可以压缩后发给朋友，双击 CuteSurvivors.exe 就能玩。
    /// </summary>
    public static class BuildTool
    {
        const string OutputFolder = "Builds/Windows";
        const string ExeName = "CuteSurvivors.exe";

        [MenuItem("CuteSurvivors/打包 Windows 版")]
        static void BuildWindows()
        {
            // 先保存场景，打包用的是磁盘上的场景文件。
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                string active = EditorSceneManager.GetActiveScene().path;
                if (string.IsNullOrEmpty(active))
                {
                    EditorUtility.DisplayDialog("没法打包", "请先保存当前场景（Ctrl+S）。", "好的");
                    return;
                }
                scenes = new[] { active };
            }

            PlayerSettings.productName = "Cute Survivors";
            Directory.CreateDirectory(OutputFolder);
            string path = Path.Combine(OutputFolder, ExeName);

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            if (report.summary.result == BuildResult.Succeeded)
            {
                float mb = report.summary.totalSize / (1024f * 1024f);
                EditorUtility.DisplayDialog("打包完成",
                    $"已生成 {path}（约 {mb:0} MB）。\n把整个 {OutputFolder} 文件夹压缩后发给别人，双击 {ExeName} 就能玩。", "打开文件夹");
                EditorUtility.RevealInFinder(path);
            }
            else
            {
                EditorUtility.DisplayDialog("打包失败",
                    $"结果：{report.summary.result}，错误 {report.summary.totalErrors} 个。\n详细信息请看 Console。", "好的");
            }
        }
    }
}
