using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Lightweight portrait jigsaw controller that reuses the kit's piece generation logic
/// but keeps the camera/board fixed for 9:16 mobile play.
/// </summary>
public class MobilePuzzleGame : MonoBehaviour
{
    [Header("Config")]
    public MobilePuzzleConfig config;
    [Tooltip("Index of config.puzzles to load at startup.")]
    public int puzzleIndex;
    [Tooltip("Override the subElement mask. Leave empty to use config.subElementMask.")]
    public Texture2D overrideMask;
    [Header("Fallback (when config/puzzle missing)")]
    public Texture2D fallbackImage;
    public Texture2D fallbackMask;
    public int fallbackColumns = 4;
    public int fallbackRows = 6;
    public bool fallbackAllowRotation;
    public bool useFallbackWhenConfigEmpty = true;
    public Camera targetCamera;
    public bool autoStart = false;
    [Header("Guide")]
    [Tooltip("Alpha for faint guide image behind pieces when shown (via hint).")]
    [Range(0f, 1f)] public float guideAlpha = 0.15f;
    [Tooltip("If false, no transparent background is shown when using hints.")]
    public bool enableGuideBackground = false;
    [Tooltip("If <= 0, snap distance will be auto-sized to piece size.")] public float snapDistanceOverride = -1f;

    [Header("Board")]
    [Tooltip("Top padding for UI space (navigation bar)")]
    public float boardPaddingTop = 3.0f;
    [Tooltip("Bottom padding")]
    public float boardPaddingBottom = 0f;
    [Tooltip("Extra bottom margin (world units) to keep board clear for banners/controls.")]
    public float boardSafeMarginBottom = 4.0f;
    [Tooltip("Side padding (left/right)")]
    public float boardPaddingSides = 0.35f;
    [Tooltip("Extra right padding to keep pieces from hugging the edge.")]
    public float boardPaddingRightExtra = 0.35f;
    [Tooltip("Optional world-space scale applied to the whole puzzle after fitting.")]
    public float manualScale = 1f;
    [Tooltip("Extra vertical offset to nudge the board up/down.")]
    public float boardOffsetY = 0.6f;
    [Header("Spawn Area")]
    [Tooltip("Gap between board bottom and spawn area (world units).")]
    public float spawnAreaGap = 0.6f;
    [Tooltip("Vertical height of the area where pieces spawn (world units).")]
    public float spawnAreaHeight = 2.5f;
    [Tooltip("Banner 위쪽에 남길 최소 여유 (world units).")]
    public float spawnBottomPadding = 0.25f;
    [Header("Difficulty Override")]
    public int overrideColumns = -1;
    public int overrideRows = -1;
    public bool overrideAllowRotation = false;
    public bool useDifficultyOverride = false;
    [Header("Timer")]
    public float timeLimitSeconds = 120f;
    [Header("Debug")]
    public bool debugInput = true;
    [Header("Snap")]
    public float snapDistance = 0.35f;
    public float snapAngle = 8f;

    [Header("Events")]
    public UnityEvent onPuzzleCompleted;
    public UnityEvent<float> onTimerTick; // seconds
    [Header("Flow")]
    [Tooltip("When the puzzle is completed, return to the level select scene.")]
    public bool returnToSelectOnComplete = true;
    [Header("Board Frame")]
    [Tooltip("Draw a simple outline around the board so the target area is clear.")]
    public bool showBoardFrame = true;
    public Color boardFrameColor = new Color(1f, 1f, 1f, 0.35f);
    public float boardFrameWidth = 0.05f;
    [Tooltip("Margin added to board frame relative to puzzle size (0-0.1 recommended).")]
    public float boardFrameMargin = 0.01f;

    readonly List<MobilePuzzlePiece> pieces = new List<MobilePuzzlePiece>();
    Rect boardRect;
    GameObject puzzleRoot;
    GameObject boardFrame;
    SpriteRenderer guideRenderer;
    MobilePuzzlePiece dragging;
    Vector3 dragOffset;
    int sortingOrder = 10;
    float elapsedTime;
    bool completed;
    bool timeExpired;

