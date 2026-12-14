using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(AudioSource))]
public class BackgroundMusicManager : MonoBehaviour

{
    public Image soundButtonImage;
public Sprite soundOnIcon;
public Sprite soundOffIcon; 

    public AudioClip[] playlist;
    public TMP_Text soundButtonText;

    [SerializeField] private AudioSource forestAmbience;
    private static BackgroundMusicManager persistent;
    private AudioSource audioSource;

    void Awake()
    {
        if (!forestAmbience) return;
        if (persistent && persistent != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        persistent = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    void OnSceneChanged(Scene previous, Scene current)
    {
        if (current.name == "MossgateShrine")
        {
            if (!forestAmbience.isPlaying) forestAmbience.Play();
        }
        else
        {
            forestAmbience.Stop();
        }
    }

    void OnDestroy()
    {
        if (persistent != this) return;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        persistent = null;
        AudioListener.volume = 1f;
    }
    private int currentSong = 0;
    private bool isMuted = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.loop = false;
        audioSource.ignoreListenerPause = true;
        if (forestAmbience)
        {
            forestAmbience.ignoreListenerPause = true;
            forestAmbience.Play();
        }

        isMuted = PlayerPrefs.GetInt("Muted", 0) == 1;
        UpdateAudio();

        PlayCurrentSong();
    }

    void Update()
{
    // Press M to mute or unmute
    if (Keyboard.current != null &&
        Keyboard.current.mKey.wasPressedThisFrame)
    {
        ToggleAudio();
    }

    if (playlist.Length == 0)
        return;

    if (!audioSource.isPlaying)
    {
        currentSong = (currentSong + 1) % playlist.Length;
        PlayCurrentSong();
    }
}

    void PlayCurrentSong()
    {
        if (playlist.Length == 0)
            return;

        audioSource.clip = playlist[currentSong];
        audioSource.Play();
    }

    public void ToggleAudio()
    {
        isMuted = !isMuted;

        PlayerPrefs.SetInt("Muted", isMuted ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudio();
    }

   void UpdateAudio()
{
    AudioListener.volume = isMuted ? 0f : 1f;

    if (soundButtonImage != null)
    {
        soundButtonImage.sprite = isMuted
            ? soundOffIcon
            : soundOnIcon;
    }
}
}
