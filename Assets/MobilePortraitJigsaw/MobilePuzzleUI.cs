using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Collections;

public class MobilePuzzleUI : MonoBehaviour
{
    [Header("References")]
    public MobilePuzzleGame puzzleGame;
    public Button hintButton;
    public Text timerText;
    public Button settingsButton;
    public GameObject settingsPanel;
    public Button resumeButton;
    public Button exitButton;
    public UnityEvent onSettingsClicked;

    float elapsed;
    CanvasGroup settingsGroup;
    Canvas canvas;

    void Awake()
    {
        if (!puzzleGame)
            puzzleGame = GetComponent<MobilePuzzleGame>() ?? FindObjectOfType<MobilePuzzleGame>();

        canvas = GetComponentInParent<Canvas>() ?? FindCanvas();

        if (!hintButton)
        {
            var go = GameObject.Find("HintButton");
            if (go) hintButton = go.GetComponent<Button>();
        }
        if (!timerText)
        {
            var go = GameObject.Find("TimerText");
            if (go) timerText = go.GetComponent<Text>();
        }
        if (!settingsButton)
        {
            var go = GameObject.Find("SettingsButton");
            if (go) settingsButton = go.GetComponent<Button>();
        }
        if (!settingsPanel)
        {
            var go = GameObject.Find("SettingsPanel");
            if (go) settingsPanel = go;
        }
        if (settingsPanel)
            settingsGroup = settingsPanel.GetComponent<CanvasGroup>();
        if (!resumeButton && settingsPanel)
        {
            var go = settingsPanel.transform.Find("Box/ResumeButton");
            if (go) resumeButton = go.GetComponent<Button>();
        }
        if (!exitButton && settingsPanel)
        {
            var go = settingsPanel.transform.Find("Box/ExitButton");
            if (go) exitButton = go.GetComponent<Button>();
        }

        if (!hintButton || !timerText || !settingsButton || !settingsPanel || !resumeButton || !exitButton)
        {
            Debug.LogWarning("[MobilePuzzleUI] 씬 UI 참조가 부족합니다. HintButton/TimerText/SettingsButton/SettingsPanel/ResumeButton/ExitButton가 필요해.");
        }
    }

    Transform FindInCanvas(string relativePath)
    {
        if (!canvas) return null;
        var root = canvas.transform;
        var direct = root.Find(relativePath);
        if (direct) return direct;
        var go = GameObject.Find($"{root.name}/{relativePath}");
        if (go) return go.transform;
        go = GameObject.Find(relativePath);
        return go ? go.transform : null;
    }

    Canvas FindCanvas()
    {
        var canvases = GameObject.FindObjectsOfType<Canvas>(true);
        foreach (var c in canvases)
        {
            if (c.name.Contains("GameCanvas")) return c;
        }
        return canvases.Length > 0 ? canvases[0] : null;
    }

    void Start()
    {
        if (hintButton)
            hintButton.onClick.AddListener(OnHint);

        if (settingsButton)
            settingsButton.onClick.AddListener(OnSettings);
        if (resumeButton)
            resumeButton.onClick.AddListener(CloseSettings);
        if (exitButton)
            exitButton.onClick.AddListener(ExitToSelect);

        if (puzzleGame)
            puzzleGame.onTimerTick.AddListener(OnTimer);

        CloseSettings();
    }

    void OnDestroy()
    {
        if (hintButton)
            hintButton.onClick.RemoveListener(OnHint);

        if (settingsButton)
            settingsButton.onClick.RemoveListener(OnSettings);
        if (resumeButton)
            resumeButton.onClick.RemoveListener(CloseSettings);
        if (exitButton)
            exitButton.onClick.RemoveListener(ExitToSelect);

        if (puzzleGame)
            puzzleGame.onTimerTick.RemoveListener(OnTimer);
    }

    void OnHint()
    {
        BannerAdController.ShowRewardedAd(() =>
        {
            puzzleGame?.HintOnePiece();
            StartCoroutine(FlashGuide());
        });
    }

    void OnSettings()
    {
        onSettingsClicked?.Invoke();
        ToggleSettings(true);
    }

    void OnTimer(float seconds)
    {
        elapsed = seconds;
        if (timerText)
        {
            float limit = puzzleGame ? puzzleGame.timeLimitSeconds : 0f;
            float display = (limit > 0f) ? Mathf.Max(limit - seconds, 0f) : seconds;
            int m = Mathf.FloorToInt(display / 60f);
            int s = Mathf.FloorToInt(display % 60f);
            timerText.text = $"{m:00}:{s:00}";
        }
    }

    void ToggleSettings(bool show)
    {
        if (!settingsPanel || settingsGroup == null) return;
        settingsPanel.SetActive(true);
        settingsGroup.alpha = show ? 1f : 0f;
        settingsGroup.interactable = show;
        settingsGroup.blocksRaycasts = show;
    }

    void CloseSettings() => ToggleSettings(false);

    void ExitToSelect()
    {
        ToggleSettings(false);
        UnityEngine.SceneManagement.SceneManager.LoadScene("DifficultyScene");
    }

    IEnumerator FlashGuide()
    {
        if (puzzleGame == null) yield break;
        puzzleGame.SetGuideVisible(true);
        yield return new WaitForSeconds(2f);
        puzzleGame.SetGuideVisible(false);
    }
}