    void Start()
    {
        EnsureTargetCamera();
        if (targetCamera) targetCamera.rect = new Rect(0f, 0f, 1f, 1f); // ensure full viewport (avoid dead input zones)
        if (!config)
            config = Resources.Load<MobilePuzzleConfig>("MobilePuzzleConfig");
        if (MobilePuzzleFlowState.pendingStart)
        {
            useDifficultyOverride = true;
            overrideColumns = MobilePuzzleFlowState.overrideCols;
            overrideRows = MobilePuzzleFlowState.overrideRows;
            overrideAllowRotation = MobilePuzzleFlowState.overrideRotation;
            timeLimitSeconds = MobilePuzzleFlowState.overrideTimeLimit;
            autoStart = true;
            MobilePuzzleFlowState.Clear();
        }

        if (autoStart) BuildFromConfig(puzzleIndex);
    }

    void Update()
    {
        if (pieces.Count == 0 || completed || timeExpired) return;

        elapsedTime += Time.deltaTime;
        if (timeLimitSeconds > 0f && elapsedTime >= timeLimitSeconds)
        {
            elapsedTime = timeLimitSeconds;
            timeExpired = true;
        }

        if (onTimerTick != null) onTimerTick.Invoke(elapsedTime);

        HandleInput();
    }

    public void BuildFromConfig(int index)
    {
        ClearExisting();
        if (!config)
        {
            if (TryFallback()) return;
            Debug.LogWarning("Missing MobilePuzzleConfig.");
            return;
        }

        if (config.puzzles == null || config.puzzles.Count == 0)
        {
            if (TryFallback()) return;
            Debug.LogWarning("No puzzles defined in config.");
            return;
        }

        puzzleIndex = Mathf.Clamp(index, 0, config.puzzles.Count - 1);
        var src = config.puzzles[puzzleIndex];
        var entry = new MobilePuzzleConfig.PuzzleEntry
        {
            id = src.id,
            image = src.image,
            columns = src.columns,
            rows = src.rows,
            imageScale = src.imageScale,
            allowRotation = src.allowRotation
        };

        if (useDifficultyOverride)
        {
            if (overrideColumns > 0) entry.columns = overrideColumns;
            if (overrideRows > 0) entry.rows = overrideRows;
            entry.allowRotation = overrideAllowRotation;
        }

        if (!entry.image)
        {
            Debug.LogWarning("Puzzle entry has no image assigned.");
            return;
        }

        Texture2D subElement = overrideMask ? overrideMask : config.subElementMask;
        if (!subElement)
        {
            Debug.LogWarning("No subElementMask provided. Assign your own edge mask texture.");
            return;
        }

        boardRect = BuildBoardRect();
        BuildPuzzle(entry, subElement);
        elapsedTime = 0f;
        completed = false;
        timeExpired = false;
    }

