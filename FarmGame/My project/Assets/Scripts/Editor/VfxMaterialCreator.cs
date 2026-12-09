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
            EditorApplication.delayCall += () => { EnsureMaterial(); EnsureLibrary(false); EnsurePrefabs(false); };
        }

        [MenuItem("CuteSurvivors/重新生成特效材质和贴图")]
        static void Regenerate()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) AssetDatabase.DeleteAsset(MaterialPath);
            EnsureMaterial();
            EnsureLibrary(true);
            EnsurePrefabs(true);
        }

        /// <summary>资源商店刀光包导入后，把要用的预制体登记进清单（没导入就跳过）。</summary>
        static void EnsurePrefabs(bool force)
        {
            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (library == null) return;
            bool changed = false;
            void Fill(ref GameObject field, string path)
            {
                if (field != null && !force) return;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab == field) return;
                field = prefab;
                changed = true;
            }
            const string free = "Assets/Free Slash VFX/Prefabs/";
            const string heavy = "Assets/slash5-HungNguyen/prefab/slash/";
            Fill(ref library.slashPrefab, free + "Slash VFX.prefab");
            Fill(ref library.slashFirePrefab, free + "Slash Fire VFX.prefab");
            Fill(ref library.slashElectricPrefab, free + "Slash Eletric VFX.prefab");
            Fill(ref library.impactPrefab, free + "Impact.prefab");
            Fill(ref library.multiImpactPrefab, free + "Multiple Impact.prefab");
            Fill(ref library.heavySlashDark, heavy + "white-black bolder.prefab");
            Fill(ref library.heavySlashRed, heavy + "white-red bolder.prefab");
            const string cfx = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
            Fill(ref library.cfxMissile, cfx + "Light/CFXR3 LightGlow A (Loop).prefab");
            Fill(ref library.cfxMagicHit, cfx + "Impacts/CFXR Impact Glowing HDR (Blue).prefab");
            Fill(ref library.cfxElectricHit, cfx + "Electric/CFXR3 Hit Electric C (Air).prefab");
            Fill(ref library.cfxIceHit, cfx + "Ice/CFXR3 Hit Ice B (Air).prefab");
            Fill(ref library.cfxIceSpiral, cfx + "Sword Trails/Ice/CFXR4 Sword Trail ICE (360 Spiral).prefab");
            Fill(ref library.cfxFireExplosion, cfx + "Explosions/CFXR3 Fire Explosion B.prefab");
            Fill(ref library.cfxMagicPoof, cfx + "Misc/CFXR Magic Poof.prefab");
            Fill(ref library.cfxGroundHit, cfx + "Impacts/CFXR2 Ground Hit.prefab");
            Fill(ref library.cfxExplosion, cfx + "Explosions/CFXR Explosion 1.prefab");
            Fill(ref library.cfxFireBreath, cfx + "Fire/CFXR Fire Breath.prefab");
            Fill(ref library.cfxSoulsEscape, cfx + "Eerie/CFXR2 Souls Escape.prefab");
            Fill(ref library.cfxSkullHead, cfx + "Eerie/CFXR2 Skull Head Alt.prefab");
            Fill(ref library.cfxSpinPlain, cfx + "Sword Trails/Plain/CFXR4 Sword Trail PLAIN (360 Spiral).prefab");
            Fill(ref library.cfxSwordHit, cfx + "Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross).prefab");
            Fill(ref library.cfxPoisonCloud, cfx + "Misc/CFXR2 Poison Cloud.prefab");
            Fill(ref library.cfxLightHit, cfx + "Light/CFXR3 Hit Light B (Air).prefab");
            if (library.groundCrack == null || force)
            {
                var crack = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Free Slash VFX/Textures/Ground Crack.png");
                if (crack != null && crack != library.groundCrack) { library.groundCrack = crack; changed = true; }
            }
            // 预览截图确认：Free Slash 刀光默认砍在主角左侧（-X），绕竖轴转 90° 才是正前方
            if (library.slashEuler == Vector3.zero)
            {
                library.slashEuler = new Vector3(0f, 90f, 0f);
                changed = true;
            }
            if (!changed) return;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("已登记资源商店刀光预制体");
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
                && library.hitStar != null && library.muzzle != null && library.softGlow != null && library.dashIcon != null) return;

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
            library.softGlow = Texture("light_02");
            library.dashIcon = Texture("twirl_02");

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
