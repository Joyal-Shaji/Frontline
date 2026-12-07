using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class MainMenu : MonoBehaviour
{
    private enum MenuPage
    {
        Main,
        Settings,
        Controls,
        GameOver,
        Victory
    }

    private readonly List<Behaviour> gameplayBehaviours = new List<Behaviour>();
    private readonly List<bool> gameplayBehaviourStates = new List<bool>();

    private MenuPage currentPage;
    private bool isPlaying;
    private bool gameStarted;
    private bool gameOver;
    private bool gameWon;
    private float previousTimeScale = 1f;
    private bool previousAudioPause;
    private GameLoopManager gameLoopManager;
    public bool IsGameplayActive => isPlaying;
    private float masterVolume = 1f;
    private bool fullscreen;
    private Vector2 controlsScrollPosition;
    private Texture2D panelTexture;
    private Texture2D overlayTexture;
    private Texture2D buttonTexture;
    private Texture2D buttonHoverTexture;
    private Texture2D accentTexture;
    private GUIStyle panelStyle;
    private GUIStyle titleStyle;
    private GUIStyle subtitleStyle;
    private GUIStyle buttonStyle;
    private GUIStyle secondaryButtonStyle;
    private GUIStyle headingStyle;
    private GUIStyle bodyStyle;
    private GUIStyle footerStyle;
    private GUIStyle sliderStyle;
    private GUIStyle sliderThumbStyle;
    private GUIStyle toggleStyle;

    public static MainMenu Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void EnsureMenuExists()
    {
        if (FindFirstObjectByType<MainMenu>() == null)
        {
            GameObject menuObject = new GameObject("Main Menu");
            menuObject.AddComponent<MainMenu>();
        }
    }

    private void Awake()
    {
        Instance = this;
        gameLoopManager = FindFirstObjectByType<GameLoopManager>();
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        masterVolume = AudioListener.volume;
        fullscreen = Screen.fullScreen;

        DisableGameplayInput<PlayerMovement>();
        DisableGameplayInput<SwitchCameraMode>();
        DisableGameplayInput<EditorViewModeMovement>();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        CreateTextures();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (!isPlaying)
        {
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            RestoreGameplayInput();
        }

        DestroyTextures();
    }

    private void DisableGameplayInput<T>() where T : Behaviour
    {
        T[] behaviours = FindObjectsByType<T>(FindObjectsSortMode.None);
        foreach (T behaviour in behaviours)
        {
            gameplayBehaviours.Add(behaviour);
            gameplayBehaviourStates.Add(behaviour.enabled);
            behaviour.enabled = false;
        }
    }

    private void RestoreGameplayInput()
    {
        for (int i = 0; i < gameplayBehaviours.Count; i++)
        {
            if (gameplayBehaviours[i] != null)
            {
                gameplayBehaviours[i].enabled = gameplayBehaviourStates[i];
            }
        }

        gameplayBehaviours.Clear();
        gameplayBehaviourStates.Clear();
    }

    private void Update()
    {
        if (gameOver || gameWon || !gameStarted || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        if (isPlaying)
        {
            PauseGame();
        }
        else if (currentPage == MenuPage.Main)
        {
            StartGame();
        }
        else
        {
            currentPage = MenuPage.Main;
        }
    }

    private void PauseGame()
    {
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        isPlaying = false;
        currentPage = MenuPage.Main;

        DisableGameplayInput<PlayerMovement>();
        DisableGameplayInput<SwitchCameraMode>();
        DisableGameplayInput<EditorViewModeMovement>();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ShowGameOver()
    {
        if (gameOver)
        {
            return;
        }

        gameOver = true;
        gameStarted = true;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        isPlaying = false;
        currentPage = MenuPage.GameOver;

        DisableGameplayInput<PlayerMovement>();
        DisableGameplayInput<SwitchCameraMode>();
        DisableGameplayInput<EditorViewModeMovement>();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ShowVictory()
    {
        if (gameOver || gameWon)
        {
            return;
        }

        gameWon = true;
        gameStarted = true;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        isPlaying = false;
        currentPage = MenuPage.Victory;

        DisableGameplayInput<PlayerMovement>();
        DisableGameplayInput<SwitchCameraMode>();
        DisableGameplayInput<EditorViewModeMovement>();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void CreateTextures()
    {
        panelTexture = MakeTexture(new Color32(247, 239, 190, 255));
        overlayTexture = MakeTexture(new Color(0.015f, 0.025f, 0.03f, 0.78f));
        buttonTexture = MakeTexture(new Color32(63, 74, 52, 255));
        buttonHoverTexture = MakeTexture(new Color32(107, 123, 90, 255));
        accentTexture = MakeTexture(new Color32(22, 66, 14, 255));
    }

    private static Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void DestroyTextures()
    {
        Destroy(panelTexture);
        Destroy(overlayTexture);
        Destroy(buttonTexture);
        Destroy(buttonHoverTexture);
        Destroy(accentTexture);
    }

    private void OnGUI()
    {
        if (isPlaying)
        {
            return;
        }

        EnsureStyles();
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), overlayTexture);

        float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 650f, 1.25f);
        float panelWidth = 440f;
        float panelHeight = currentPage == MenuPage.Main ? 490f
            : currentPage == MenuPage.Controls ? 590f
            : currentPage == MenuPage.GameOver ? 420f
            : currentPage == MenuPage.Victory ? 480f
            : 540f;
        float x = (Screen.width - panelWidth * scale) * 0.5f;
        float y = (Screen.height - panelHeight * scale) * 0.5f;
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(x, y, 0f), Quaternion.identity, Vector3.one * scale);

        GUI.Box(new Rect(0f, 0f, panelWidth, panelHeight), GUIContent.none, panelStyle);
        GUI.DrawTexture(new Rect(0f, 0f, panelWidth, 5f), accentTexture);
        DrawPage(panelWidth, panelHeight);

        GUI.matrix = previousMatrix;
    }

    private void DrawPage(float panelWidth, float panelHeight)
    {
        GUI.Label(new Rect(36f, 61f, panelWidth - 72f, 62f), "FRONTLINE", titleStyle);

        if (currentPage == MenuPage.Main)
        {
            DrawMainPage(panelWidth, panelHeight);
        }
        else if (currentPage == MenuPage.Settings)
        {
            DrawSettingsPage(panelWidth, panelHeight);
        }
        else if (currentPage == MenuPage.GameOver)
        {
            DrawGameOverPage(panelWidth, panelHeight);
        }
        else if (currentPage == MenuPage.Victory)
        {
            DrawVictoryPage(panelWidth, panelHeight);
        }
        else
        {
            DrawControlsPage(panelWidth, panelHeight);
        }

    }

    private void DrawMainPage(float panelWidth, float panelHeight)
    {
        float buttonX = 56f;
        float buttonWidth = panelWidth - 112f;
        float buttonY = 205f;
        float buttonHeight = 58f;
        float spacing = 14f;

        string startLabel = gameStarted ? "RESUME GAME" : "START GAME";
        if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight), startLabel, buttonStyle))
        {
            PlayMenuButtonPressSound();
            StartGame();
        }
        if (GUI.Button(new Rect(buttonX, buttonY + buttonHeight + spacing, buttonWidth, 50f), "SETTINGS", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            currentPage = MenuPage.Settings;
        }
        if (GUI.Button(new Rect(buttonX, buttonY + (buttonHeight + spacing) * 2f, buttonWidth, 50f), "CONTROLS", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            currentPage = MenuPage.Controls;
        }
        if (GUI.Button(new Rect(buttonX, buttonY + (buttonHeight + spacing) * 3f, buttonWidth, 50f), "CLOSE GAME", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            CloseGame();
        }
    }

    private void DrawSettingsPage(float panelWidth, float panelHeight)
    {
        float left = 44f;
        float width = panelWidth - 88f;
        GUI.Label(new Rect(left, 190f, width, 34f), "SETTINGS", headingStyle);
        GUI.Label(new Rect(left, 245f, width, 26f), "Master volume", bodyStyle);
        masterVolume = GUI.HorizontalSlider(
            new Rect(left, 282f, width, 20f),
            masterVolume,
            0f,
            1f,
            sliderStyle,
            sliderThumbStyle);
        AudioListener.volume = masterVolume;
        GUI.Label(new Rect(left, 305f, width, 24f), Mathf.RoundToInt(masterVolume * 100f) + "%", footerStyle);

        bool nextFullscreen = GUI.Toggle(new Rect(left, 348f, width, 34f), fullscreen, "  Fullscreen", toggleStyle);
        if (nextFullscreen != fullscreen)
        {
            PlayMenuButtonPressSound();
            fullscreen = nextFullscreen;
            Screen.fullScreen = fullscreen;
        }

        if (GUI.Button(new Rect(left, panelHeight - 100f, width, 48f), "BACK", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            currentPage = MenuPage.Main;
        }
    }

    private void DrawControlsPage(float panelWidth, float panelHeight)
    {
        float left = 44f;
        float width = panelWidth - 88f;
        GUI.Label(new Rect(left, 190f, width, 34f), "CONTROLS", headingStyle);

        Rect scrollViewport = new Rect(left, 232f, width, panelHeight - 350f);
        Rect scrollContent = new Rect(0f, 0f, width - 20f, 340f);
        controlsScrollPosition = GUI.BeginScrollView(scrollViewport, controlsScrollPosition, scrollContent);
        DrawControlRow(0f, "W  A  S  D", "Move", width);
        DrawControlRow(40f, "MOUSE", "Look around", width);
        DrawControlRow(80f, "SPACE", "Jump", width);
        DrawControlRow(120f, "LEFT SHIFT", "Sprint", width);
        DrawControlRow(160f, "E", "Switch camera mode", width);
        DrawControlRow(200f, "F / CLICK", "Start next wave (look at the button)", width);
        DrawControlRow(240f, "CLICK TURRET", "Choose its target priority in editor view", width);
        DrawControlRow(280f, "ESC", "Open menu / resume game", width);
        GUI.EndScrollView();

        if (GUI.Button(new Rect(left, panelHeight - 100f, width, 48f), "BACK", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            currentPage = MenuPage.Main;
        }
    }

    private void DrawGameOverPage(float panelWidth, float panelHeight)
    {
        float left = 56f;
        float width = panelWidth - 112f;
        GUI.Label(new Rect(left, 175f, width, 54f), "GAME OVER", headingStyle);

        if (GUI.Button(new Rect(left, 255f, width, 58f), "RESTART", buttonStyle))
        {
            PlayMenuButtonPressSound();
            RestartScene();
        }

        if (GUI.Button(new Rect(left, 329f, width, 50f), "CLOSE GAME", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            CloseGame();
        }
    }

    private void DrawVictoryPage(float panelWidth, float panelHeight)
    {
        float left = 56f;
        float width = panelWidth - 112f;
        GUI.Label(new Rect(left, 170f, width, 54f), "VICTORY!", headingStyle);
        GUI.Label(new Rect(left, 220f, width, 30f), "You cleared all 20 waves.", bodyStyle);

        if (GUI.Button(new Rect(left, 270f, width, 58f), "ENTER INFINITE MODE", buttonStyle))
        {
            PlayMenuButtonPressSound();
            if (gameLoopManager == null)
            {
                gameLoopManager = FindFirstObjectByType<GameLoopManager>();
            }

            if (gameLoopManager == null || !gameLoopManager.EnterInfiniteMode())
            {
                Debug.LogError("Could not enter infinite mode because the campaign is not complete.", this);
                return;
            }

            gameWon = false;
            StartGame();
        }

        if (GUI.Button(new Rect(left, 344f, width, 48f), "RESTART", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            RestartScene();
        }

        if (GUI.Button(new Rect(left, 406f, width, 48f), "CLOSE GAME", secondaryButtonStyle))
        {
            PlayMenuButtonPressSound();
            CloseGame();
        }
    }

    private void DrawControlRow(float y, string key, string description, float width)
    {
        GUI.Label(new Rect(0f, y, 150f, 30f), key, bodyStyle);
        GUI.Label(new Rect(155f, y, width - 175f, 30f), description, footerStyle);
    }

    private void StartGame()
    {
        isPlaying = true;
        gameStarted = true;
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        AudioListener.pause = false;
        RestoreGameplayInput();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void RestartScene()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void PlayMenuButtonPressSound()
    {
        if (gameLoopManager == null)
        {
            gameLoopManager = FindFirstObjectByType<GameLoopManager>();
        }

        if (gameLoopManager != null)
        {
            gameLoopManager.PlayMenuButtonPressSound();
        }
    }

    private static void CloseGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void EnsureStyles()
    {
        if (panelStyle != null)
        {
            return;
        }

        panelStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = panelTexture },
            border = new RectOffset(0, 0, 0, 0)
        };
        titleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 46,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.black },
            hover = { textColor = Color.black },
            active = { textColor = Color.black },
            focused = { textColor = Color.black }
        };
        subtitleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.68f, 0.77f, 0.79f) }
        };
        headingStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color32(22, 66, 14, 255) },
            hover = { textColor = new Color32(22, 66, 14, 255) },
            active = { textColor = new Color32(22, 66, 14, 255) },
            focused = { textColor = new Color32(22, 66, 14, 255) }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color32(35, 44, 30, 255) },
            hover = { textColor = new Color32(35, 44, 30, 255) },
            active = { textColor = new Color32(35, 44, 30, 255) },
            focused = { textColor = new Color32(35, 44, 30, 255) }
        };
        footerStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            normal = { textColor = new Color32(77, 83, 62, 255) },
            hover = { textColor = new Color32(77, 83, 62, 255) },
            active = { textColor = new Color32(77, 83, 62, 255) },
            focused = { textColor = new Color32(77, 83, 62, 255) }
        };
        sliderStyle = new GUIStyle(GUI.skin.horizontalSlider)
        {
            normal = { background = buttonTexture }
        };
        sliderThumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb)
        {
            normal = { background = accentTexture }
        };
        toggleStyle = new GUIStyle(GUI.skin.toggle)
        {
            fontSize = bodyStyle.fontSize,
            fontStyle = FontStyle.Bold,
            normal = { textColor = bodyStyle.normal.textColor },
            onNormal = { textColor = bodyStyle.normal.textColor },
            hover = { textColor = bodyStyle.normal.textColor },
            onHover = { textColor = bodyStyle.normal.textColor }
        };
        buttonStyle = MakeButtonStyle(16, accentTexture, new Color32(239, 232, 220, 255));
        secondaryButtonStyle = MakeButtonStyle(14, buttonTexture, new Color32(239, 232, 220, 255));
    }

    private GUIStyle MakeButtonStyle(int fontSize, Texture2D normalTexture, Color textColor)
    {
        GUIStyle style = new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            normal = { background = normalTexture, textColor = textColor },
            hover = { background = buttonHoverTexture, textColor = new Color32(239, 232, 220, 255) },
            active = { background = buttonHoverTexture, textColor = new Color32(239, 232, 220, 255) },
            focused = { background = buttonHoverTexture, textColor = new Color32(239, 232, 220, 255) },
            border = new RectOffset(8, 8, 8, 8)
        };
        return style;
    }
}
