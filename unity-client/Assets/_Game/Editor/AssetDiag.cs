using UnityEditor;
using UnityEngine;

namespace Lunhui.Prototype
{
    public static class AssetDiag
    {
        [MenuItem("Lunhui/Diagnose Assets")]
        public static void Run()
        {
            string[] paths =
            {
                "Assets/_Game/Art/MonsterSources/Imp.fbx",
                "Assets/_Game/Art/MonsterSources/T_Imp_BaseColor_1.png",
                "Assets/_Game/Resources/Art/Monsters/Monster0.prefab",
                "Assets/_Game/Resources/Art/Pets/Pet0.prefab",
                "Assets/_Game/Resources/Art/Bosses/Boss1.prefab"
            };
            foreach (string path in paths)
                Debug.Log("DIAG guid " + path + " = " + AssetDatabase.AssetPathToGUID(path));

            Dump("Assets/_Game/Resources/Art/Monsters/Monster0.prefab");
            Dump("Assets/_Game/Resources/Art/Monsters/Monster1.prefab");
            Dump("Assets/_Game/Resources/Art/Pets/Pet0.prefab");
            Dump("Assets/_Game/Resources/Art/Pets/Pet1.prefab");
            Dump("Assets/_Game/Resources/Art/Bosses/Boss1.prefab");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Dump(string path)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null) { Debug.Log("DIAG missing " + path); return; }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var skinned = renderer as SkinnedMeshRenderer;
                string mesh = skinned != null
                    ? (skinned.sharedMesh ? skinned.sharedMesh.name : "<null>")
                    : renderer.GetType().Name;
                Debug.Log("DIAG " + path + " renderer=" + renderer.name + " mesh=" + mesh);
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null) { Debug.Log("DIAG   mat=<null>"); continue; }
                    Debug.Log("DIAG   mat=" + material.name +
                              " shader=" + (material.shader ? material.shader.name : "<null>") +
                              " tex=" + (material.mainTexture ? material.mainTexture.name : "<null>") +
                              " color=" + material.color);
                }
            }
        }
    }
}
