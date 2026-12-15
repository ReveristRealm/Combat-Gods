using UnityEngine;
using UnityEditor;
using CombatGods;

public static class ConfigureOblivionPickup
{
    public static object Build()
    {
        const string path = "Assets/Game/Player/Resources/OblivionStand.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return "Pickup already exists";
        var visual = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Oblivion/OblivionKeyblade.prefab");
        var root = new GameObject("OblivionStand");
        try
        {
            var stand = root.AddComponent<WeaponStand>();
            var data = new SerializedObject(stand);
            data.FindProperty("weapon").enumValueIndex = (int)PlayerWeapons.Weapon.Oblivion;
            data.FindProperty("heavyMesh").objectReferenceValue = visual.GetComponent<MeshFilter>().sharedMesh;
            var materials = visual.GetComponent<MeshRenderer>().sharedMaterials;
            var array = data.FindProperty("displayMaterials"); array.arraySize = materials.Length;
            for (int i = 0; i < materials.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
            return new { prefab = path, materials = materials.Length, weapon = stand.WeaponKind.ToString() };
        }
        finally { Object.DestroyImmediate(root); }
    }
}
