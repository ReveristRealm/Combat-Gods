using UnityEngine;
using UnityEngine.InputSystem;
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

    private AudioSource audioSource;
    private int currentSong = 0;
    private bool isMuted = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.loop = false;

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
