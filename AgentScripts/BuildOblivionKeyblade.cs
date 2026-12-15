using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Authoring only: run with Unity Pipeline script run, entry BuildOblivionKeyblade.Build.
// Adds only new assets; does not replace the player's sword or edit a scene.
public static class BuildOblivionKeyblade
{
    const string Folder = "Assets/Game/Weapons/Oblivion";
    static readonly List<Vector3> vertices = new List<Vector3>();
    static readonly List<Vector2> uv = new List<Vector2>();
    static readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

    static void Tri(Vector3 a, Vector3 b, Vector3 c, int material)
    {
        int n = vertices.Count;
        vertices.AddRange(new[] { a, b, c });
        uv.AddRange(new[] { new Vector2(a.x, a.y), new Vector2(b.x, b.y), new Vector2(c.x, c.y) });
        triangles[material].AddRange(new[] { n, n + 1, n + 2 });
    }
    static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int mat)
    { Tri(a,b,c,mat); Tri(a,c,d,mat); }
    static Vector3 V(Vector2 p, float z) => new Vector3(p.x, p.y, z);
    static float Cross(Vector2 a, Vector2 b) => a.x*b.y-a.y*b.x;
    static Vector2[] Points(params float[] xy)
    { var p = new Vector2[xy.Length / 2]; for(int i=0;i<p.Length;i++) p[i]=new Vector2(xy[i*2],xy[i*2+1]); return p; }

    // Ear-clipped faces support the concave wing and crown silhouettes. Separate
    // front/back bevel strips keep real thickness and readable edges on both sides.
    static void Plate(Vector2[] outline, float depth, int face=0, int edge=1, float bevel=.008f, float z=0)
    {
        var p = outline.ToArray();
        float area=0; for(int i=0;i<p.Length;i++) area+=Cross(p[i],p[(i+1)%p.Length]);
        if(area<0) Array.Reverse(p);
        Vector2 center=p.Aggregate(Vector2.zero,(a,b)=>a+b)/p.Length;
        var inset=p.Select(a=>Vector2.MoveTowards(a,center,bevel)).ToArray();
        var indices=Enumerable.Range(0,p.Length).ToList();
        int safety=0;
        while(indices.Count>2 && safety++<1000)
        {
            bool found=false;
            for(int k=0;k<indices.Count;k++)
            {
                int a=indices[(k+indices.Count-1)%indices.Count],b=indices[k],c=indices[(k+1)%indices.Count];
                if(Cross(inset[b]-inset[a],inset[c]-inset[b])<=0) continue;
                bool inside=indices.Any(j=>j!=a&&j!=b&&j!=c&&Cross(inset[b]-inset[a],inset[j]-inset[a])>=0&&Cross(inset[c]-inset[b],inset[j]-inset[b])>=0&&Cross(inset[a]-inset[c],inset[j]-inset[c])>=0);
                if(inside) continue;
                Tri(V(inset[a],z+depth/2),V(inset[b],z+depth/2),V(inset[c],z+depth/2),face);
                Tri(V(inset[c],z-depth/2),V(inset[b],z-depth/2),V(inset[a],z-depth/2),face);
                indices.RemoveAt(k);found=true;break;
            }
            if(!found) throw new InvalidOperationException("Could not triangulate silhouette");
        }
        for(int i=0;i<p.Length;i++)
        {
            int j=(i+1)%p.Length;
            Quad(V(p[i],z),V(p[j],z),V(inset[j],z+depth/2),V(inset[i],z+depth/2),edge);
            Quad(V(p[j],z),V(p[i],z),V(inset[i],z-depth/2),V(inset[j],z-depth/2),edge);
        }
    }

    static void Ring(Vector2[] outer, Vector2[] inner, float depth, int face=0, int edge=1)
    {
        // Rings are assembled from bevelled quadrilateral plates: real open holes.
        for(int i=0;i<outer.Length;i++)
        { int j=(i+1)%outer.Length; Plate(new[]{outer[i],outer[j],inner[j],inner[i]},depth,face,edge,.003f); }
    }
    static Vector2[] Diamond(float x,float y,float w,float h) => Points(x,y-h,x+w,y,x,y+h,x-w,y);
    static void ChainLink(float x,float y,bool turned)
    {
        int n=12;
        var o=new Vector2[n];var inside=new Vector2[n];
        for(int i=0;i<n;i++) {float a=i*Mathf.PI*2/n;o[i]=new Vector2(x+Mathf.Cos(a)*(turned?.012f:.028f),y+Mathf.Sin(a)*.042f);inside[i]=new Vector2(x+Mathf.Cos(a)*(turned?.004f:.018f),y+Mathf.Sin(a)*.03f);}
        Ring(o,inside,.022f,1,1);
    }
    static Material Material(string name,Color color,float metal,float smooth)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
        m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);
        AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
    }

    public static object Build()
    {
        if(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/OblivionKeyblade.prefab"))
            throw new InvalidOperationException("Oblivion already exists; refusing to overwrite it.");
        Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        vertices.Clear();uv.Clear();foreach(var t in triangles)t.Clear();
        // Open, chain-like shaft with pointed outer rails and four diamond openings.
        Plate(Points(-.105f,.22f,-.075f,.35f,-.075f,1.25f,0,1.48f,-.14f,1.34f,-.15f,.40f),.07f);
        Plate(Points(.105f,.22f,.15f,.40f,.14f,1.34f,0,1.48f,.075f,1.25f,.075f,.35f),.07f);
        for(int i=0;i<4;i++)
            Ring(Diamond(0,.43f+i*.235f,.12f,.15f),Diamond(0,.43f+i*.235f,.055f,.09f),.085f,0,1);
        // Gothic key bit, with a forked crown and jagged lower edge.
        Plate(Points(.12f,1.02f,.21f,1.04f,.23f,.99f,.28f,1.09f,.32f,1.045f,.36f,1.16f,.41f,1.11f,.45f,1.36f,.39f,1.32f,.36f,1.45f,.31f,1.35f,.26f,1.44f,.23f,1.33f,.14f,1.35f),.085f);
        Plate(Points(.18f,1.21f,.26f,1.27f,.33f,1.22f,.28f,1.16f,.23f,1.16f),.089f,2,2,.005f);
        // Guard enclosing the hand, pointed at the pommel and flared at the top.
        Ring(Points(0,-.25f,.19f,-.13f,.24f,.15f,.12f,.28f,0,.23f,-.12f,.28f,-.24f,.15f,-.19f,-.13f),
             Points(0,-.18f,.12f,-.10f,.15f,.12f,.09f,.18f,0,.17f,-.09f,.18f,-.15f,.12f,-.12f,-.10f),.075f,0,1);
        // Black feather / bat-wing silhouettes sweeping out from the guard.
        var wing=Points(.08f,.18f,.17f,.32f,.29f,.40f,.25f,.27f,.37f,.31f,.29f,.20f,.38f,.20f,.28f,.10f,.32f,.07f,.19f,.045f);
        Plate(wing,.085f);Plate(wing.Select(p=>new Vector2(-p.x,p.y)).ToArray(),.085f);
        // Grip centered on the existing right-hand sword pivot.
        Plate(Points(-.037f,-.17f,.037f,-.17f,.037f,.16f,-.037f,.16f),.078f,3,0,.005f);
        for(int i=0;i<7;i++)
        { float y=-.14f+i*.041f;Plate(Points(-.039f,y,.039f,y+.012f,.039f,y+.022f,-.039f,y+.010f),.083f,0,0,.001f); }
        Plate(Diamond(0,.22f,.07f,.085f),.12f,1,1);
        Plate(Diamond(0,.22f,.044f,.058f),.135f,2,1,.011f);
        Plate(Diamond(0,-.22f,.045f,.045f),.09f,1,0);
        // Alternating metal links and a black crown token, baked geometry (no physics).
        for(int i=0;i<6;i++) ChainLink(.015f*Mathf.Sin(i*.6f),-.285f-i*.058f,i%2==1);
        Plate(Points(-.08f,-.66f,-.09f,-.57f,-.035f,-.60f,0,-.55f,.035f,-.60f,.09f,-.57f,.08f,-.66f),.035f,0,1,.004f);
        var mesh=new Mesh{name="OblivionKeybladeMesh"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
        for(int i=0;i<4;i++)mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh,Folder+"/OblivionKeybladeMesh.asset");
        var materials=new[]{Material("Obsidian",new Color(.055f,.065f,.095f),.7f,.48f),Material("SilverEdges",new Color(.40f,.47f,.60f),.8f,.63f),Material("Amethyst",new Color(.30f,.08f,.60f),.4f,.72f),Material("DarkGrip",new Color(.055f,.025f,.075f),.05f,.25f)};
        materials[2].EnableKeyword("_EMISSION");materials[2].SetColor("_EmissionColor",new Color(.12f,.015f,.28f));
        var root=new GameObject("Oblivion Keyblade");
        try
        {
            root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterials=materials;
            PrefabUtility.SaveAsPrefabAsset(root,Folder+"/OblivionKeyblade.prefab");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
        File.WriteAllText(Folder+"/OblivionStats.json","{\n  \"displayName\": \"Oblivion\",\n  \"damageMultiplier\": 1.3,\n  \"attackSpeedMultiplier\": 1.0,\n  \"extraReach\": 0.3,\n  \"totalReachWithCurrentPlayer\": 2.4,\n  \"levelOneComboDamage\": [15.6, 18.2, 20.8, 28.6],\n  \"status\": \"Design data only; gameplay equip integration pending\"\n}\n");
        File.WriteAllText(Folder+"/README.txt","OBLIVION KEYBLADE - Combat Gods\n\nNew procedural, stylized 3D model inspired by the Kingdom Hearts Oblivion design.\nReference: https://www.khwiki.com/Oblivion\n\nOpen OblivionKeyblade.prefab to inspect the actual mesh. Four URP Lit materials.\nLocal +Y points along the blade; origin is the grip center, matching ExplorerPlayer's OHS03 socket.\nChain is static geometry, with no Rigidbody or collider to interfere with character movement.\n\nAgreed stats are recorded in OblivionStats.json (not loaded by gameplay yet):\n1.3x damage, 1.0x attack speed, +0.3 reach (2.4 total with the current player).\nUse the existing four attack animations.\n\nThis is a visual prefab, not a pickup. No scene, existing sword, player, inventory, or purchased package has been changed.\nThe existing PlayerSwordLook currently swaps only meshes, so equip integration must also swap all four materials and restore the original materials on unequip.\n\nReproducible geometry source: AgentScripts/BuildOblivionKeyblade.cs.\nThe builder refuses to overwrite an existing prefab.\n");
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        return new{prefab=Folder+"/OblivionKeyblade.prefab",vertexCount=mesh.vertexCount,triangles=mesh.triangles.Length/3,bounds=mesh.bounds.ToString(),materials=materials.Length};
    }

    public static object Preview()
    {
        // PreviewRenderUtility isolates model, lights and camera from the loaded game.
        var preview=new PreviewRenderUtility();
        try
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/OblivionKeyblade.prefab");
            preview.InstantiatePrefabInScene(prefab);
            var camera=preview.camera;camera.orthographic=true;camera.orthographicSize=1.20f;
            camera.transform.position=new Vector3(1.1f,.62f,-4);camera.transform.LookAt(new Vector3(.08f,.42f,0));
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.085f,.105f,.145f);
            camera.nearClipPlane=.01f;camera.farClipPlane=20;
            preview.lights[0].intensity=3.0f;preview.lights[0].transform.rotation=Quaternion.Euler(25,-25,0);
            preview.lights[1].intensity=1.8f;preview.lights[1].transform.rotation=Quaternion.Euler(330,45,0);
            preview.ambientColor=new Color(.4f,.4f,.45f);
            preview.BeginStaticPreview(new Rect(0,0,1700,2200));preview.Render(true);
            var tex=preview.EndStaticPreview();
            Directory.CreateDirectory("Screenshots");File.WriteAllBytes("Screenshots/OblivionKeyblade.png",tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return "Screenshots/OblivionKeyblade.png";
        }
        finally{preview.Cleanup();}
    }
}
