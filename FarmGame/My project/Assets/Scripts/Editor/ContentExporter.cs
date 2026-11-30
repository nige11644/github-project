using UnityEditor;
using UnityEngine;

namespace CuteSurvivors.EditorTools
{
    /// <summary>
    /// 菜单「CuteSurvivors → 导出默认数据」：把代码里的默认武器和被动存成 .asset 文件，
    /// 之后就能在 Inspector 里直接改数值，不用改代码。
    /// </summary>
    public static class ContentExporter
    {
        const string Root = "Assets/Data";

        [MenuItem("CuteSurvivors/导出默认数据（之后可在 Inspector 里改数值）")]
        static void Export()
        {
            string databasePath = Root + "/ContentDatabase.asset";
            if (AssetDatabase.LoadAssetAtPath<ContentDatabase>(databasePath) != null)
            {
                EditorUtility.DisplayDialog("已经导出过了",
                    "Assets/Data 里已经有 ContentDatabase。为了不覆盖你改过的数值，这次没有导出。\n" +
                    "如果确实想重新导出，先删掉 Assets/Data 文件夹。", "好的");
                return;
            }

            EnsureFolder("Assets", "Data");
            EnsureFolder(Root, "Weapons");
            EnsureFolder(Root, "Passives");
            EnsureFolder(Root, "Enemies");
            EnsureFolder(Root, "Characters");

            ContentDatabase db = DefaultContent.Create();
            foreach (var weapon in db.weapons)
                AssetDatabase.CreateAsset(weapon, $"{Root}/Weapons/{weapon.id}.asset");
            foreach (var weapon in db.evolutions)
                AssetDatabase.CreateAsset(weapon, $"{Root}/Weapons/{weapon.id}.asset");
            foreach (var passive in db.passives)
                AssetDatabase.CreateAsset(passive, $"{Root}/Passives/{passive.id}.asset");
            foreach (var character in db.characters)
                AssetDatabase.CreateAsset(character, $"{Root}/Characters/{character.id}.asset");
            foreach (var enemy in db.enemies)
                AssetDatabase.CreateAsset(enemy, $"{Root}/Enemies/{enemy.id}.asset");
            if (db.waves != null)
                AssetDatabase.CreateAsset(db.waves, $"{Root}/WaveTable.asset");
            AssetDatabase.CreateAsset(db, databasePath);

            // 武器和角色互相引用，全部建好后再标记一次，保证引用都被正确保存。
            foreach (var o in db.weapons) EditorUtility.SetDirty(o);
            foreach (var o in db.evolutions) EditorUtility.SetDirty(o);
            foreach (var o in db.passives) EditorUtility.SetDirty(o);
            foreach (var o in db.characters) EditorUtility.SetDirty(o);
            foreach (var o in db.enemies) EditorUtility.SetDirty(o);
            if (db.waves != null) EditorUtility.SetDirty(db.waves);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            Selection.activeObject = db;
            EditorGUIUtility.PingObject(db);
            EditorUtility.DisplayDialog("导出完成",
                "已生成 Assets/Data/ContentDatabase，以及各武器、被动、敌人和刷怪表的数据文件。\n" +
                "把 ContentDatabase 拖到场景里 GameBootstrap 的 Content 栏，之后改这些文件就能调数值。", "好的");
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
