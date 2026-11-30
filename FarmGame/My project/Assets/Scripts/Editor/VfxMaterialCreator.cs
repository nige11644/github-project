using UnityEditor;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 打开项目时自动检查：没有特效材质 Assets/Resources/VfxParticle.mat 就生成一个。
    /// 特效用的 URP 粒子着色器只有被项目里的材质引用，打包后才不会丢失，所以要存成文件。
    /// </summary>
    [InitializeOnLoad]
    public static class VfxMaterialCreator
    {
        const string Path = "Assets/Resources/VfxParticle.mat";

        static VfxMaterialCreator()
        {
            EditorApplication.delayCall += Ensure;
        }

        [MenuItem("CuteSurvivors/重新生成特效材质")]
        static void Regenerate()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Path) != null) AssetDatabase.DeleteAsset(Path);
            Ensure();
        }

        static void Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Path) != null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogWarning("没找到 URP 粒子着色器，特效会用备用效果。");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var material = new Material(shader) { name = "VfxParticle" };
            Vfx.ConfigureAdditive(material);
            AssetDatabase.CreateAsset(material, Path);
            AssetDatabase.SaveAssets();
            Debug.Log("已生成特效材质 " + Path);
        }
    }
}
