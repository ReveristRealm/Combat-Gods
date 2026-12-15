using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CombatGods;
using UnityEngine;
using Object = UnityEngine.Object;

// Play Mode checks, intentionally outside Assets. Never compiled into the game.
public static class VerifyOblivionIntegration
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool ok, string name, List<string> passed)
    { if (!ok) throw new Exception(name); passed.Add(name); }
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var passed = new List<string>();
        var player = Object.FindAnyObjectByType<ExplorerPlayer>();
        var combat = player.GetComponent<PlayerCombat>();
        var health = player.GetComponent<Health>();
        foreach (var story in Object.FindObjectsByType<MossgateStory>())
            typeof(MossgateStory).GetMethod("DismissOpening", Private).Invoke(story, null);
        var stands = Object.FindObjectsByType<WeaponStand>();
        var oblivion = stands.Single(s => s.WeaponKind == PlayerWeapons.Weapon.Oblivion);
        var great = stands.Single(s => s.WeaponKind == PlayerWeapons.Weapon.GreatBlade);
        Check(oblivion.gameObject.scene.name == "StagcrownHeights" && oblivion.transform.parent.name == "Stagcrown Summit" && great.gameObject.scene.name == "BrookmillVillage", "Oblivion at summit; Great Blade remains in village", passed);
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;player.transform.position = oblivion.transform.position + Vector3.up * .15f;controller.enabled = true;
        var sword = player.GetComponentsInChildren<MeshFilter>().First(f => f.transform.parent && f.transform.parent.name == "weapon_r");
        var original = sword.sharedMesh;var materials = sword.GetComponent<MeshRenderer>().sharedMaterials;var scale = sword.transform.localScale;
        Check(!PlayerWeapons.TryEquip(PlayerWeapons.Weapon.Oblivion), "Unowned weapon rejected", passed);
        oblivion.Interact(player);
        Check(PlayerWeapons.HasOblivion && PlayerWeapons.Equipped == PlayerWeapons.Weapon.Oblivion, "Oblivion pickup equips weapon", passed);
        Check(!oblivion.CanInteract && !oblivion.transform.Find("Oblivion Display").gameObject.activeSelf, "Collected pickup hidden and cannot be repeated", passed);
        int version=PlayerWeapons.Version;oblivion.Interact(player);
        Check(version==PlayerWeapons.Version, "Repeated pickup has no effect", passed);
        Check(Mathf.Approximately(combat.WeaponDamage,1.3f) && combat.WeaponSpeed==1 && Mathf.Approximately(combat.range+combat.WeaponReach,2.4f), "Oblivion damage, speed and reach", passed);
        Check(sword.sharedMesh.name=="OblivionKeybladeMesh" && sword.GetComponent<MeshRenderer>().sharedMaterials.Length==4, "Oblivion mesh and four materials applied", passed);
        Check(PlayerWeapons.InventoryCount==2 && PlayerWeapons.InventoryWeapon(1)==PlayerWeapons.Weapon.Oblivion, "Oblivion-first inventory indexing", passed);
        var targetObject=new GameObject("Oblivion verification target");
        try
        {
            var target=targetObject.AddComponent<Health>();target.maxHealth=1000;target.ResetHealth();
            var damage=typeof(PlayerCombat).GetMethod("ApplyPlayerDamage",Private);
            foreach(var swing in combat.combo)
            {
                float before=target.Current;damage.Invoke(combat,new object[]{target,swing.damage});
                Check(Mathf.Abs(before-target.Current-swing.damage*1.3f)<.001f,"Combo damage " + (swing.damage*1.3f),passed);
            }
            target.armor=2;float armoredBefore=target.Current;
            damage.Invoke(combat,new object[]{target,12f});
            Check(Mathf.Abs(armoredBefore-target.Current-7.8f)<.001f,"Enemy armor still applied",passed);
            target.Blocker=(amount,origin)=>true;float blockedBefore=target.Current;
            damage.Invoke(combat,new object[]{target,12f});
            Check(target.Current==blockedBefore,"Enemy block still applied",passed);
        }
        finally { Object.Destroy(targetObject); }
        great.Interact(player);
        Check(PlayerWeapons.GreatBladeEquipped && combat.WeaponDamage==1.5f && combat.WeaponSpeed==.75f && combat.WeaponReach==.5f,"Great Blade remains functional",passed);
        Check(sword.GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(materials),"Great Blade restores original materials",passed);
        Check(PlayerWeapons.InventoryCount==3 && PlayerWeapons.InventoryWeapon(2)==PlayerWeapons.Weapon.Oblivion,"All three inventory rows",passed);
        Check(PlayerWeapons.TryEquip(PlayerWeapons.Weapon.KnightSword) && sword.sharedMesh==original && sword.transform.localScale==scale && sword.GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(materials),"Starter mesh, scale and materials restored",passed);
        PlayerWeapons.TryEquip(PlayerWeapons.Weapon.Oblivion);
        typeof(PlayerCombat).GetMethod("BeginSwing",Private).Invoke(combat,new object[]{0});
        Check(!PlayerWeapons.TryEquip(PlayerWeapons.Weapon.GreatBlade) && combat.WeaponDamage==1.3f,"Weapon switches rejected mid-swing",passed);
        typeof(PlayerCombat).GetMethod("Ready",Private).Invoke(combat,null);
        float timeScale=Time.timeScale;Time.timeScale=0;
        try { Check(!PlayerWeapons.TryEquip(PlayerWeapons.Weapon.KnightSword),"Weapon switching blocked while paused",passed); }
        finally {Time.timeScale=timeScale;}
        var hud=Object.FindAnyObjectByType<FishingHUD>();
        typeof(FishingHUD).GetField("inventoryOpen",Private).SetValue(hud,true);
        typeof(FishingHUD).GetMethod("UpdateInventory",Private).Invoke(hud,null);
        var text=(TMPro.TMP_Text)typeof(FishingHUD).GetField("inventoryItems",Private).GetValue(hud);
        Check(text.text.Contains("Oblivion") && text.text.Contains("Knight Sword") && text.text.Contains("Great Blade"),"Inventory UI renders all weapons",passed);
        typeof(FishingHUD).GetField("inventoryOpen",Private).SetValue(hud,false);
        health.TakeDamage(100000,player.transform.position-player.transform.forward);
        Check(health.IsDead && !PlayerWeapons.TryEquip(PlayerWeapons.Weapon.KnightSword),"Dead player cannot switch weapons",passed);
        await Task.Delay(4000);
        Check(!health.IsDead && PlayerWeapons.Equipped==PlayerWeapons.Weapon.Oblivion && combat.WeaponDamage==1.3f && sword.sharedMesh.name=="OblivionKeybladeMesh","Respawn retains equipped Oblivion",passed);
        return new { passed=passed.Count, checks=passed.ToArray() };
    }
}
