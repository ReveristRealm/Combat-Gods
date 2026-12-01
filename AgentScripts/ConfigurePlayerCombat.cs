using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using CombatGods;

public static class ConfigurePlayerCombat
{
    static AnimationClip Clip(string name) => AssetDatabase.FindAssets("t:GameObject",new[]{"Assets/RPG Tiny Hero Duo/Animation"})
        .Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>().First(c=>c.name==name);
    public static string Configure()
    {
        const string path="Assets/Game/Player/ExplorerLocomotion.controller";
        const string prefabPath="Assets/Game/Player/ExplorerPlayer.prefab";
        var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if(c.layers.Any(l=>l.name=="Player Combat")) throw new System.InvalidOperationException("Already configured.");
        string backup=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CombatGods_CombatBackup_"+System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        System.IO.Directory.CreateDirectory(backup);
        System.IO.File.Copy(path,System.IO.Path.Combine(backup,"ExplorerLocomotion.controller"));
        System.IO.File.Copy(prefabPath,System.IO.Path.Combine(backup,"ExplorerPlayer.prefab"));
        c.AddLayer("Player Combat");
        var layers=c.layers;var l=layers[layers.Length-1];l.defaultWeight=0;l.blendingMode=AnimatorLayerBlendingMode.Override;c.layers=layers;
        var names=new[]{"Attack01_SwordAndShiled","Attack02_SwordAndShiled","Attack03_SwordAndShiled","Attack04_SwordAndShiled","GetHit01_SwordAndShield","Defend_SwordAndShield","DefendHit_SwordAndShield","Die01_SwordAndShield"};
        var states=new[]{"Sword 1","Sword 2","Sword 3","Sword 4","Player Hit","Defend","Defend Hit","Player Death"};
        var clips=names.Select(Clip).ToArray();
        for(int i=0;i<states.Length;i++) {var s=l.stateMachine.AddState(states[i]);s.motion=clips[i];s.timeParameter=states[i]+" Time";c.AddParameter(s.timeParameter,AnimatorControllerParameterType.Float);s.timeParameterActive=true;s.speed=0;}
        EditorUtility.SetDirty(c);
        var root=PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var combat=root.AddComponent<PlayerCombat>();
            combat.combo=Enumerable.Range(0,4).Select(i=>new PlayerCombat.Swing{clip=clips[i],damage=new[]{12f,14f,16f,22f}[i],hitStart=new[]{.22f,.25f,.28f,.3f}[i],hitEnd=new[]{.5f,.53f,.56f,.62f}[i]}).ToArray();
            combat.hitReaction=clips[4];combat.defend=clips[5];combat.defendHit=clips[6];combat.death=clips[7];
            PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();return "Configured eight original clips on Player Combat layer; backup: "+backup;
    }
}