    void BuildPuzzle(MobilePuzzleConfig.PuzzleEntry entry, Texture2D subElement)
    {
        Texture2D sourceImage = entry.image;
        if (entry.imageScale != 1f)
        {
            sourceImage = TextureUtility.Scale(entry.image,
                Mathf.RoundToInt(entry.image.width * entry.imageScale),
                Mathf.RoundToInt(entry.image.height * entry.imageScale));
        }

        int baseSize = Mathf.Clamp(config.elementBaseSize, subElement.width * 2, subElement.width * 4);
        int ppu = Mathf.Clamp(config.pixelsPerUnit, 32, 1024);

        PuzzleElement[] grid = new PuzzleElement[entry.columns * entry.rows];
        GeneratePieces(entry.columns, entry.rows, subElement, baseSize, sourceImage, ref grid);

        Vector2 pieceBaseSize = new Vector2(sourceImage.width / (float)entry.columns / ppu,
            sourceImage.height / (float)entry.rows / ppu);
        Vector2 anchorOffset = new Vector2(entry.columns * pieceBaseSize.x * 0.5f, entry.rows * pieceBaseSize.y * 0.5f);

        float puzzleWidth = pieceBaseSize.x * entry.columns;
        float puzzleHeight = pieceBaseSize.y * entry.rows;

        float scaleToFit = Mathf.Min(boardRect.width / puzzleWidth, boardRect.height / puzzleHeight);
        scaleToFit *= 0.92f; // small margin
        scaleToFit *= manualScale;

        string rootName = string.IsNullOrEmpty(entry.id) ? entry.image.name : entry.id;
        puzzleRoot = new GameObject($"MobilePuzzle_{rootName}");
        puzzleRoot.transform.SetParent(transform, false);
        puzzleRoot.transform.localScale = Vector3.one * scaleToFit;
        // Place assembled center at board center so it matches the hint background area.
        Vector3 center = GetBoardCenterWorld();
        puzzleRoot.transform.position = new Vector3(center.x, center.y, 0f);
        if (enableGuideBackground)
            CreateGuideBackground(sourceImage, puzzleWidth, puzzleHeight, ppu);

        float autoSnapDistance = Mathf.Max(pieceBaseSize.x, pieceBaseSize.y) * scaleToFit * 0.8f;
        if (snapDistanceOverride > 0f)
            snapDistance = snapDistanceOverride;
        else
            snapDistance = autoSnapDistance;

        for (int y = 0; y < entry.rows; y++)
        {
            for (int x = 0; x < entry.columns; x++)
            {
                int id = y * entry.columns + x;
                GameObject piece = new GameObject($"piece_{x}x{y}");
                piece.transform.SetParent(puzzleRoot.transform, false);

                Vector3 localTarget = new Vector3(
                    x * pieceBaseSize.x - anchorOffset.x + pieceBaseSize.x * 0.5f,
                    anchorOffset.y - y * pieceBaseSize.y - pieceBaseSize.y * 0.5f,
                    0f);
                piece.transform.localPosition = localTarget;

                var renderer = piece.AddComponent<SpriteRenderer>();
                renderer.sprite = Sprite.Create(grid[id].texture,
                    new Rect(0, 0, grid[id].texture.width, grid[id].texture.height),
                    grid[id].pivot,  // 원래 pivot 사용 (조각마다 다름)
                    ppu);
                renderer.material = config.pieceMaterial ? config.pieceMaterial : renderer.material;

                SpriteRenderer shadowRenderer = null;
                if (config.useShadows)
                {
                    var shadow = new GameObject("Shadow");
                    shadow.transform.SetParent(piece.transform, false);
                    shadow.transform.localPosition = config.shadowOffset;
                    shadowRenderer = shadow.AddComponent<SpriteRenderer>();
                    shadowRenderer.sprite = renderer.sprite;
                    shadowRenderer.color = config.shadowColor;
                    shadowRenderer.sortingOrder = -1;
                }

                var collider = piece.AddComponent<BoxCollider2D>();
                collider.size = renderer.sprite.bounds.size;
                collider.offset = renderer.sprite.bounds.center;

                float randomRot = entry.allowRotation ? Random.Range(0, 4) * 90f : 0f;
                piece.transform.rotation = Quaternion.Euler(0f, 0f, randomRot);

                Vector3 worldTarget = puzzleRoot.transform.TransformPoint(localTarget);
                Vector3 shuffled = GetShuffledPosition(renderer.bounds.extents);
                piece.transform.position = shuffled;

                var mobilePiece = piece.AddComponent<MobilePuzzlePiece>();
                mobilePiece.index = id;
                mobilePiece.Init(renderer, shadowRenderer, worldTarget, entry.allowRotation ? 0f : 0f);
                mobilePiece.assembledMaterial = config.assembledMaterial;

                mobilePiece.SetSortingOrder(sortingOrder++);
                pieces.Add(mobilePiece);
            }
        }

        AlignAssembledCenterToBoard();
    }

