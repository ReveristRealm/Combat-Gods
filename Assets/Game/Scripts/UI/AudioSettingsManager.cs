using UnityEngine;
using UnityEngine.Audio;

public class AudioSettingsManager : MonoBehaviour
{
    public AudioMixer audioMixer;

    void Start()
    {
        SetMasterVolume(PlayerPrefs.GetFloat("MasterVolume", 100f));
        SetMusicVolume(PlayerPrefs.GetFloat("MusicVolume", 100f));
        SetAmbienceVolume(PlayerPrefs.GetFloat("AmbienceVolume", 100f));
        SetSFXVolume(PlayerPrefs.GetFloat("SFXVolume", 100f));
    }

    public void SetMasterVolume(float value)
    {
        SetVolume("MasterVolume", value);
    }

    public void SetMusicVolume(float value)
    {
        SetVolume("MusicVolume", value);
    }

    public void SetAmbienceVolume(float value)
    {
        // The original forest recording averages about -41 dBFS.
        SetVolume("AmbienceVolume", value, 10f);
    }

    public void SetSFXVolume(float value)
    {
        SetVolume("SFXVolume", value);
    }

    private void SetVolume(string parameter, float value, float gainDb = 0f)
    {
        float db = value <= 0
            ? -80f
            : Mathf.Log10(value / 100f) * 20f + gainDb;

        audioMixer.SetFloat(parameter, db);

        PlayerPrefs.SetFloat(parameter, value);
        PlayerPrefs.Save();
    }
}