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
        SetVolume("AmbienceVolume", value);
    }

    public void SetSFXVolume(float value)
    {
        SetVolume("SFXVolume", value);
    }

    private void SetVolume(string parameter, float value)
    {
        float db = value <= 0
            ? -80f
            : Mathf.Log10(value / 100f) * 20f;

        audioMixer.SetFloat(parameter, db);

        PlayerPrefs.SetFloat(parameter, value);
        PlayerPrefs.Save();
    }
}