    void HandleInput()
    {
        EnsureTargetCamera();
        if (!targetCamera) return;
        bool pointerDown = Input.GetMouseButtonDown(0);
        bool pointerHeld = Input.GetMouseButton(0);
        bool pointerUp = Input.GetMouseButtonUp(0);

        if (Input.touchSupported && Input.touchCount > 0)
        {
            var touch = Input.GetTouch(0);
            pointerDown = touch.phase == TouchPhase.Began;
            pointerHeld = touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary;
            pointerUp = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
        }

        Vector3 screenPoint = Input.touchSupported && Input.touchCount > 0
            ? (Vector3)Input.GetTouch(0).position
            : Input.mousePosition;

        // Normalize to camera's pixelRect to avoid dead zones from letterboxing.
        var pr = targetCamera.pixelRect;
        float vx = (screenPoint.x - pr.x) / pr.width;
        float vy = (screenPoint.y - pr.y) / pr.height;
        vx = Mathf.Clamp01(vx);
        vy = Mathf.Clamp01(vy);

        Ray ray = targetCamera.ViewportPointToRay(new Vector3(vx, vy, 0f));
        // Project ray onto z=0 plane for consistent 2D world coordinates
        float t = Mathf.Approximately(ray.direction.z, 0f) ? 0f : -ray.origin.z / ray.direction.z;
        Vector3 pointerWorld = ray.GetPoint(t);
        pointerWorld.z = 0f;

        // Always log on pointerDown to diagnose dead zones.
        if (pointerDown)
        {
        }

        if (pointerDown) TryPick(pointerWorld, ray, screenPoint, new Vector2(vx, vy));
        if (dragging && pointerHeld) Drag(pointerWorld);
        if (dragging && pointerUp) Release();
    }

    void TryPick(Vector3 pointerWorld, Ray screenRay, Vector3 rawScreen, Vector2 viewport01)
    {
        var hits = Physics2D.GetRayIntersectionAll(screenRay);
        if (hits == null || hits.Length == 0)
        {
            if (debugInput)
            return;
        }

        MobilePuzzlePiece best = null;
        int bestOrder = int.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var piece = hits[i].transform.GetComponentInParent<MobilePuzzlePiece>();
            if (piece == null || piece.placed) continue;
            int order = piece.spriteRenderer ? piece.spriteRenderer.sortingOrder : 0;
            if (order > bestOrder)
            {
                best = piece;
                bestOrder = order;
            }
        }

        if (best == null)
        {
            if (debugInput)
            return;
        }

        dragging = best;
        dragOffset = best.transform.position - pointerWorld;
        dragging.SetSortingOrder(++sortingOrder);

