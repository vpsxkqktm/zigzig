using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Simple start -> difficulty -> game flow with fade transitions.
/// </summary>
public class MobilePuzzleFlow : MonoBehaviour
{
    [Header("References")]
    public MobilePuzzleGame puzzleGame;
    public Canvas targetCanvas;

    [Header("UI")]
    public float fadeDuration = 0.35f;

    CanvasGroup overlayGroup;
    GameObject startPanel;
    GameObject difficultyPanel;

    void Awake()
    {
        if (!puzzleGame) puzzleGame = GetComponent<MobilePuzzleGame>();
        if (!targetCanvas) targetCanvas = FindObjectOfType<Canvas>();
        BuildOverlay();
    }

    void Start()
    {
        ShowStart();
    }

    void BuildOverlay()
    {
        if (!targetCanvas) return;

        var root = new GameObject("FlowOverlay");
        root.transform.SetParent(targetCanvas.transform, false);
        var rootRect = root.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        overlayGroup = root.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 1f;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = true;

        startPanel = CreatePanel(root.transform, "StartPanel", "Jigsaw", "Start", OnStartPressed);
        difficultyPanel = CreatePanel(root.transform, "DifficultyPanel", "Choose Difficulty", null, null);
        difficultyPanel.SetActive(false);

        AddDifficultyButton(difficultyPanel.transform, "Easy (3x4)", 3, 4);
        AddDifficultyButton(difficultyPanel.transform, "Normal (4x6)", 4, 6);
        AddDifficultyButton(difficultyPanel.transform, "Hard (6x8)", 6, 8);
    }

    GameObject CreatePanel(Transform parent, string name, string title, string buttonText, UnityEngine.Events.UnityAction onButton)
    {
        var panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        var rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);

        var container = new GameObject("Container");
        container.transform.SetParent(panel.transform, false);
        var crect = container.AddComponent<RectTransform>();
        crect.sizeDelta = new Vector2(520f, 640f);
        crect.anchorMin = new Vector2(0.5f, 0.5f);
        crect.anchorMax = new Vector2(0.5f, 0.5f);
        crect.anchoredPosition = Vector2.zero;

        var layout = container.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 24f;
        layout.padding = new RectOffset(40, 40, 40, 40);

        var titleGO = new GameObject("Title");
        titleGO.transform.SetParent(container.transform, false);
        var tRect = titleGO.AddComponent<RectTransform>();
        tRect.sizeDelta = new Vector2(480f, 100f);
        var tText = titleGO.AddComponent<Text>();
        tText.text = title;
        tText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        tText.fontSize = 46;
        tText.alignment = TextAnchor.MiddleCenter;
        tText.color = Color.white;

        if (!string.IsNullOrEmpty(buttonText))
        {
            CreateButton(container.transform, buttonText, onButton);
        }

        return panel;
    }

    GameObject CreateButton(Transform parent, string text, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(text.Replace(" ", "_"));
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(400f, 90f);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.16f, 0.22f, 0.32f, 0.95f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);

        var textGO = new GameObject("Text");
        textGO.transform.SetParent(go.transform, false);
        var tRect = textGO.AddComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var t = textGO.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = 32;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;

        return go;
    }

    void AddDifficultyButton(Transform parent, string label, int cols, int rows)
    {
        CreateButton(parent, label, () => OnDifficultySelected(cols, rows));
    }

    void OnStartPressed()
    {
        StartCoroutine(FadePanels(startPanel, difficultyPanel));
    }

    void OnDifficultySelected(int cols, int rows)
    {
        if (!puzzleGame) return;
        puzzleGame.useDifficultyOverride = true;
        puzzleGame.overrideColumns = cols;
        puzzleGame.overrideRows = rows;
        puzzleGame.overrideAllowRotation = false;
        puzzleGame.BuildFromConfig(puzzleGame.puzzleIndex);
        StartCoroutine(FadeOutOverlay());
    }

    IEnumerator FadePanels(GameObject from, GameObject to)
    {
        if (from) from.SetActive(false);
        if (to) to.SetActive(true);
        yield return null;
    }

    IEnumerator FadeOutOverlay()
    {
        if (overlayGroup == null) yield break;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = false;
        float t = 0f;
        float start = overlayGroup.alpha;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            overlayGroup.alpha = Mathf.Lerp(start, 0f, t / fadeDuration);
            yield return null;
        }
        overlayGroup.alpha = 0f;
        overlayGroup.blocksRaycasts = false;
        overlayGroup.interactable = false;
    }

    void ShowStart()
    {
        if (overlayGroup == null) return;
        overlayGroup.alpha = 1f;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = true;
        if (startPanel) startPanel.SetActive(true);
        if (difficultyPanel) difficultyPanel.SetActive(false);
    }
}
