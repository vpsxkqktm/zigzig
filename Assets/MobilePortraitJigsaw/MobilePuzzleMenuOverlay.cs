using UnityEngine;
using UnityEngine.UI;

public class MobilePuzzleMenuOverlay : MonoBehaviour
{
    public MobilePuzzleGame puzzleGame;
    public MobilePuzzleUI puzzleUI;
    public Canvas targetCanvas;
    public float fadeDuration = 0.35f;

    GameObject overlayRoot;
    GameObject startPanel;
    GameObject difficultyPanel;
    CanvasGroup overlayGroup;

    void Awake()
    {
        if (!puzzleGame)
            puzzleGame = GetComponent<MobilePuzzleGame>();
        if (!puzzleUI)
            puzzleUI = GetComponent<MobilePuzzleUI>();
        if (!targetCanvas)
            targetCanvas = FindObjectOfType<Canvas>();

        BuildOverlay();
    }

    void Start()
    {
        ShowStartPanel();
        if (puzzleUI && puzzleUI.onSettingsClicked != null)
            puzzleUI.onSettingsClicked.AddListener(ShowDifficultyPanel);
    }

    void BuildOverlay()
    {
        if (!targetCanvas) return;

        overlayRoot = new GameObject("MenuOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        var rootRect = overlayRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        overlayGroup = overlayRoot.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 1f;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = true;

        startPanel = CreatePanel("StartPanel", "Puzzle Start", "Start", OnStartClicked);
        difficultyPanel = CreatePanel("DifficultyPanel", "Select Difficulty", null, null);
        difficultyPanel.SetActive(false);

        AddDifficultyButton(difficultyPanel.transform, "Easy (3x4)", 3, 4);
        AddDifficultyButton(difficultyPanel.transform, "Normal (4x6)", 4, 6);
        AddDifficultyButton(difficultyPanel.transform, "Hard (6x8)", 6, 8);
    }

    GameObject CreatePanel(string name, string title, string buttonText, UnityEngine.Events.UnityAction onButton)
    {
        var panel = new GameObject(name);
        panel.transform.SetParent(overlayRoot.transform, false);
        var rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.65f);

        var container = new GameObject("Container");
        container.transform.SetParent(panel.transform, false);
        var crect = container.AddComponent<RectTransform>();
        crect.sizeDelta = new Vector2(500f, 600f);
        crect.anchorMin = new Vector2(0.5f, 0.5f);
        crect.anchorMax = new Vector2(0.5f, 0.5f);
        crect.anchoredPosition = Vector2.zero;

        var layout = container.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 20f;
        layout.padding = new RectOffset(40, 40, 40, 40);

        var titleGO = new GameObject("Title");
        titleGO.transform.SetParent(container.transform, false);
        var tRect = titleGO.AddComponent<RectTransform>();
        tRect.sizeDelta = new Vector2(400f, 80f);
        var tText = titleGO.AddComponent<Text>();
        tText.text = title;
        tText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tText.fontSize = 44;
        tText.alignment = TextAnchor.MiddleCenter;
        tText.color = Color.white;

        if (!string.IsNullOrEmpty(buttonText))
        {
            var btn = CreateButton(container.transform, buttonText, onButton);
            var layoutEl = btn.AddComponent<LayoutElement>();
            layoutEl.minHeight = 80f;
        }

        return panel;
    }

    GameObject CreateButton(Transform parent, string text, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(text.Replace(" ", "_"));
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(360f, 90f);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.25f, 0.35f, 0.9f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null)
            btn.onClick.AddListener(onClick);

        var textGO = new GameObject("Text");
        textGO.transform.SetParent(go.transform, false);
        var tRect = textGO.AddComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var t = textGO.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 32;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;

        return go;
    }

    void AddDifficultyButton(Transform parent, string label, int cols, int rows)
    {
        CreateButton(parent, label, () => SelectDifficulty(cols, rows));
    }

    void OnStartClicked()
    {
        StartCoroutine(FadeToDifficulty());
    }

    void ShowStartPanel()
    {
        if (overlayGroup)
        {
            overlayGroup.alpha = 1f;
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = true;
        }
        if (startPanel) startPanel.SetActive(true);
        if (difficultyPanel) difficultyPanel.SetActive(false);
    }

    void ShowDifficultyPanel()
    {
        if (overlayGroup)
        {
            overlayGroup.alpha = 1f;
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = true;
        }
        if (startPanel) startPanel.SetActive(false);
        if (difficultyPanel) difficultyPanel.SetActive(true);
    }

    void SelectDifficulty(int cols, int rows)
    {
        if (!puzzleGame) return;
        puzzleGame.useDifficultyOverride = true;
        puzzleGame.overrideColumns = cols;
        puzzleGame.overrideRows = rows;
        puzzleGame.overrideAllowRotation = false;
        puzzleGame.BuildFromConfig(puzzleGame.puzzleIndex);

        StartCoroutine(FadeOut());
    }

    System.Collections.IEnumerator FadeToDifficulty()
    {
        if (overlayGroup == null) yield break;
        yield return FadeGroup(0f);
        if (startPanel) startPanel.SetActive(false);
        if (difficultyPanel) difficultyPanel.SetActive(true);
        yield return FadeGroup(1f);
    }

    System.Collections.IEnumerator FadeOut()
    {
        if (overlayGroup == null) yield break;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = false;
        yield return FadeGroup(0f);
        overlayGroup.blocksRaycasts = false;
        overlayGroup.interactable = false;
        if (startPanel) startPanel.SetActive(false);
        if (difficultyPanel) difficultyPanel.SetActive(false);
    }

    System.Collections.IEnumerator FadeGroup(float target)
    {
        if (overlayGroup == null) yield break;
        float start = overlayGroup.alpha;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            overlayGroup.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }
        overlayGroup.alpha = target;
    }
}
