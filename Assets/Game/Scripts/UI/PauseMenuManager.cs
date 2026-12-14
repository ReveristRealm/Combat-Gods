
using UnityEngine;
using UnityEngine.InputSystem;

public class PauseMenuManager : MonoBehaviour
{
    public GameObject pauseMenu;

    public static bool IsPaused { get; private set; }

    void Start()
    {
        ResumeGame();
    }

    void Update()
    {
        if (CombatGods.MossgateStory.OpeningActive) return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    public void PauseGame()
    {
        IsPaused = true;
        pauseMenu.SetActive(true);

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

   public void ResumeGame()
{
    var arenaMenu = FindAnyObjectByType<CombatGods.PauseMenu>();

    if (arenaMenu != null && arenaMenu.IsPaused)
    {
        arenaMenu.CloseToSettings();
    }

    IsPaused = false;
    pauseMenu.SetActive(false);

    Time.timeScale = 1f;

    Cursor.lockState = CursorLockMode.Locked;
    Cursor.visible = false;
}
    public void OpenArenaMenu()
{
    var arenaMenu = FindAnyObjectByType<CombatGods.PauseMenu>();

    if (arenaMenu == null)
    {
        Debug.LogWarning("Arena menu not found!");
        return;
    }

    pauseMenu.SetActive(false);
    arenaMenu.OpenFromSettings();
}

    public void BackToSettings()
    {
        pauseMenu.SetActive(true);
    }

    void OnDestroy()
    {
        IsPaused = false;
        Time.timeScale = 1f;
    }
}
