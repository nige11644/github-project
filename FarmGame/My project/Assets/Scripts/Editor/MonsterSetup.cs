using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 把 Quaternius「Ultimate Monsters」（CC0）里挑出来的怪物做成敌人预制体，登记进模型库。
    /// 由「CuteSurvivors/设置 KayKit 模型和动画」在最后调用，不用单独点。
    ///
    /// 每只怪物都有自己的骨骼和动作（名字像 CharacterArmature|Walk），所以各生成一个小控制器，
    /// 状态和参数跟骷髅的通用控制器一致（Walk/Idle/Cast/Dash/Spawn + 攻击层 Attack/Smash），
    /// 敌人代码不用区分是骷髅还是怪物。所有怪物共用一张调色板贴图 Atlas_Monsters.png。
    /// </summary>
    public static class MonsterSetup
    {
        const string Folder = "Assets/Art/Quaternius/Monsters";
        const string Generated = "Assets/Art/Generated";
        const float HeroHeight = 1.8f;

        /// <summary>id、文件名、身高（相对主角）。</summary>
        static readonly (string id, string file, float height)[] Monsters =
        {
            ("monster_slime", "Blob_GreenBlob", 0.6f),
            ("monster_spiky", "Blob_GreenSpikyBlob", 0.75f),
            ("monster_mushnub", "Blob_Mushnub", 0.6f),
            ("monster_witch", "Blob_Wizard", 0.75f),
            ("monster_ghost", "Flying_Ghost", 0.95f),
            ("monster_ghost_skull", "Flying_Ghost_Skull", 1f),
            ("monster_imp", "Flying_Demon", 0.95f),
            ("monster_dragon", "Flying_Dragon", 1.3f),
            ("monster_orc_skull", "Big_Orc_Skull", 1.3f),
            ("monster_blue_demon", "Big_BlueDemon", 1.5f),
            ("monster_mushroom_king", "Big_MushroomKing", 1.6f),
            // Boss（同一个模型放大，颜色在 EnemyData.tint 里染）
            ("boss_demon_lord", "Big_Demon", 3.8f),
            ("boss_shadow_dragon", "Flying_Dragon_Evolved", 3.4f),
        };

        static readonly string[] Loops = { "Walk", "Run", "Idle", "Flying_Idle", "Fast_Flying" };

        public static void AddAll(ModelLibrary library)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return;
            Material material = AtlasMaterial();
            int added = 0;
            foreach (var m in Monsters)
            {
                string path = $"{Folder}/{m.file}.fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    Debug.LogWarning("[怪物设置] 没找到 " + path);
                    continue;
                }
                ConfigureImport(path);
                var clips = LoadClips(path);
                var controller = BuildController(m.id, clips);
                if (AddPrefab(library, m.id, path, m.height, controller, material)) added++;
            }
            Debug.Log($"[怪物设置] 已生成 {added} 只怪物预制体");
        }

        // ---------------- 导入设置 ----------------

        /// <summary>Generic 骨骼；动作名去掉 CharacterArmature| 前缀；走、跑、待机、飞行设成循环。</summary>
        static void ConfigureImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None; // 材质统一换成调色板材质
                changed = true;
            }
            if (changed) importer.SaveAndReimport();

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            bool dirty = false;
            foreach (var clip in clips)
            {
                string shortName = ShortName(clip.name);
                if (clip.name != shortName) { clip.name = shortName; dirty = true; }
                bool loop = System.Array.IndexOf(Loops, shortName) >= 0;
                if (clip.loopTime != loop) { clip.loopTime = loop; dirty = true; }
            }
            if (dirty)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        static string ShortName(string name)
        {
            int bar = name.LastIndexOf('|');
            return bar >= 0 ? name.Substring(bar + 1) : name;
        }

        static Dictionary<string, AnimationClip> LoadClips(string path)
        {
            var result = new Dictionary<string, AnimationClip>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    result[ShortName(clip.name)] = clip;
            return result;
        }

        static AnimationClip Pick(Dictionary<string, AnimationClip> clips, params string[] names)
        {
            foreach (var n in names)
                if (clips.TryGetValue(n, out var c)) return c;
            return null;
        }

        // ---------------- 控制器 ----------------

        static AnimatorController BuildController(string id, Dictionary<string, AnimationClip> clips)
        {
            string path = $"{Generated}/Monster_{id}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            else
            {
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (sub != null && sub != controller) Object.DestroyImmediate(sub, true);
                controller.layers = new AnimatorControllerLayer[0];
                controller.parameters = new AnimatorControllerParameter[0];
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dash", AnimatorControllerParameterType.Bool);
            var sm = controller.layers[0].stateMachine;

            var walkClip = Pick(clips, "Walk", "Fast_Flying", "Flying_Idle", "Run", "Idle");
            var walk = State(sm, "Walk", walkClip);
            var idle = State(sm, "Idle", Pick(clips, "Idle", "Flying_Idle") ?? walkClip);
            var dash = State(sm, "Dash", Pick(clips, "Run", "Fast_Flying") ?? walkClip);
            var attackClip = Pick(clips, "Punch", "Headbutt", "Bite_Front", "Weapon");
            var cast = State(sm, "Cast", Pick(clips, "Weapon", "Headbutt", "Punch", "Bite_Front", "Yes") ?? walkClip);
            var spawn = State(sm, "Spawn", Pick(clips, "Jump", "Yes", "Idle", "Flying_Idle") ?? walkClip);
            sm.defaultState = walk;
            _ = idle;

            var spawnDone = spawn.AddTransition(walk);
            spawnDone.hasExitTime = true;
            spawnDone.exitTime = 0.8f;
            spawnDone.duration = 0.12f;

            var toCast = walk.AddTransition(cast);
            toCast.duration = 0.05f;
            toCast.AddCondition(AnimatorConditionMode.If, 0f, "Cast");
            var castBack = cast.AddTransition(walk);
            castBack.hasExitTime = true;
            castBack.exitTime = 0.85f;
            castBack.duration = 0.1f;

            var toDash = walk.AddTransition(dash);
            toDash.duration = 0.1f;
            toDash.AddCondition(AnimatorConditionMode.If, 0f, "Dash");
            var dashBack = dash.AddTransition(walk);
            dashBack.duration = 0.15f;
            dashBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dash");

            // 攻击层（全身覆盖）：贴近主角时咬 / 撞 / 挥一下，播完回到空状态让下层继续走
            var attackSm = new AnimatorStateMachine { name = "Attack", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(attackSm, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "Attack",
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = attackSm,
            });
            var empty = attackSm.AddState("Empty");
            empty.writeDefaultValues = false;
            attackSm.defaultState = empty;
            foreach (string trigger in new[] { "Attack", "Smash" })
            {
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
                var state = attackSm.AddState(trigger);
                state.motion = attackClip;
                state.speed = trigger == "Smash" ? 0.9f : 1.3f;
                state.writeDefaultValues = false;
                var to = attackSm.AddAnyStateTransition(state);
                to.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                to.duration = 0.05f;
                var back = state.AddTransition(empty);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.12f;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion)
        {
            var s = sm.AddState(name);
            s.motion = motion;
            return s;
        }

        // ---------------- 预制体 ----------------

        static bool AddPrefab(ModelLibrary library, string id, string modelPath, float height,
                              AnimatorController controller, Material material)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var root = new GameObject(id);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(root.transform, false);

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
            }

            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // 量原始身高，换算成想要的身高
            float measured = 1f;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                measured = Mathf.Max(0.01f, b.size.y);
            }

            string path = $"{Generated}/{id}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (prefab == null) return false;

            library.characters.RemoveAll(e => e != null && e.id == id);
            library.characters.Add(new ModelLibrary.Entry
            {
                id = id,
                prefab = prefab,
                scale = HeroHeight * height / measured,
                yaw = 0f,
            });
            return true;
        }

        // ---------------- 预览截图 ----------------

        /// <summary>
        /// 菜单「CuteSurvivors/预览怪物（截图）」：每只怪物摆在原点，镜头在它的 +Z 方向（敌人前进的方向）往回看，
        /// 旁边站一个主角身高的白色柱子做比例尺。看得到脸 = 朝向对；拼成 项目/Logs/monster_preview.png。
        /// </summary>
        [MenuItem("CuteSurvivors/预览怪物（截图）")]
        static void Preview()
        {
            var library = Resources.Load<ModelLibrary>("ModelLibrary");
            if (library == null) return;
            const int cell = 256, cols = 4;
            var list = new List<(string id, ModelLibrary.Entry entry, float height)>();
            foreach (var m in Monsters)
            {
                var e = library.Find(m.id);
                if (e != null) list.Add((m.id, e, m.height));
            }
            if (list.Count == 0) { Debug.LogWarning("还没有怪物预制体，先点「设置 KayKit 模型和动画」"); return; }
            int rows = (list.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            var rt = new RenderTexture(cell, cell, 24) { antiAliasing = 4 };
            var log = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                try
                {
                    var go = Object.Instantiate(list[i].entry.prefab);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.localScale = Vector3.one * list[i].entry.scale;
                    go.transform.rotation = Quaternion.Euler(0f, list[i].entry.yaw, 0f);
                    var anim = go.GetComponentInChildren<Animator>();
                    if (anim != null && anim.runtimeAnimatorController != null)
                    {
                        var clips = anim.runtimeAnimatorController.animationClips;
                        if (clips.Length > 0) clips[0].SampleAnimation(anim.gameObject, 0.2f);
                    }
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pole, scene);
                    pole.transform.position = new Vector3(1.4f, HeroHeight * 0.5f, 0f);
                    pole.transform.localScale = new Vector3(0.15f, HeroHeight * 0.5f, 0.15f);

                    var light = new GameObject("L").AddComponent<Light>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                    light.type = LightType.Directional;
                    light.transform.rotation = Quaternion.Euler(40f, 200f, 0f);
                    var cam = new GameObject("C").AddComponent<Camera>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
                    cam.scene = scene;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.22f, 0.2f, 0.26f);
                    cam.fieldOfView = 35f;
                    // Boss 个子大，镜头按身高往后拉
                    float zoom = Mathf.Max(1f, list[i].height / 1.2f);
                    cam.transform.position = new Vector3(0.6f, 2.2f * zoom, 6.5f * zoom);
                    cam.transform.LookAt(new Vector3(0.6f, 1f * zoom, 0f));
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), (i % cols) * cell, (rows - 1 - i / cols) * cell);
                    RenderTexture.active = null;
                    log.AppendLine($"第 {i / cols + 1} 行第 {i % cols + 1} 个：{list[i].id}");
                }
                finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
            }
            sheet.Apply();
            rt.Release();
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs"));
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "monster_preview.png"), sheet.EncodeToPNG());
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "monster_preview.txt"), log.ToString());
            Object.DestroyImmediate(sheet);
            Debug.Log("怪物预览已保存到 Logs/monster_preview.png\n" + log);
        }

        static Material AtlasMaterial()
        {
            string texPath = $"{Folder}/Atlas_Monsters.png";
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null && (importer.filterMode != FilterMode.Point || importer.mipmapEnabled))
            {
                importer.filterMode = FilterMode.Point; // 调色板贴图：每块一种颜色，不能糊在一起
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = $"{Generated}/Monster_Atlas.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = "Monster_Atlas" };
                AssetDatabase.CreateAsset(material, matPath);
            }
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
