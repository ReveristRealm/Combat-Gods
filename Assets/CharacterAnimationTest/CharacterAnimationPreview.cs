using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed class CharacterAnimationPreview : MonoBehaviour
{
    public Animator character;
    public AnimationClip[] clips;
    public int SelectedIndex { get; private set; }
    public float PlaybackTime { get; private set; }
    public bool Finished { get; private set; }
    public bool paused;
    public bool repeat;
    PlayableGraph graph;
    AnimationClipPlayable playable;
    Vector2 scroll;
    string filter = "";
    Vector3 origin;
    Quaternion rotation;

    void Start()
    {
        origin = character.transform.position;
        rotation = character.transform.rotation;
        character.applyRootMotion = false;
        character.runtimeAnimatorController = null;
        SelectClip(0);
    }

    public void SelectClip(int index)
    {
        if (clips == null || clips.Length == 0 || !character) return;
        SelectedIndex = (index % clips.Length + clips.Length) % clips.Length;
        if (graph.IsValid()) graph.Destroy();
        character.transform.SetPositionAndRotation(origin, rotation);
        character.Rebind();
        graph = PlayableGraph.Create("Character animation preview");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        playable = AnimationClipPlayable.Create(graph, clips[SelectedIndex]);
        playable.SetApplyFootIK(false);
        AnimationPlayableOutput.Create(graph, "Character", character).SetSourcePlayable(playable);
        graph.Play();
        PlaybackTime = 0;
        Finished = false;
        paused = false;
        EvaluatePose();
    }

    void EvaluatePose()
    {
        // Stay just inside the end boundary so imported looping clips hold their final pose.
        double end = System.Math.Max(0, clips[SelectedIndex].length - 0.00001);
        playable.SetTime(System.Math.Min(PlaybackTime, end));
        graph.Evaluate(0);
    }

    public void Advance(float seconds)
    {
        if (!graph.IsValid() || paused || Finished) return;
        float length = clips[SelectedIndex].length;
        PlaybackTime += Mathf.Max(0, seconds);
        if (PlaybackTime >= length)
        {
            if (repeat && length > 0) PlaybackTime %= length;
            else { PlaybackTime = length; Finished = true; }
        }
        EvaluatePose();
    }

    void Update() { Advance(Time.unscaledDeltaTime); }
    void OnDisable() { if (graph.IsValid()) graph.Destroy(); }

    void OnGUI()
    {
        if (clips == null || clips.Length == 0) return;
        var e = Event.current;
        if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() != "Filter")
        {
            if (e.keyCode == KeyCode.RightArrow) { SelectClip(SelectedIndex + 1); e.Use(); }
            else if (e.keyCode == KeyCode.LeftArrow) { SelectClip(SelectedIndex - 1); e.Use(); }
            else if (e.keyCode == KeyCode.R) { SelectClip(SelectedIndex); e.Use(); }
            else if (e.keyCode == KeyCode.Space) { paused = !paused; e.Use(); }
        }
        float scale = Mathf.Clamp(Screen.height / 800f, 0.65f, 1.5f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, wordWrap = true };
        GUILayout.BeginArea(new Rect(12, 12, 500, Screen.height / scale - 24), GUI.skin.box);
        GUILayout.Label("CHARACTER ANIMATION TEST");
        GUILayout.Label(clips[SelectedIndex].name, new GUIStyle(GUI.skin.label) { wordWrap = true, fontStyle = FontStyle.Bold });
        GUILayout.Label($"{SelectedIndex + 1} / {clips.Length}   {PlaybackTime:F2} / {clips[SelectedIndex].length:F2}s   " + (Finished ? "Finished" : paused ? "Paused" : "Playing"));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Previous", buttonStyle, GUILayout.Height(44))) SelectClip(SelectedIndex - 1);
        if (GUILayout.Button("Restart [R]", buttonStyle, GUILayout.Height(44))) SelectClip(SelectedIndex);
        if (GUILayout.Button("Next", buttonStyle, GUILayout.Height(44))) SelectClip(SelectedIndex + 1);
        GUILayout.EndHorizontal();
        if (GUILayout.Button(paused ? "Resume [Space]" : "Pause [Space]", buttonStyle, GUILayout.Height(44))) paused = !paused;
        repeat = GUILayout.Toggle(repeat, "Repeat preview (off = play once and hold)");
        GUILayout.Label("Left / Right: select   R: restart   Space: pause");
        GUILayout.Label("Root translation suppressed to keep the character in view.");
        GUI.SetNextControlName("Filter");
        filter = GUILayout.TextField(filter);
        GUILayout.Label("Filter by name: Attack, Move, Defend, GetHit, Jump...");
        scroll = GUILayout.BeginScrollView(scroll);
        for (int i = 0; i < clips.Length; i++)
            if (clips[i].name.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0)
                if (GUILayout.Button((i == SelectedIndex ? "> " : "") + clips[i].name, buttonStyle, GUILayout.Height(52)))
                { GUI.FocusControl(null); SelectClip(i); }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
