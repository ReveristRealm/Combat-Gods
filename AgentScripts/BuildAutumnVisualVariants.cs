using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class BuildAutumnVisualVariants
{
    public static string Build()
    {
        const string source = "Assets/MeadowCharacterComparison/MeadowCharacterComparison.unity";
        const string root = "Assets/AutumnVisualTests";
        if (AssetDatabase.IsValidFolder(root)) throw new System.InvalidOperationException("Visual tests already exist.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new System.InvalidOperationException("Unsaved scene changes.");
        AssetDatabase.CreateFolder("Assets", "AutumnVisualTests");
        var names = new[]{"A_BalancedAutumn", "B_SoftStorybook", "C_WarmAdventure"};
        var results = new System.Collections.Generic.List<string>();
        for(int k=0;k<3;k++)
        {
            var folder = root + "/" + names[k];
            AssetDatabase.CreateFolder(root,names[k]);
            AssetDatabase.CopyAsset(source, folder + "/" + names[k] + ".unity");
            var scene = EditorSceneManager.OpenScene(folder + "/" + names[k] + ".unity", OpenSceneMode.Single);
            var hero = GameObject.Find("Tiny Hero PBR - Visual Comparison");
            var position = hero.transform.position;
            var sun = Object.FindObjectsByType<Light>().First(l=>l.type==LightType.Directional);
            sun.color = k==2 ? new Color(1,.88f,.69f) : k==1 ? new Color(1,.95f,.86f) : new Color(1,.92f,.79f);
            sun.intensity = new[]{2.15f,1.8f,2.4f}[k];
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = new[]{.8f,.68f,.85f}[k];
            RenderSettings.ambientLight = k==2 ? new Color(.72f,.71f,.78f) : new Color(.76f,.76f,.79f);
            foreach(var volume in Object.FindObjectsByType<Volume>())
            {
                if(!volume.sharedProfile) continue;
                string pp = folder + "/" + volume.name.Replace(" ","_") + ".asset";
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(volume.sharedProfile),pp);
                volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(pp);
                if(!volume.isGlobal) continue;
                var profile = volume.sharedProfile;
                if(profile.TryGet<ColorAdjustments>(out var color)) {color.saturation.Override(new[]{-8f,-14f,-4f}[k]);color.contrast.Override(new[]{0f,-5f,2f}[k]);color.postExposure.Override(new[]{.25f,.35f,.15f}[k]);}
                if(profile.TryGet<Bloom>(out var bloom)) {bloom.intensity.Override(k==1?.035f:.06f);bloom.threshold.Override(1.1f);bloom.tint.Override(new Color(1,.96f,.9f));}
                if(profile.TryGet<Vignette>(out var vignette)) {vignette.color.Override(new Color(.08f,.08f,.09f));vignette.intensity.Override(k==1?.10f:.16f);}
                if(profile.TryGet<ShadowsMidtonesHighlights>(out var smh)) smh.shadows.Override(new Vector4(1,1,1,0));
                if(profile.TryGet<LiftGammaGain>(out var lgg)) lgg.gamma.Override(new Vector4(1,1,1,0));
                foreach(var component in profile.components) EditorUtility.SetDirty(component);
                EditorUtility.SetDirty(profile);
            }
            var copies = new System.Collections.Generic.Dictionary<Material,Material>();
            foreach(var renderer in Object.FindObjectsByType<Renderer>())
            {
                bool isHero = renderer.transform.IsChildOf(hero.transform);
                if(!isHero && Vector3.Distance(renderer.bounds.ClosestPoint(position), position)>25) continue;
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    var original=slots[i];
                    if(!original || (!isHero && !original.shader.name.StartsWith("ANGRYMESH/Stylized Pack/")) || original.shader.name.Contains("VFX")) continue;
                    if(!copies.TryGetValue(original,out var m))
                    {
                        m=new Material(original);
                        if(isHero) {m.SetFloat("_Smoothness", k==1?.15f:.22f);}
                        else
                        {
                            if(m.HasProperty("_BaseSmoothnessMax")) m.SetFloat("_BaseSmoothnessMax",Mathf.Min(m.GetFloat("_BaseSmoothnessMax"),k==1?.35f:.55f));
                            if(m.HasProperty("_BaseNormalIntensity")) m.SetFloat("_BaseNormalIntensity",m.GetFloat("_BaseNormalIntensity")*(k==1?.65f:.85f));
                        }
                        AssetDatabase.CreateAsset(m,AssetDatabase.GenerateUniqueAssetPath(folder+"/"+original.name+".mat"));copies.Add(original,m);
                    }
                    slots[i]=m;
                }
                renderer.sharedMaterials=slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            foreach(var terrain in Terrain.activeTerrains)
            {
                var data=Object.Instantiate(terrain.terrainData);
                AssetDatabase.CreateAsset(data,folder+"/"+terrain.name+"_LocalGrass.asset");
                terrain.terrainData=data;
                var collider=terrain.GetComponent<TerrainCollider>();if(collider)collider.terrainData=data;
                var local=position-terrain.transform.position;
                int cx=Mathf.RoundToInt(local.x/data.size.x*data.detailWidth),cy=Mathf.RoundToInt(local.z/data.size.z*data.detailHeight);
                float radius=k==1?4.5f:3.5f;
                int rx=Mathf.CeilToInt(radius/data.size.x*data.detailWidth),ry=Mathf.CeilToInt(radius/data.size.z*data.detailHeight);
                int x0=Mathf.Clamp(cx-rx,0,data.detailWidth-1),y0=Mathf.Clamp(cy-ry,0,data.detailHeight-1);
                int w=Mathf.Min(rx*2+1,data.detailWidth-x0),h=Mathf.Min(ry*2+1,data.detailHeight-y0);
                for(int layer=0;layer<data.detailPrototypes.Length;layer++)
                {
                    var density=data.GetDetailLayer(x0,y0,w,h,layer);
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                    {
                        float dx=(x+x0-cx)*data.size.x/data.detailWidth,dz=(y+y0-cy)*data.size.z/data.detailHeight;
                        float blend=Mathf.SmoothStep(0,1,Mathf.Sqrt(dx*dx+dz*dz)/radius);
                        density[y,x]=Mathf.RoundToInt(density[y,x]*Mathf.Lerp(k==1?.25f:.45f,1,blend));
                    }
                    data.SetDetailLayer(x0,y0,layer,density);
                }
                EditorUtility.SetDirty(data);
            }
            EditorSceneManager.SaveScene(scene);
            results.Add(names[k]+": "+copies.Count+" isolated materials");
        }
        AssetDatabase.SaveAssets();
        return string.Join("; ",results);
    }
}
