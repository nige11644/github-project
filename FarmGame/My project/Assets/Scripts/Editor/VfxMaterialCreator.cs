using UnityEditor;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 打开项目时自动检查并生成特效资源：
    /// 1. Assets/Resources/VfxParticle.mat —— 特效用的 URP 粒子材质（打包后着色器不丢）；
    /// 2. Assets/Resources/VfxLibrary.asset —— 从 Kenney Particle Pack 里挑出的特效贴图清单。
    /// 也可以手动点菜单「CuteSurvivors/重新生成特效材质和贴图」。
    /// </summary>
    [InitializeOnLoad]
    public static class VfxMaterialCreator
    {
        const string MaterialPath = "Assets/Resources/VfxParticle.mat";
        const string LibraryPath = "Assets/Resources/VfxLibrary.asset";
        const string KenneyFolder = "Assets/Art/Kenney/PNG (Transparent)";

        static VfxMaterialCreator()
        {
            EditorApplication.delayCall += () => { EnsureMaterial(); EnsureLibrary(false); };
        }

        [MenuItem("CuteSurvivors/重新生成特效材质和贴图")]
        static void Regenerate()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) AssetDatabase.DeleteAsset(MaterialPath);
            EnsureMaterial();
            EnsureLibrary(true);
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        }

        static void EnsureMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogWarning("没找到 URP 粒子着色器，特效会用备用效果。");
                return;
            }

            EnsureFolder();
            var material = new Material(shader) { name = "VfxParticle" };
            Vfx.ConfigureAdditive(material);
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
            Debug.Log("已生成特效材质 " + MaterialPath);
        }

        static void EnsureLibrary(bool force)
        {
            if (!AssetDatabase.IsValidFolder(KenneyFolder)) return; // 没放 Kenney 贴图就继续用代码画的

            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            bool isNew = library == null;
            if (!isNew && !force && library.spark != null && library.slash != null && library.smoke != null
                && library.hitStar != null && library.muzzle != null) return;

            if (isNew) library = ScriptableObject.CreateInstance<VfxLibrary>();
            library.spark = Texture("star_04");
            library.ring = Texture("circle_03");
            library.magicCircle = Texture("magic_02");
            library.scorch = Texture("scorch_03");
            library.impact = Texture("scorch_01");
            library.slash = Texture("slash_02");
            library.electric = Texture("spark_01");
            library.smoke = Texture("smoke_04");
            library.hitStar = Texture("star_06");
            library.slashArc = Texture("slash_04");
            library.scratch = Texture("scratch_01");
            library.bolt = Texture("spark_05");
            library.muzzle = Texture("muzzle_02");

            EnsureFolder();
            if (isNew) AssetDatabase.CreateAsset(library, LibraryPath);
            else EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("已生成特效贴图清单 " + LibraryPath);
        }

        /// <summary>读取一张 Kenney 贴图，并设成适合特效的导入方式（透明、不平铺）。</summary>
        static Texture2D Texture(string name)
        {
            string path = $"{KenneyFolder}/{name}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[特效贴图] 没找到 " + path);
                return null;
            }
            if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
