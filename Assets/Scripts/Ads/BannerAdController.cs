using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Advertisements;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class BannerAdController : MonoBehaviour, IUnityAdsInitializationListener
{
  [Header("Unity Ads IDs")]
  [SerializeField] string androidGameId = "5999602";
  [SerializeField] string iOSGameId = "5999603";
  [SerializeField] string androidBannerPlacementId = "Banner_Android";
  [SerializeField] string iOSBannerPlacementId = "Banner_iOS";
  [SerializeField] string androidRewardPlacementId = "Rewarded_Android";
  [SerializeField] string iOSRewardPlacementId = "Rewarded_iOS";
  [SerializeField] bool testMode = true;
  [SerializeField] bool autoShowOnLoad = true;
  [SerializeField] bool adjustCameraViewport = false;
  [SerializeField] float bannerPixelHeight = 120f;
  [SerializeField] bool verboseLogging = true;
  [SerializeField] Camera targetCamera;

  [Header("Banner Settings")]
  [SerializeField] BannerPosition bannerPosition = BannerPosition.BOTTOM_CENTER;

  string gameId;
  string bannerPlacementId;
  string rewardPlacementId;
  static BannerAdController instance;
  static float bannerWorldOffset;
  bool initializing;
  bool initialized;
  bool loading;
  bool loadSucceeded;
  bool showing;
  readonly Dictionary<Canvas, Vector2> originalOffsetMin = new Dictionary<Canvas, Vector2>();
  readonly Dictionary<Canvas, Vector2> originalOffsetMax = new Dictionary<Canvas, Vector2>();
  Rect originalCameraRect;
  Vector3 originalCameraPos;
  bool rectAdjusted;
  Action pendingRewardSuccess;
  bool rewardLoading;
  bool rewardShowing;

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void Bootstrap()
  {
    if (FindObjectOfType<BannerAdController>() == null)
    {
      var go = new GameObject("BannerAdController");
      go.AddComponent<BannerAdController>();
    }
  }

  void Awake()
  {
    if (instance != null && instance != this)
    {
      Destroy(gameObject);
      return;
    }

    instance = this;
    DontDestroyOnLoad(gameObject);
    SceneManager.sceneLoaded += OnSceneLoaded;
    SetIdsForPlatform();
    RefreshCamera();
    StartCoroutine(InitializeAndLoad());
  }

  void OnDestroy()
  {
    SceneManager.sceneLoaded -= OnSceneLoaded;
  }

  void OnSceneLoaded(Scene scene, LoadSceneMode mode)
  {
    RefreshCamera();
    if (showing)
    {
      AdjustCameraForBanner(true);
      AdjustCanvasSafeArea(true);
    }
  }

  void RefreshCamera()
  {
    targetCamera = Camera.main;
    if (targetCamera)
    {
      originalCameraRect = targetCamera.rect;
      originalCameraPos = targetCamera.transform.position;
    }
  }

  void SetIdsForPlatform()
  {
    bool isIos = Application.platform == RuntimePlatform.IPhonePlayer;
    gameId = isIos ? iOSGameId : androidGameId;
    bannerPlacementId = isIos ? iOSBannerPlacementId : androidBannerPlacementId;
    rewardPlacementId = isIos ? iOSRewardPlacementId : androidRewardPlacementId;
  }

  IEnumerator InitializeAndLoad()
  {
    if (string.IsNullOrEmpty(gameId))
    {
      Debug.LogWarning("Unity Ads Game ID is missing; cannot initialize banner.");
      yield break;
    }

    if (!Advertisement.isInitialized && !initializing)
    {
      initializing = true;
      Advertisement.Initialize(gameId, testMode, this);
      float start = Time.time;
      const float timeout = 15f;
      while (!Advertisement.isInitialized && Time.time - start < timeout)
        yield return null;
      initializing = false;
    }

    if (!Advertisement.isInitialized)
    {
      Debug.LogWarning("Unity Ads initialization timed out.");
      yield break;
    }

    initialized = true;
    PrepareBanner();
  }

  // --- Rewarded Ads ---
  public static void ShowRewardedAd(Action onSuccess)
  {
    if (instance == null)
    {
      Debug.LogWarning("[Ads] BannerAdController instance missing; granting reward without ad.");
      onSuccess?.Invoke();
      return;
    }
    instance.ShowRewardInternal(onSuccess);
  }

  void ShowRewardInternal(Action onSuccess)
  {
    if (!initialized)
    {
      Debug.LogWarning("[Ads] Ads not initialized yet; granting reward without ad.");
      onSuccess?.Invoke();
      return;
    }

    if (string.IsNullOrEmpty(rewardPlacementId))
    {
      Debug.LogWarning("[Ads] Reward placement ID missing; granting reward without ad.");
      onSuccess?.Invoke();
      return;
    }

    if (rewardLoading || rewardShowing)
    {
      Debug.Log("[Ads] Reward already loading/showing; queueing callback.");
      pendingRewardSuccess += onSuccess;
      return;
    }

    pendingRewardSuccess = onSuccess;
    rewardLoading = true;
    Advertisement.Load(rewardPlacementId, new RewardLoadListener(this));
  }

  void OnRewardLoaded()
  {
    rewardLoading = false;
    rewardShowing = true;
    Advertisement.Show(rewardPlacementId, new RewardShowListener(this));
  }

  void OnRewardFailed(string reason)
  {
    rewardLoading = false;
    rewardShowing = false;
    Debug.LogWarning($"[Ads] Reward load/show failed: {reason}. Granting reward.");
    pendingRewardSuccess?.Invoke();
    pendingRewardSuccess = null;
  }

  void OnRewardCompleted()
  {
    rewardShowing = false;
    pendingRewardSuccess?.Invoke();
    pendingRewardSuccess = null;
  }

  void OnRewardSkipped()
  {
    rewardShowing = false;
    pendingRewardSuccess = null;
  }

  void PrepareBanner()
  {
    Advertisement.Banner.SetPosition(bannerPosition);
    LoadBanner();
  }

  public void LoadBanner()
  {
    if (!initialized)
    {
      StartCoroutine(InitializeAndLoad());
      return;
    }

    if (loading) return;
    loading = true;

    var options = new BannerLoadOptions
    {
      loadCallback = () =>
      {
        loading = false;
        loadSucceeded = true;
        Debug.Log("[Ads] Banner loaded.");
        if (autoShowOnLoad) ShowBanner();
      },
      errorCallback = message =>
      {
        loading = false;
        loadSucceeded = false;
        Debug.LogWarning($"Banner load failed: {message}");
      }
    };

    Advertisement.Banner.Load(bannerPlacementId, options);
  }

  public void ShowBanner()
  {
    if (!initialized)
    {
      StartCoroutine(InitializeAndLoad());
      return;
    }

    if (!loadSucceeded)
    {
      Debug.LogWarning("[Ads] Banner not loaded yet. Calling LoadBanner first.");
      LoadBanner();
      return;
    }

    var options = new BannerOptions
    {
      showCallback = () =>
      {
        Debug.Log("Banner shown");
        showing = true;
        if (adjustCameraViewport) AdjustCameraForBanner(true);
        if (adjustCameraViewport) AdjustCanvasSafeArea(true);
      },
      hideCallback = () =>
      {
        Debug.Log("Banner hidden");
        showing = false;
        if (adjustCameraViewport) AdjustCameraForBanner(false);
        if (adjustCameraViewport) AdjustCanvasSafeArea(false);
      },
      clickCallback = () => Debug.Log("Banner clicked")
    };

    Advertisement.Banner.Show(bannerPlacementId, options);
  }

  public void HideBanner()
  {
    Advertisement.Banner.Hide(false);
    showing = false;
    AdjustCameraForBanner(false);
    AdjustCanvasSafeArea(false);
  }

  void AdjustCameraForBanner(bool show)
  {
    if (!adjustCameraViewport) return;
    if (!targetCamera) RefreshCamera();
    if (!targetCamera) return;

    if (!rectAdjusted)
    {
      originalCameraRect = targetCamera.rect;
      originalCameraPos = targetCamera.transform.position;
    }

    if (show)
    {
      float hNorm = Mathf.Clamp01(bannerPixelHeight / Mathf.Max(1f, Screen.height));
      targetCamera.rect = new Rect(0f, hNorm, 1f, 1f - hNorm);

      if (targetCamera.orthographic)
      {
        float worldOffset = targetCamera.orthographicSize * 2f * hNorm; // convert normalized screen height to world units
        targetCamera.transform.position = originalCameraPos + new Vector3(0f, worldOffset, 0f);
        bannerWorldOffset = worldOffset;
        if (verboseLogging)
          Debug.Log($"[Ads] AdjustCameraForBanner show: screenH={Screen.height}, hNorm={hNorm:F3}, worldOffset={worldOffset:F3}, camPos={targetCamera.transform.position}, camRect={targetCamera.rect}");
      }

      rectAdjusted = true;
    }
    else if (rectAdjusted)
    {
      targetCamera.rect = originalCameraRect;
      targetCamera.transform.position = originalCameraPos;
      bannerWorldOffset = 0f;
      rectAdjusted = false;
      if (verboseLogging)
        Debug.Log("[Ads] AdjustCameraForBanner hide: restored camera rect/pos.");
    }
  }

  void AdjustCanvasSafeArea(bool show)
  {
    if (!adjustCameraViewport) return;

    var canvases = FindObjectsOfType<Canvas>();
    float pixelOffset = bannerPixelHeight;

    foreach (var canvas in canvases)
    {
      if (!canvas.isRootCanvas) continue;
      if (canvas.renderMode == RenderMode.WorldSpace) continue;

      var rt = canvas.GetComponent<RectTransform>();
      if (!rt) continue;

      if (show)
      {
        if (!originalOffsetMin.ContainsKey(canvas))
        {
          originalOffsetMin[canvas] = rt.offsetMin;
          originalOffsetMax[canvas] = rt.offsetMax;
        }

        float scale = Mathf.Approximately(canvas.scaleFactor, 0f) ? 1f : canvas.scaleFactor;
        float bottom = pixelOffset / scale;
        rt.offsetMin = new Vector2(rt.offsetMin.x, rt.offsetMin.y + bottom);
      }
      else
      {
        if (originalOffsetMin.TryGetValue(canvas, out var min))
        {
          rt.offsetMin = min;
        }
        if (originalOffsetMax.TryGetValue(canvas, out var max))
        {
          rt.offsetMax = max;
        }
      }

      if (verboseLogging && show)
        Debug.Log($"[Ads] AdjustCanvasSafeArea {canvas.name}: pixelOffset={pixelOffset}, scale={canvas.scaleFactor}, newOffsetMin={rt.offsetMin}");
    }

    if (!show)
    {
      originalOffsetMin.Clear();
      originalOffsetMax.Clear();
    }
  }

  public void OnInitializationComplete()
  {
    initialized = true;
    Debug.Log("[Ads] Initialization complete.");
    PrepareBanner();
  }

  public void OnInitializationFailed(UnityAdsInitializationError error, string message)
  {
    initializing = false;
    Debug.LogError($"Unity Ads init failed: {error} - {message}");
  }

  public static float BannerWorldOffset => bannerWorldOffset;

  class RewardLoadListener : IUnityAdsLoadListener
  {
    readonly BannerAdController owner;
    public RewardLoadListener(BannerAdController o) { owner = o; }
    public void OnUnityAdsAdLoaded(string placementId) => owner.OnRewardLoaded();
    public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message) => owner.OnRewardFailed($"{error}:{message}");
  }

  class RewardShowListener : IUnityAdsShowListener
  {
    readonly BannerAdController owner;
    public RewardShowListener(BannerAdController o) { owner = o; }
    public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState showCompletionState)
    {
      if (showCompletionState == UnityAdsShowCompletionState.COMPLETED) owner.OnRewardCompleted();
      else owner.OnRewardSkipped();
    }
    public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message) => owner.OnRewardFailed($"{error}:{message}");
    public void OnUnityAdsShowStart(string placementId) { }
    public void OnUnityAdsShowClick(string placementId) { }
  }
}