        if (debugInput)
        {
            var b = best.GetBounds();
        }
    }

    void Drag(Vector3 pointerWorld)
    {
        if (!dragging) return;
        Vector3 target = pointerWorld + dragOffset;
        target = ClampToView(target, dragging.GetBounds().extents);
        dragging.transform.position = target;
    }

    void Release()
    {
        if (!dragging) return;

        bool snapped = dragging.TrySnap(snapDistance, snapAngle);
        if (snapped) dragging.SetSortingOrder(5); // keep placed pieces behind active drag

        dragging = null;
        CheckCompletion();
    }

    Vector3 ClampToBoard(Vector3 position, Vector3 extents)
    {
        float minX = boardRect.xMin + extents.x;
        float maxX = boardRect.xMax - extents.x;
        float minY = boardRect.yMin + extents.y;
        float maxY = boardRect.yMax - extents.y;

        position.x = Mathf.Clamp(position.x, minX, maxX);
        position.y = Mathf.Clamp(position.y, minY, maxY);
        return position;
    }

    Vector3 GetShuffledPosition(Vector3 pieceExtents)
    {
        Rect spawnRect = GetSpawnRect(pieceExtents);
        float x = Random.Range(spawnRect.xMin, spawnRect.xMax);
        float y = Random.Range(spawnRect.yMin, spawnRect.yMax);
        return new Vector3(x, y, 0f);
    }

    Rect GetSpawnRect(Vector3 pieceExtents)
    {
        Rect viewRect = GetCameraViewRect();
        float spawnTop = boardRect.yMin - spawnAreaGap;
        float spawnBottom = spawnTop - spawnAreaHeight;
        float bottomLimit = viewRect.yMin + BannerAdController.BannerWorldOffset + spawnBottomPadding;

        float minX = Mathf.Max(boardRect.xMin + pieceExtents.x, viewRect.xMin + pieceExtents.x);
        float maxX = Mathf.Min(boardRect.xMax - boardPaddingRightExtra - pieceExtents.x, viewRect.xMax - pieceExtents.x);
        float minY = Mathf.Max(spawnBottom + pieceExtents.y, bottomLimit + pieceExtents.y);
        float maxY = Mathf.Min(spawnTop - pieceExtents.y, viewRect.yMax - pieceExtents.y);

        if (minX > maxX)
        {
            float centerX = boardRect.center.x;
            minX = centerX - pieceExtents.x;
            maxX = centerX + pieceExtents.x;
        }

        if (minY > maxY)
        {
            float centerY = spawnBottom + spawnAreaHeight * 0.5f;
            minY = centerY;
            maxY = centerY;
        }

        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    Rect BuildBoardRect()
    {
        EnsureTargetCamera();
        if (!targetCamera)
        {
            Debug.LogWarning("[MobilePuzzleGame] targetCamera missing; using default board rect.");
            return new Rect(0f, 0f, 10f, 10f);
        }
        float height = targetCamera.orthographicSize * 2f;
        float width = height * targetCamera.aspect;
        Vector3 boardCenter = GetCameraCenterWorld();
        if (BannerAdController.BannerWorldOffset > 0f)
            boardCenter.y += BannerAdController.BannerWorldOffset;
        boardCenter.y += boardOffsetY;
        float yOffset = (boardPaddingTop - boardPaddingBottom) * 0.5f; // re-center when padding is asymmetric
        float bottomPadding = boardPaddingBottom + boardSafeMarginBottom;
        if (BannerAdController.BannerWorldOffset > 0f)
            bottomPadding += BannerAdController.BannerWorldOffset;
        return new Rect(
            boardCenter.x - width * 0.5f + boardPaddingSides,
            boardCenter.y - height * 0.5f + bottomPadding + yOffset,
            width - boardPaddingSides * 2f,
            height - boardPaddingTop - bottomPadding
        );
    }

    Vector3 GetCameraCenterWorld()
    {
        EnsureTargetCamera();
        if (!targetCamera) return Vector3.zero;
        float zDistance = -targetCamera.transform.position.z; // distance to z=0 plane
        return targetCamera.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, zDistance));
    }

    Vector3 GetBoardCenterWorld()
    {
        if (boardRect.width > 0f && boardRect.height > 0f)
            return new Vector3(boardRect.center.x, boardRect.center.y, 0f);
        return GetCameraCenterWorld();
    }

    Rect GetCameraViewRect()
    {
        EnsureTargetCamera();
        if (!targetCamera) return new Rect(0f, 0f, 10f, 10f);
        float height = targetCamera.orthographicSize * 2f;
        var pixelRect = targetCamera.pixelRect;
        float aspect = (pixelRect.height > 0f) ? (pixelRect.width / pixelRect.height) : targetCamera.aspect;
        float width = height * aspect;
        Vector3 center = GetCameraCenterWorld();
        return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
    }

    void EnsureTargetCamera()
    {
        if (targetCamera) return;
        targetCamera = Camera.main;
        if (!targetCamera)
            targetCamera = FindObjectOfType<Camera>();
        if (!targetCamera)
        {
            var go = new GameObject("PuzzleCamera");
            targetCamera = go.AddComponent<Camera>();
            targetCamera.orthographic = true;
            targetCamera.orthographicSize = 5f;
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = Color.black;
            targetCamera.transform.position = new Vector3(0f, 0f, -10f);
        }
    }

    Vector3 ClampToView(Vector3 position, Vector3 extents)
    {
        Rect viewRect = GetCameraViewRect();
        Rect spawnRect = GetSpawnRect(extents);
        float marginX = extents.x * 1.5f;
        float marginY = extents.y * 1.5f;

        float minX = Mathf.Min(boardRect.xMin, Mathf.Min(spawnRect.xMin, viewRect.xMin)) - marginX + extents.x;
        float maxXUnion = Mathf.Max(boardRect.xMax, Mathf.Max(spawnRect.xMax, viewRect.xMax)) + marginX - extents.x;
        float rightLimit = Mathf.Min(
            boardRect.xMax - boardPaddingRightExtra + marginX - extents.x,
            viewRect.xMax - boardPaddingRightExtra + marginX - extents.x);
        float maxX = Mathf.Min(maxXUnion, rightLimit);

        float bottomLimit = viewRect.yMin + BannerAdController.BannerWorldOffset + spawnBottomPadding;
        float minY = Mathf.Max(bottomLimit + extents.y, Mathf.Min(boardRect.yMin, Mathf.Min(spawnRect.yMin, viewRect.yMin)) - marginY + extents.y);
        float maxY = Mathf.Max(boardRect.yMax, Mathf.Max(spawnRect.yMax, viewRect.yMax)) + marginY - extents.y;
        position.x = Mathf.Clamp(position.x, minX, maxX);
        position.y = Mathf.Clamp(position.y, minY, maxY);
        return position;
    }

    // Re-center puzzleRoot so the assembled puzzle bounds align with the board center.
    void AlignAssembledCenterToBoard()
    {
        if (pieces.Count == 0 || !puzzleRoot) return;

        Vector3 rootScale = puzzleRoot.transform.lossyScale;
        Bounds assembled = new Bounds();
        bool initialized = false;

        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (!piece || !piece.spriteRenderer || !piece.spriteRenderer.sprite) continue;

            Bounds spriteBounds = piece.spriteRenderer.sprite.bounds;
            Vector3 scaledExtents = new Vector3(
                spriteBounds.extents.x * rootScale.x,
                spriteBounds.extents.y * rootScale.y,
                spriteBounds.extents.z * rootScale.z);
            Vector3 worldCenter = piece.targetPosition + new Vector3(
                spriteBounds.center.x * rootScale.x,
                spriteBounds.center.y * rootScale.y,
                spriteBounds.center.z * rootScale.z);

            Vector3 min = worldCenter - scaledExtents;
            Vector3 max = worldCenter + scaledExtents;

            if (!initialized)
            {
                assembled = new Bounds(worldCenter, Vector3.zero);
                initialized = true;
            }

            assembled.Encapsulate(min);
            assembled.Encapsulate(max);
        }

        if (!initialized) return;

        Vector3 boardCenter = new Vector3(boardRect.center.x, boardRect.center.y, puzzleRoot.transform.position.z);
        Vector3 offset = boardCenter - assembled.center;
        puzzleRoot.transform.position += offset;

        // Keep target positions in sync after moving the root.
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (p == null) continue;
            p.targetPosition += offset;
        }

        // Shift assembled bounds by the applied offset so frame/guide line up
        assembled.center += offset;

        // Resize/reposition guide to match assembled bounds (tabs included).
        if (guideRenderer && guideRenderer.sprite)
        {
            Vector3 spriteSize = guideRenderer.sprite.bounds.size;
            if (spriteSize.x > 0f && spriteSize.y > 0f)
            {
                float scaleX = assembled.size.x / (spriteSize.x * rootScale.x);
                float scaleY = assembled.size.y / (spriteSize.y * rootScale.y);
                guideRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                guideRenderer.transform.position = assembled.center;
            }
        }

        // Draw frame tightly around assembled puzzle (with small margin)
        DrawBoardFrameFromBounds(assembled);
    }

    void DrawBoardFrameFromBounds(Bounds assembled)
    {
        if (!showBoardFrame) return;

        float marginX = assembled.size.x * boardFrameMargin;
        float marginY = assembled.size.y * boardFrameMargin;
        Rect rect = new Rect(
            assembled.min.x - marginX,
            assembled.min.y - marginY,
            assembled.size.x + marginX * 2f,
            assembled.size.y + marginY * 2f
        );

        DrawBoardFrameFromRect(rect);
    }

    void DrawBoardFrameFromRect(Rect rect)
    {
        if (!showBoardFrame) return;

        if (boardFrame)
        {
            if (Application.isPlaying) Destroy(boardFrame);
            else DestroyImmediate(boardFrame);
        }

        boardFrame = new GameObject("BoardFrame");
        boardFrame.transform.SetParent(transform, false);
        var lr = boardFrame.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 4;
        lr.startWidth = boardFrameWidth;
        lr.endWidth = boardFrameWidth;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = boardFrameColor;
        lr.endColor = boardFrameColor;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;

        lr.SetPosition(0, new Vector3(rect.xMin, rect.yMin, 0f));
        lr.SetPosition(1, new Vector3(rect.xMax, rect.yMin, 0f));
        lr.SetPosition(2, new Vector3(rect.xMax, rect.yMax, 0f));
        lr.SetPosition(3, new Vector3(rect.xMin, rect.yMax, 0f));
    }

    public void HintOnePiece()
    {
        if (completed || pieces.Count == 0 || timeExpired) return;

        List<MobilePuzzlePiece> pool = new List<MobilePuzzlePiece>();
        for (int i = 0; i < pieces.Count; i++)
            if (!pieces[i].placed) pool.Add(pieces[i]);

        if (pool.Count == 0) return;

        var pick = pool[Random.Range(0, pool.Count)];
        pick.transform.position = Vector3.Lerp(pick.transform.position, pick.targetPosition, 0.85f);
        pick.transform.rotation = Quaternion.Euler(0f, 0f, pick.targetRotation);
        pick.TrySnap(snapDistance, snapAngle);
        CheckCompletion();
    }

    void CheckCompletion()
    {
        for (int i = 0; i < pieces.Count; i++)
            if (!pieces[i].placed) return;

        if (completed) return;
        completed = true;
        MobilePuzzleFlowState.MarkLevelCompleted();
        StartCoroutine(CompletionPulse());
        if (onPuzzleCompleted != null) onPuzzleCompleted.Invoke();
        if (returnToSelectOnComplete)
            StartCoroutine(ExitToSelect());
    }

    // Guide image helpers
    void CreateGuideBackground(Texture2D sourceImage, float width, float height, float pixelsPerUnit)
    {
        if (!sourceImage) return;
        var guide = new GameObject("GuideBackground");
        guide.transform.SetParent(puzzleRoot.transform, false);
        guide.transform.localPosition = Vector3.zero;
        guideRenderer = guide.AddComponent<SpriteRenderer>();
        var guideSprite = Sprite.Create(sourceImage, new Rect(0, 0, sourceImage.width, sourceImage.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        guideRenderer.sprite = guideSprite;
        guideRenderer.color = new Color(1f, 1f, 1f, 0f); // hidden by default
        guideRenderer.sortingOrder = -10;

        Vector2 spriteSize = guideSprite.bounds.size;
        guide.transform.localScale = new Vector3(width / spriteSize.x, height / spriteSize.y, 1f);
    }


    public void SetGuideVisible(bool visible)
    {
        if (guideRenderer)
            guideRenderer.color = new Color(1f, 1f, 1f, visible ? guideAlpha : 0f);
    }

    public IEnumerator FlashGuide(float duration)
    {
        SetGuideVisible(true);
        yield return new WaitForSeconds(duration);
        SetGuideVisible(false);
    }

    bool TryFallback()
    {
        if (!useFallbackWhenConfigEmpty) return false;
        if (!fallbackImage || (!fallbackMask && !overrideMask))
        {
            Debug.LogWarning("Fallback requested but fallbackImage or mask missing.");
            return false;
        }

        var tempConfig = ScriptableObject.CreateInstance<MobilePuzzleConfig>();
        var entry = new MobilePuzzleConfig.PuzzleEntry
        {
            id = string.IsNullOrEmpty(fallbackImage.name) ? "fallback" : fallbackImage.name,
            image = fallbackImage,
            columns = Mathf.Max(2, fallbackColumns),
            rows = Mathf.Max(2, fallbackRows),
            allowRotation = fallbackAllowRotation,
            imageScale = 1f
        };

        tempConfig.puzzles.Add(entry);
        tempConfig.subElementMask = overrideMask ? overrideMask : fallbackMask;
        tempConfig.elementBaseSize = config ? config.elementBaseSize : 200;
        tempConfig.pixelsPerUnit = config ? config.pixelsPerUnit : 150;
        tempConfig.pieceMaterial = config ? config.pieceMaterial : null;
        tempConfig.assembledMaterial = config ? config.assembledMaterial : null;
        tempConfig.useShadows = config ? config.useShadows : true;
        tempConfig.shadowOffset = config ? config.shadowOffset : new Vector3(0.06f, -0.06f, 0);
        tempConfig.shadowColor = config ? config.shadowColor : new Color(0, 0, 0, 0.35f);

        config = tempConfig;
        puzzleIndex = 0;
        BuildFromConfig(0);
        return true;
    }

    IEnumerator CompletionPulse()
    {
        if (!puzzleRoot) yield break;
        float t = 0f;
        Vector3 baseScale = puzzleRoot.transform.localScale;
        while (t < 0.3f)
        {
            t += Time.deltaTime;
            float s = 1f + Mathf.Sin(t * Mathf.PI * 3f) * 0.04f;
            puzzleRoot.transform.localScale = baseScale * s;
            yield return null;
        }
        puzzleRoot.transform.localScale = baseScale;
    }

    IEnumerator ExitToSelect()
    {
        yield return new WaitForSeconds(0.6f);
        SceneManager.LoadScene("DifficultyScene");
    }

    void ClearExisting()
    {
        if (puzzleRoot)
        {
            if (Application.isPlaying) Destroy(puzzleRoot);
            else DestroyImmediate(puzzleRoot);
        }
        if (boardFrame)
        {
            if (Application.isPlaying) Destroy(boardFrame);
            else DestroyImmediate(boardFrame);
        }
        pieces.Clear();
        dragging = null;
        sortingOrder = 10;
        completed = false;
        timeExpired = false;
        elapsedTime = 0f;
    }

    // --- Piece generation (adapted from the kit's runtime generator) ---
    void GeneratePieces(int cols, int rows, Texture2D subElement, int baseSize, Texture2D image, ref PuzzleElement[] grid)
    {
        Random.InitState(System.DateTime.Now.Millisecond);
        Vector2 elementSizeRatio = new Vector2(image.width / (float)cols / baseSize, image.height / (float)rows / baseSize);
        Color[] subElementPixels = subElement.GetPixels();
        Color[] topPixels = subElementPixels;
        Color[] leftPixels = TextureUtility.Rotate90(subElementPixels, subElement.width, subElement.height, false);

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                int top = y > 0 ? -grid[(y - 1) * cols + x].bottom : 0;
                int left = x > 0 ? -grid[y * cols + x - 1].right : 0;
                int bottom = y < rows - 1 ? Random.Range(-1, 1) * 2 + 1 : 0;
                int right = x < cols - 1 ? Random.Range(-1, 1) * 2 + 1 : 0;

                grid[y * cols + x] = new PuzzleElement(
                    top, left, bottom, right,
                    baseSize,
                    subElement,
                    topPixels,
                    leftPixels
                );

                grid[y * cols + x].texture = Extract(image, grid[y * cols + x], x, y, baseSize,
                    elementSizeRatio);

                grid[y * cols + x].pivot = new Vector2(
                    grid[y * cols + x].pixelOffset.x / grid[y * cols + x].texture.width * elementSizeRatio.x,
                    1f - grid[y * cols + x].pixelOffset.y / grid[y * cols + x].texture.height * elementSizeRatio.y
                );
            }
        }
    }

    Texture2D Extract(Texture2D image, PuzzleElement element, int x, int y, int baseSize, Vector2 elementSizeRatio)
    {
        Color[] pixels = image.GetPixels(
            (int)((x * baseSize - element.pixelOffset.x) * elementSizeRatio.x),
            (int)(image.height - (y + 1) * baseSize * elementSizeRatio.y - element.pixelOffset.height * elementSizeRatio.y),
            (int)(element.maskWidth * elementSizeRatio.x),
            (int)(element.maskHeight * elementSizeRatio.y)
        );

        Texture2D result = new Texture2D(
            (int)(element.maskWidth * elementSizeRatio.x),
            (int)(element.maskHeight * elementSizeRatio.y));

        result.wrapMode = TextureWrapMode.Clamp;
        element.ApplyMask(pixels, ref result);
        return result;
    }


    // Allow UI buttons to switch puzzle index at runtime.
    public void SetPuzzle(int index)
    {
        BuildFromConfig(index);
    }

    public Texture2D CurrentImage
    {
        get
        {
            if (config && config.puzzles != null && config.puzzles.Count > 0 && puzzleIndex >= 0 && puzzleIndex < config.puzzles.Count)
                return config.puzzles[puzzleIndex].image;
            return fallbackImage;
        }
    }
}
