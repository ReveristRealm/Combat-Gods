using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Keeps the arenas required now that the inner invisible walls are open. Two barriers follow the ground
    /// along the borders the route crosses, and each one drops for good once its arena is won:
    /// - Across the Mossgate meadow level with the shrine court's north gate, until the shrine arena's exit
    ///   gate opens: from spawn you can roam the meadow and reach the arena, and nothing beyond it.
    /// - The ruins' north border into Frostveil Pass, until the ruins arena's exit gate (the Stone Door) opens.
    /// The Frostveil barrier is a visible ice wall; the meadow one is invisible but says why when you reach it.
    /// Runs at play time; no scene changes. Delete this file to remove both barriers.
    /// </summary>
    public sealed class ProgressionGates : MonoBehaviour
    {
        private sealed class Gate
        {
            public string Name, SealScene, SealName, Message, Terrain;
            public bool AlongNorthEdge = true;
            public float LineZ = float.NaN;          // a fixed line instead of the terrain's north edge
            public float GapFrom, GapTo;             // an x range left open (the shrine court has its own gate)
            public float Margin = 36f;
            public bool Visible;
            public GameObject Built;
            public ShrineArenaSeal Seal;
            public bool Open;
            public float NextMessage;
        }

        private static ProgressionGates instance;
        private readonly List<Gate> gates = new List<Gate>();
        private Material ice;
        private ExplorerPlayer player;
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance)
                return;
            var host = new GameObject("Progression Gates");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<ProgressionGates>();
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (mode == LoadSceneMode.Single && instance) instance.ResetGates();
            };
        }

        private void Awake() => ResetGates();

        private void ResetGates()
        {
            foreach (Gate g in gates)
                if (g.Built) Destroy(g.Built);
            gates.Clear();
            gates.Add(new Gate
            {
                Name = "Mossgate Pass Barrier", Terrain = "Mossgate Terrain",
                SealScene = "MossgateShrine", SealName = "Arena Entry",
                // Level with the shrine court's north (Mountain Pass) gate, so the only way on is through
                // the arena. The court itself (x -10..10) is closed by its own walls and gate.
                LineZ = 45.6f, GapFrom = -10.6f, GapTo = 10.6f,
                Message = "<b>The pass is sealed.</b>\nThe way to Brookmill opens when the shrine's guardian falls.",
            });
            gates.Add(new Gate
            {
                Name = "Frostveil Barrier", Terrain = "Ruins Terrain",
                SealScene = "AutumnRuins", SealName = "Ruins Arena Entry", Visible = true,
                Message = "<b>Winter's ice bars the way.</b>\nIt breaks when the ruins' guardian falls and the Stone Door opens.",
            });
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.5f;
                foreach (Gate g in gates)
                    Tick(g);
            }
            Warn();
        }

        private void Tick(Gate g)
        {
            if (g.Open)
                return;
            if (!g.Seal)
                g.Seal = FindSeal(g.SealScene, g.SealName);
            if (g.Seal && IsWon(g.Seal))
            {
                g.Open = true;
                if (g.Built) Destroy(g.Built);
                return;
            }
            if (!g.Built)
                g.Built = Build(g);
        }

        /// <summary>The arena is won once its exit gate has been opened (it only opens on the boss's death).</summary>
        private static bool IsWon(ShrineArenaSeal seal)
        {
            GameObject[] exits = seal.ExitGates;
            return exits.Length > 0 && exits[0] && !exits[0].activeSelf;
        }

        private GameObject Build(Gate g)
        {
            Terrain terrain = NewAreaSetup.FindTerrain(g.Terrain);
            if (!terrain || !terrain.gameObject.activeInHierarchy)
                return null;
            if (g.Visible && !ice)
                ice = FindIce();

            Vector3 min = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            float z = float.IsNaN(g.LineZ) ? min.z + size.z - 0.6f : g.LineZ; // just inside the north edge, or a set line
            float x0 = min.x - g.Margin, x1 = min.x + size.x + g.Margin;

            var root = new GameObject(g.Name);
            SceneManager.MoveGameObjectToScene(root, terrain.gameObject.scene);
            // One or two runs (either side of the gap), each cut into pieces of at most 3 m that overlap the gap
            // edges a little, so nothing slips between the last piece and the court walls.
            var runs = new List<Vector2>();
            if (g.GapTo > g.GapFrom)
            {
                runs.Add(new Vector2(x0, g.GapFrom + 0.6f));
                runs.Add(new Vector2(g.GapTo - 0.6f, x1));
            }
            else
            {
                runs.Add(new Vector2(x0, x1));
            }
            foreach (Vector2 run in runs)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt((run.y - run.x) / 3f));
                float piece = (run.y - run.x) / count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = new Vector3(run.x + piece * (i + 0.5f), 0f, z);
                    // Terrain height only: a ray could land on a mountain or tree top and leave a gap below.
                    float ground = float.NegativeInfinity;
                    foreach (Terrain t in Terrain.activeTerrains)
                    {
                        Vector3 tp = t.transform.position, ts = t.terrainData.size;
                        if (at.x >= tp.x && at.x <= tp.x + ts.x && at.z >= tp.z && at.z <= tp.z + ts.z)
                            ground = Mathf.Max(ground, t.SampleHeight(at) + tp.y);
                    }
                    if (float.IsNegativeInfinity(ground))
                        continue; // no ground here, nothing to walk on
                    GameObject wall = g.Visible ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject("Barrier", typeof(BoxCollider));
                    wall.name = g.Name + " Piece";
                    wall.transform.SetParent(root.transform, false);
                    wall.transform.position = new Vector3(at.x, ground + (g.Visible ? 1.5f : 3f), at.z);
                    wall.transform.localScale = g.Visible ? new Vector3(piece + 0.3f, 6f, 0.8f) : new Vector3(piece + 0.3f, 14f, 1f);
                    if (g.Visible && ice)
                        wall.GetComponent<Renderer>().sharedMaterial = ice;
                }
            }
            return root;
        }

        private void Warn()
        {
            if (!player || !player.isActiveAndEnabled)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return;
            Vector3 p = player.transform.position;
            foreach (Gate g in gates)
            {
                if (g.Open || !g.Built || Time.unscaledTime < g.NextMessage)
                    continue;
                foreach (Transform piece in g.Built.transform)
                {
                    Vector3 d = piece.position - p;
                    d.y = 0f;
                    if (d.sqrMagnitude < 9f)
                    {
                        InteractPrompt.ShowMessage(g.Message, 4f);
                        g.NextMessage = Time.unscaledTime + 12f;
                        break;
                    }
                }
            }
        }

        private static ShrineArenaSeal FindSeal(string sceneName, string name)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (ShrineArenaSeal seal in root.GetComponentsInChildren<ShrineArenaSeal>(true))
                    if (seal.name == name)
                        return seal;
            return null;
        }

        // The Frostveil arena's ice uses the pass's own material; borrow it from any renderer that has it.
        private static Material FindIce()
        {
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("Frost Ice"))
                    return r.sharedMaterial;
            var extras = Resources.Load<GameObject>("NewAreaExtras");
            if (extras)
            {
                var field = typeof(NewAreaExtras).GetField("iceMaterial", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (field?.GetValue(extras.GetComponent<NewAreaExtras>()) is Material m) return m;
            }
            return null;
        }
    }
}
