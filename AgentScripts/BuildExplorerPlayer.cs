using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using CombatGods;

public static class BuildExplorerPlayer
{
    static AnimationClip Clip(string name)
    {
        return AssetDatabase.FindAssets(name+" t:GameObject",new[]{"Assets/RPG Tiny Hero Duo/Animation"})
            .Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>().First(c=>c.name==name);
    }
    public static string Build()
    {
        const string folder="Assets/Game/Player";
        if(System.IO.File.Exists(folder+"/ExplorerPlayer.prefab"))throw new System.InvalidOperationException("Player prefab already exists.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.isDirty)throw new System.InvalidOperationException("Scene has unsaved edits.");
        System.IO.File.Copy(scene.path,System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CombatGods_BeforeExplorer_"+System.DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity"));
        var controller=AnimatorController.CreateAnimatorControllerAtPath(folder+"/ExplorerLocomotion.controller");
        controller.AddParameter("Speed",AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded",AnimatorControllerParameterType.Bool);
        var sm=controller.layers[0].stateMachine;
        var locomotion=sm.AddState("Locomotion");sm.defaultState=locomotion;
        var tree=new BlendTree{name="In Place Locomotion",blendParameter="Speed",useAutomaticThresholds=false};
        AssetDatabase.AddObjectToAsset(tree,controller);
        tree.AddChild(Clip("Idle_Normal_SwordAndShield"),0);
        tree.AddChild(Clip("MoveFWD_Normal_InPlace_SwordAndShield"),2.5f);
        tree.AddChild(Clip("SprintFWD_Battle_InPlace_SwordAndShield"),5);
        locomotion.motion=tree;
        var start=sm.AddState("Jump Start");start.motion=Clip("JumpStart_Normal_InPlace_SwordAndShield");
        var air=sm.AddState("Jump Air");air.motion=Clip("JumpAir_Normal_InPlace_SwordAndShield");
        var land=sm.AddState("Jump Land");land.motion=Clip("JumpEnd_Normal_InPlace_SwordAndShield");
        var takeoff=locomotion.AddTransition(start);takeoff.hasExitTime=false;takeoff.duration=.08f;takeoff.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
        var rise=start.AddTransition(air);rise.hasExitTime=true;rise.exitTime=.9f;rise.duration=.05f;
        foreach(var state in new[]{start,air}) {var tr=state.AddTransition(land);tr.hasExitTime=false;tr.duration=.07f;tr.AddCondition(AnimatorConditionMode.If,0,"Grounded");}
        var finish=land.AddTransition(locomotion);finish.hasExitTime=true;finish.exitTime=.75f;finish.duration=.1f;
        var fall=land.AddTransition(air);fall.hasExitTime=false;fall.duration=.05f;fall.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
        var old=GameObject.Find("Tiny Hero PBR - Visual Comparison");
        var spawnPosition=old.transform.position+Vector3.up*.4f;
        var root=new GameObject("ExplorerPlayer");
        var cc=root.AddComponent<CharacterController>();cc.height=1.55f;cc.radius=.3f;cc.center=new Vector3(0,.775f,0);cc.stepOffset=.25f;cc.slopeLimit=45;cc.skinWidth=.035f;cc.minMoveDistance=0;
        var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RPG Tiny Hero Duo/Prefab/MaleCharacterPBR.prefab"));
        model.transform.SetParent(root.transform,false);
        var animator=model.GetComponentInChildren<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        var original=old.GetComponentInChildren<Renderer>().sharedMaterial;
        var material=new Material(original);AssetDatabase.CreateAsset(material,folder+"/HeroPBR.mat");
        foreach(var renderer in model.GetComponentsInChildren<Renderer>(true)){renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>material).ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);}
        var player=root.AddComponent<ExplorerPlayer>();player.animator=animator;player.visual=model.transform;
        var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/ExplorerPlayer.prefab");
        Object.DestroyImmediate(root);
        var spawn=new GameObject("PlayerSpawnPoint");spawn.transform.position=spawnPosition;
        spawn.transform.rotation=Quaternion.Euler(0,Camera.main.transform.eulerAngles.y,0);
        var point=spawn.AddComponent<PlayerSpawnPoint>();point.playerPrefab=prefab.GetComponent<ExplorerPlayer>();point.sceneCamera=Camera.main;
        // Save a reusable marker without a reference to this particular scene's camera.
        point.sceneCamera=null;
        PrefabUtility.SaveAsPrefabAsset(spawn,folder+"/PlayerSpawnPoint.prefab");
        point.sceneCamera=Camera.main;
        Object.DestroyImmediate(old);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "Created player, spawn prefab, animator and material; configured "+scene.path;
    }
}
