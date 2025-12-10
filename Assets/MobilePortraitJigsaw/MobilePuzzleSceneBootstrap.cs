using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Runtime-only bootstrap to build lightweight UI per scene:
/// StartScene -> DifficultyScene -> MobilePortraitScene (game).
/// No prefabs needed; everything built in code.
/// </summary>
public class MobilePuzzleSceneBootstrap : MonoBehaviour
{
    static string _builtForScene = string.Empty;
    static readonly List<LevelDef> _levels = BuildLevels();
    static int _currentPage = 0;
    static RectTransform _difficultyRoot;
    static RectTransform _levelContainer;
    static Button _prevButton;
    static Button _nextButton;
    static Text _debugLabel;
    static CanvasGroup _faderGroup;
    static bool _isFading;
    static FadeRunner _fadeRunner;

    void Awake()
    {
        Debug.Log($"[LevelUI] Awake in scene {SceneManager.GetActiveScene().name}");
        BuildForActiveScene(force: true);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneLoaded() => BuildForActiveScene();

    // Safety net when the component is placed in the scene (e.g. via MCP)
    void Start()
    {
        Debug.Log($"[LevelUI] Start in scene {SceneManager.GetActiveScene().name}");
        BuildForActiveScene();
    }

    static void BuildForActiveScene(bool force = false)
    {
        var scene = SceneManager.GetActiveScene().name;
        if (!force && _builtForScene == scene) return; // avoid duplicates on double invocation

        EnsureCamera();
        EnsureEventSystem();

        switch (scene)
        {
            case "StartScene":
                Debug.Log("[LevelUI] StartScene UI is scene-authored (no runtime build)");
                break;
            case "DifficultyScene":
                BuildDifficultyUI();
                break;
            default:
                // Game scene handled in MobilePuzzleGame by reading MobilePuzzleFlowState
                break;
        }

        _builtForScene = scene;
        Debug.Log($"[LevelUI] Build complete for scene {scene}");
    }

    static void EnsureCamera()
    {
        if (Camera.main != null) return;
        var camGO = new GameObject("UICamera");
        var cam = camGO.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.position = new Vector3(0f, 0f, -10f);
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    static Canvas CreateCanvas(string name, out GameObject root)
    {
        root = new GameObject(name);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    static void BuildStartUI()
    {
        CreateCanvas("StartCanvas", out var canvasGO);
        var group = canvasGO.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        var panel = FullscreenPanel(canvasGO.transform, new Color(0f, 0f, 0f, 0.55f));
        var v = AddVertical(panel.transform, 40f, 24f);
        AddTitle(v.transform, "Jigsaw");
        AddButton(v.transform, "Start", () => FadeToScene("DifficultyScene"));
    }

    static void BuildDifficultyUI()
    {
        Debug.Log("[LevelUI] BuildDifficultyUI start");

        if (!TryBindDifficultyFromScene())
        {
            Debug.LogWarning("[LevelUI] DifficultyScene UI가 씬에 없습니다 (DifficultyCanvas/DifficultyRoot/LevelContainer 필요)");
            return;
        }

        RenderLevelPage();
    }

    static bool TryBindDifficultyFromScene()
    {
        var canvas = GameObject.Find("DifficultyCanvas");
        if (canvas == null) return false;

        _difficultyRoot = FindRect("DifficultyRoot");
        _levelContainer = FindRect("LevelContainer");
        _prevButton = FindButton("Prev");
        _nextButton = FindButton("Next");
        _debugLabel = FindText("DebugLabel");

        if (_difficultyRoot == null || _levelContainer == null)
        {
            Debug.LogWarning("[LevelUI] DifficultyScene binding failed: missing root or container");
            return false;
        }

        return true;
    }

    static RectTransform FindRect(string name)
    {
        var go = GameObject.Find(name);
        return go ? go.GetComponent<RectTransform>() : null;
    }

    static Button FindButton(string name)
    {
        var go = GameObject.Find(name);
        return go ? go.GetComponent<Button>() : null;
    }

    static Text FindText(string name)
    {
        var go = GameObject.Find(name);
        return go ? go.GetComponent<Text>() : null;
    }

    static GameObject FullscreenPanel(Transform parent, Color color)
    {
        var go = new GameObject("Panel");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    static VerticalLayoutGroup AddVertical(Transform parent, float padding, float spacing)
    {
        var go = new GameObject("Layout");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(520f, 700f);
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.MiddleCenter;
        v.spacing = spacing;
        v.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
        return v;
    }

    static GameObject AddTitle(Transform parent, string text)
    {
        var go = new GameObject("Title");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(480f, 120f);
        var t = go.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 64;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        return go;
    }

    static Button AddButton(Transform parent, string text, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(text.Replace(" ", "_"));
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(420f, 100f);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.16f, 0.22f, 0.32f, 0.95f);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        var textGO = new GameObject("Text");
        textGO.transform.SetParent(go.transform, false);
        var trt = textGO.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        var t = textGO.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 32;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        return btn;
    }

    static Button AddArrowButton(Transform parent, string name, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(160f, 160f);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.36f, 0.55f, 0.85f, 0.9f); // placeholder color; assign sprite later
        img.preserveAspect = true;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);
        return btn;
    }

    public static void StartGameFromUI()
    {
        FadeToScene("DifficultyScene");
    }

    static void FadeToScene(string sceneName)
    {
        EnsureFader();
        if (_isFading) return;
        _fadeRunner.StartCoroutine(FadeAndLoad(sceneName));
    }

    static void EnsureFader()
    {
        if (_fadeRunner == null)
        {
            var go = new GameObject("FadeRunner");
            _fadeRunner = go.AddComponent<FadeRunner>();
            DontDestroyOnLoad(go);
        }

        if (_faderGroup == null)
        {
            var go = new GameObject("ScreenFader");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;
            go.AddComponent<GraphicRaycaster>();

            var imgGO = new GameObject("Image");
            imgGO.transform.SetParent(go.transform, false);
            var rt = imgGO.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = imgGO.AddComponent<Image>();
            img.color = Color.black;

            _faderGroup = imgGO.AddComponent<CanvasGroup>();
            _faderGroup.alpha = 0f;
        }
    }

    static IEnumerator FadeAndLoad(string sceneName)
    {
        _isFading = true;
        yield return Fade(0f, 1f, 0.5f);
        yield return SceneManager.LoadSceneAsync(sceneName);
        yield return Fade(1f, 0f, 0.35f);
        _isFading = false;
    }

    static IEnumerator Fade(float from, float to, float duration)
    {
        if (_faderGroup == null) yield break;
        float t = 0f;
        _faderGroup.blocksRaycasts = true;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, t / duration);
            _faderGroup.alpha = a;
            yield return null;
        }
        _faderGroup.alpha = to;
        _faderGroup.blocksRaycasts = to > 0.01f;
    }

    static Text AddDebugLabel(Transform parent, Vector2 anchoredPos)
    {
        var go = new GameObject("DebugLabel");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(600f, 60f);
        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 24;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.yellow;
        t.text = "";
        return t;
    }

    static Button AddLevelButton(RectTransform parent, LevelDef def, bool unlocked, Vector2 anchoredPos)
    {
        var go = new GameObject($"Level_{def.index}");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(360f, 220f);
        rt.anchoredPosition = anchoredPos;

        var img = go.AddComponent<Image>();
        img.color = unlocked
            ? new Color(0.27f, 0.38f, 0.62f, 0.95f)
            : new Color(0.18f, 0.18f, 0.18f, 0.65f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = unlocked;

        var content = new GameObject("Content");
        content.transform.SetParent(go.transform, false);
        var contentRT = content.AddComponent<RectTransform>();
        contentRT.anchorMin = Vector2.zero;
        contentRT.anchorMax = Vector2.one;
        contentRT.offsetMin = new Vector2(12f, 12f);
        contentRT.offsetMax = new Vector2(-12f, -12f);
        var contentLayout = content.AddComponent<VerticalLayoutGroup>();
        contentLayout.childAlignment = TextAnchor.MiddleCenter;
        contentLayout.spacing = 6f;

        // Thumbnail area (placeholder sprite)
        var thumb = new GameObject("Thumb");
        thumb.transform.SetParent(content.transform, false);
        var thumbRT = thumb.AddComponent<RectTransform>();
        thumbRT.sizeDelta = new Vector2(320f, 120f);
        var thumbImg = thumb.AddComponent<Image>();
        thumbImg.color = unlocked ? new Color(0.42f, 0.56f, 0.78f, 0.95f) : new Color(0.2f, 0.2f, 0.2f, 0.65f);
        thumbImg.preserveAspect = true; // user can assign sprite later

        var textGO = new GameObject("Label");
        textGO.transform.SetParent(content.transform, false);
        var tRT = textGO.AddComponent<RectTransform>();
        tRT.sizeDelta = new Vector2(320f, 60f);
        var t = textGO.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 32;
        t.alignment = TextAnchor.MiddleCenter;
        t.text = unlocked
            ? $"Lv {def.index}   {def.columns}x{def.rows}"
            : $"Lv {def.index}   LOCKED";
        t.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.35f);

        if (unlocked)
            btn.onClick.AddListener(() => SelectLevel(def));

        return btn;
    }

    static void ChangePage(int delta)
    {
        int unlockedLevel = MobilePuzzleFlowState.HighestUnlockedLevel;
        int totalPages = Mathf.CeilToInt(_levels.Count / 10f);
        int maxPage = Mathf.Clamp((unlockedLevel - 1) / 10, 0, totalPages - 1);
        _currentPage = Mathf.Clamp(_currentPage + delta, 0, maxPage);
        RenderLevelPage();
    }

    static void RenderLevelPage()
    {
        if (_levelContainer == null)
        {
            Debug.Log("[LevelUI] _levelContainer null (RenderLevelPage)");
            return;
        }
        foreach (Transform child in _levelContainer)
            Destroy(child.gameObject);

        int unlockedLevel = MobilePuzzleFlowState.HighestUnlockedLevel;
        int totalPages = Mathf.CeilToInt(_levels.Count / 10f);
        int maxPage = Mathf.Clamp((unlockedLevel - 1) / 10, 0, totalPages - 1);
        if (_currentPage > maxPage) _currentPage = maxPage;

        if (_prevButton)
        {
            _prevButton.interactable = _currentPage > 0;
            _prevButton.gameObject.SetActive(_currentPage > 0);
        }
        if (_nextButton)
        {
            _nextButton.interactable = _currentPage < maxPage;
            _nextButton.gameObject.SetActive(_currentPage < maxPage);
        }

        int start = _currentPage * 10;
        int end = Mathf.Min(_levels.Count, start + 10);

        // manual 2x5 placement
        float cellW = 360f;
        float cellH = 180f;
        float spacingX = 40f;
        float spacingY = 16f;
        float totalW = cellW * 2 + spacingX;
        float totalH = cellH * 5 + spacingY * 4;
        Vector2 origin = new Vector2(-totalW * 0.5f + cellW * 0.5f, totalH * 0.5f - cellH * 0.5f);

        int row = 0;
        for (int i = start; i < end; i++)
        {
            var def = _levels[i];
            bool unlocked = def.index <= unlockedLevel;
            int idxInPage = i - start;
            int col = idxInPage % 2;
            row = idxInPage / 2;
            Vector2 pos = new Vector2(
                origin.x + col * (cellW + spacingX),
                origin.y - row * (cellH + spacingY));

            AddLevelButton(_levelContainer, def, unlocked, pos);

            if (i == start)
            {
                Debug.Log($"[LevelUI] first card Lv{def.index} unlocked:{unlocked} cols:{def.columns} rows:{def.rows} pos:{pos}");
            }
        }

        // Force layout rebuild to ensure elements become visible even on first load.
        if (_levelContainer)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_levelContainer);
        }
        if (_difficultyRoot)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_difficultyRoot);
            Canvas.ForceUpdateCanvases();
        }

        // Debug info
        Debug.Log($"[LevelUI] levels:{_levels.Count} unlocked:{unlockedLevel} page:{_currentPage + 1}/{totalPages} showing:{end - start}");
        if (_debugLabel)
        {
            _debugLabel.text = $"Levels:{_levels.Count} Page:{_currentPage + 1}/{totalPages} Showing:{end - start}";
        }
    }

    static void SelectLevel(LevelDef def)
    {
        MobilePuzzleFlowState.SetLevel(def.index, def.columns, def.rows, def.allowRotation, def.timeLimitSeconds);
        FadeToScene("GameScene");
    }

    struct LevelDef
    {
        public int index;
        public int columns;
        public int rows;
        public bool allowRotation;
        public float timeLimitSeconds;
    }

    static List<LevelDef> BuildLevels()
    {
        var list = new List<LevelDef>();
        // 5 pages, 10 levels each, gradually increasing difficulty.
        var patterns = new[]
        {
            new Vector2Int(3, 4),
            new Vector2Int(4, 5),
            new Vector2Int(4, 6),
            new Vector2Int(5, 6),
            new Vector2Int(6, 8)
        };

        int idx = 1;
        for (int p = 0; p < 5; p++)
        {
            var size = patterns[Mathf.Min(p, patterns.Length - 1)];
            for (int i = 0; i < 10; i++)
            {
                list.Add(new LevelDef
                {
                    index = idx,
                    columns = size.x,
                    rows = size.y,
                    allowRotation = p >= 3, // last two pages permit rotation
                    timeLimitSeconds = 120f
                });
                idx++;
            }
        }
        return list;
    }

    // Runner to host coroutines without duplicating UI build
    class FadeRunner : MonoBehaviour { }
}
