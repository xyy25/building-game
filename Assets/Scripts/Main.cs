using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 放置玩法的场景编排入口：初始化、输入、建筑实例、视线状态以及重置。
/// </summary>
public class Main : MonoBehaviour
{
    private const float WebGLLockGraceSeconds = 0.6f;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void BuildingGameRequestPointerLock();

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void BuildingGameExitPointerLock();
#endif

    [Header("全局初始配置")]
    [SerializeField] private GameConfig config = new GameConfig();

    [Header("场景引用（由编辑器初始化工具绑定）")]
    [SerializeField] private Transform mapRoot;
    [SerializeField] private Transform ground;
    [SerializeField] private FirstPersonPlayer player;
    [SerializeField] private GameHud hud;
    [SerializeField] private GameObject buildingPrefab;
    [SerializeField] private GameObject cellOutlinePrefab;
    [SerializeField] private Material selectedOutlineMaterial;
    [SerializeField] private Material pendingOutlineMaterial;

    private GameConfig _runConfig;
    private GridGameState _state;
    private readonly Dictionary<Vector2Int, List<GameObject>> _buildingViews =
        new Dictionary<Vector2Int, List<GameObject>>();

    private CellOutlineView _selectedOutline;
    private CellOutlineView _pendingOutline;
    private Vector2Int? _selectedCell;
    private Vector2Int? _pendingCell;
    private bool _menuOpen;
    private bool _altHeld;
    private bool _initialized;
    private bool _webglGateVisible;
    private bool _webglLockRequestPending;
    private float _webglLockRequestTime;
    private int _webglSkipInputFrame = -1;
    private bool _webglPointerLocked;
    private float _webglLookResumeTime;
    private bool _webglAwaitingResume;

    public GameConfig Config => _runConfig != null ? _runConfig : config;
    public int Width => Config.Width;
    public int Depth => Config.Depth;
    public int Coins => _state != null ? _state.Coins : (config != null ? config.initialCoins : 0);
    public Vector2Int? SelectedCell => _selectedCell;
    public Vector2Int? PendingCell => _pendingCell;
    public bool IsMenuOpen => _menuOpen;
    public bool IsCursorFree => _webglGateVisible || _webglAwaitingResume || _menuOpen || _altHeld;
    public bool IsWebGLStartGateVisible => _webglGateVisible;
    public bool IsWebGLResumePending => _webglAwaitingResume;
    public bool HasSelectedCell => _selectedCell.HasValue;
    public bool CanBuildSelected => _state != null && _selectedCell.HasValue && _state.CanBuild(_selectedCell.Value);
    public bool CanDemolishSelected => _state != null && _selectedCell.HasValue && _state.CanDemolish(_selectedCell.Value);

    public int BuildingCountAt(Vector2Int cell)
    {
        return _state != null ? _state.GetBuildingCount(cell) : 0;
    }

    public bool IsOccupied(Vector2Int cell)
    {
        return _state != null && _state.IsOccupied(cell);
    }

    public Vector3 CellCenterWorld(Vector2Int cell)
    {
        return new Vector3(cell.x + 0.5f, 0f, cell.y + 0.5f);
    }

    private void OnValidate()
    {
        if (config == null) config = new GameConfig();
        config.Sanitize();
    }

    private void Start()
    {
        ConfigureWebGLCursorMode();

        if (config == null) config = new GameConfig();
        config.Sanitize();

        // 配置只决定开局与重置时的状态；运行中的临时 Inspector 修改不影响本次重置快照。
        _runConfig = config.Clone();
        if (IsWebGLPlayer())
            WebGLConfigOverrides.ApplyFromUrl(_runConfig, Application.absoluteURL);
        _runConfig.Sanitize();
        if (IsWebGLPlayer())
            WebGLConfigOverrides.LogEffectiveConfig(_runConfig);

        ResolveSceneReferences();
        if (!ValidateSetup()) return;

        _state = new GridGameState(_runConfig);
        CreateOutlineInstances();

        hud.Bind(this);
        _initialized = true;
        ResetGame();
    }

    private void Update()
    {
        if (!_initialized) return;

        if (_webglGateVisible)
        {
            CheckWebGLPointerLockTimeout();
            _altHeld = false;
            _pendingCell = null;
            ApplyCursor(true);
            RefreshPresentation();
            return;
        }

        _altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool cursorFree = _menuOpen || _altHeld;

        if (cursorFree)
        {
            // 使用 HUD 或菜单时不从中心准星发起世界交互。
            _webglAwaitingResume = false;
            _webglLockRequestPending = false;
            ReleaseWebGLPointerLock();
            ApplyCursor(true);
            if (hud != null) hud.SetWebGLResumePending(false);
            _pendingCell = null;
            RefreshPresentation();
            return;
        }

        if (IsWebGLPlayer())
        {
            // 刚点击开始/继续的这一帧不读取视角轴，也不把这次点击当作世界操作。
            if (Time.frameCount <= _webglSkipInputFrame)
            {
                _pendingCell = null;
                RefreshPresentation();
                return;
            }

            // WebGL 下以模板 pointerlockchange/error 回传的状态为准。
            if (!_webglPointerLocked)
            {
                // Alt/菜单释放鼠标后，浏览器不允许仅凭 Update 自动重新锁定。
                // 保持鼠标可用（不弹全屏门控），只显示非阻塞提示；点击画面时再请求。
                _webglAwaitingResume = true;
                if (CheckWebGLPointerLockTimeout()) return;
                if (hud != null) hud.SetWebGLResumePending(!_webglLockRequestPending);
                if (_webglLockRequestPending) return;

                if (Input.GetMouseButtonDown(0) && !IsPointerOverUi())
                {
                    BeginWebGLPointerLockRequest();
                    if (hud != null) hud.SetWebGLResumePending(false);
                }

                _pendingCell = null;
                RefreshPresentation();
                return;
            }

            _webglLockRequestPending = false;
            _webglAwaitingResume = false;
            if (hud != null) hud.SetWebGLResumePending(false);

            // 锁定切换后短暂等待，避免浏览器把指针归中产生的鼠标增量带动视角。
            if (Time.unscaledTime < _webglLookResumeTime)
            {
                _pendingCell = null;
                RefreshPresentation();
                return;
            }
        }

        ApplyCursor(false);
        player.AddMouseLook(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));

        float horizontal = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float vertical = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        player.Move(new Vector2(horizontal, vertical), Time.deltaTime);

        _pendingCell = FindPendingCell();
        HandleWorldMouseButtons();

        RefreshPresentation();
    }

    private static bool IsWebGLPlayer()
    {
        return Application.platform == RuntimePlatform.WebGLPlayer;
    }

    private static bool IsPointerOverUi()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void BeginWebGLPointerLockRequest()
    {
        if (!IsWebGLPlayer() || _webglLockRequestPending || _webglPointerLocked) return;

        _webglLockRequestPending = true;
        _webglLockRequestTime = Time.unscaledTime;
        _webglSkipInputFrame = Time.frameCount + 1;
#if UNITY_WEBGL && !UNITY_EDITOR
        // 直接调用模板函数，绕开 Emscripten 的延迟队列，确保仍处在本次点击的激活窗口内。
        BuildingGameRequestPointerLock();
#endif
    }

    private bool CheckWebGLPointerLockTimeout()
    {
        if (!_webglLockRequestPending) return false;
        if (Time.unscaledTime - _webglLockRequestTime < WebGLLockGraceSeconds) return false;

        _webglLockRequestPending = false;
        if (!_webglGateVisible) ShowWebGLGate(true);
        return true;
    }

    private void ReleaseWebGLPointerLock()
    {
        if (!IsWebGLPlayer()) return;

        _webglLockRequestPending = false;
        if (!_webglPointerLocked) return;

        _webglPointerLocked = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        BuildingGameExitPointerLock();
#endif
    }

    private static void ConfigureWebGLCursorMode()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // 不再依赖 Unity 内部的 sticky 锁定；锁定状态由模板事件通知 Main。
        if (IsWebGLPlayer()) WebGLInput.stickyCursorLock = false;
#endif
    }

    /// <summary>WebGL 门控遮罩上的点击入口；只能在浏览器的用户手势处理中调用。</summary>
    public void OnWebGLGatePointerDown()
    {
        if (!_initialized || !_webglGateVisible || !IsWebGLPlayer()) return;
        if (_webglLockRequestPending) return;

        BeginWebGLPointerLockRequest();
        RefreshPresentation();
    }

    private void ShowWebGLGate(bool resume)
    {
        _webglGateVisible = true;
        _webglPointerLocked = false;
        _webglLookResumeTime = 0f;
        _webglLockRequestPending = false;
        _webglAwaitingResume = false;
        _pendingCell = null;
        _altHeld = false;
        if (hud != null) hud.SetWebGLStartGate(true, resume);
        if (hud != null) hud.SetWebGLResumePending(false);
        ApplyCursor(true);
        RefreshPresentation();
    }

    // 以下三个方法由 WebGL 模板的 pointerlockchange / pointerlockerror 通过 SendMessage 调用。
    [UnityEngine.Scripting.Preserve]
    public void OnWebGLPointerLockAcquired()
    {
        if (!IsWebGLPlayer()) return;
        _webglPointerLocked = true;
        _webglLockRequestPending = false;
        _webglAwaitingResume = false;
        _webglSkipInputFrame = Time.frameCount + 1;
        _webglLookResumeTime = Time.unscaledTime + 0.15f;
        if (_webglGateVisible)
        {
            _webglGateVisible = false;
            if (hud != null) hud.SetWebGLStartGate(false, false);
        }
        if (hud != null) hud.SetWebGLResumePending(false);
    }

    [UnityEngine.Scripting.Preserve]
    public void OnWebGLPointerLockLost()
    {
        if (!IsWebGLPlayer()) return;
        _webglPointerLocked = false;
        _webglLockRequestPending = false;
        if (!_webglGateVisible && !_menuOpen && !_altHeld && !_webglAwaitingResume) ShowWebGLGate(true);
    }

    [UnityEngine.Scripting.Preserve]
    public void OnWebGLPointerLockFailed()
    {
        if (!IsWebGLPlayer()) return;
        // 只处理属于当前请求的失败；Alt 主动释放后的旧 Promise 拒绝不应再弹门控。
        if (!_webglLockRequestPending && !_webglGateVisible) return;
        _webglPointerLocked = false;
        _webglLockRequestPending = false;
        if (!_webglGateVisible && !_menuOpen && !_altHeld) ShowWebGLGate(true);
    }

    private Vector2Int? FindPendingCell()
    {
        if (player == null || player.ViewCamera == null) return null;

        if (CellTargeting.TryGetCell(
                player.ViewCamera,
                Config,
                out Vector2Int cell,
                out _, 
                out _))
        {
            return cell;
        }

        return null;
    }

    private void HandleWorldMouseButtons()
    {
        // 左键：有候选格就选中它，否则取消选中。
        if (Input.GetMouseButtonDown(0))
            _selectedCell = _pendingCell;

        // 右键：只对未占用且金币足够的待操作格建造；其他情况无效果。
        if (Input.GetMouseButtonDown(1) && _pendingCell.HasValue)
            BuildAtInternal(_pendingCell.Value);
    }

    private void ApplyCursor(bool cursorFree)
    {
        // WebGL 的 Pointer Lock 完全由模板负责；Update 里改 Cursor.lockState 既不能可靠取得锁定，
        // 还会触发 Emscripten 延迟队列。
        if (IsWebGLPlayer()) return;

        CursorLockMode target = cursorFree ? CursorLockMode.None : CursorLockMode.Locked;
        if (Cursor.lockState != target) Cursor.lockState = target;
        if (Cursor.visible != cursorFree) Cursor.visible = cursorFree;
    }

    private void CreateOutlineInstances()
    {
        _selectedOutline = InstantiateOutline("SelectedCellOutline", selectedOutlineMaterial);
        _pendingOutline = InstantiateOutline("PendingCellOutline", pendingOutlineMaterial);
    }

    private CellOutlineView InstantiateOutline(string instanceName, Material material)
    {
        GameObject instance = Instantiate(cellOutlinePrefab, transform, false);
        instance.name = instanceName;

        CellOutlineView view = instance.GetComponent<CellOutlineView>();
        if (view == null) view = instance.AddComponent<CellOutlineView>();
        view.SetMaterial(material);
        view.SetVisible(false);
        return view;
    }

    private bool BuildAtInternal(Vector2Int cell)
    {
        if (_state == null || !_state.CanBuild(cell)) return false;

        // 先创建实例；只有确实创建成功才提交金币与占用状态。
        GameObject instance = Instantiate(buildingPrefab, mapRoot, false);
        if (instance == null) return false;

        if (!_state.TryBuild(cell))
        {
            Destroy(instance);
            return false;
        }

        instance.name = "Building [" + cell.x + ", " + cell.y + "]";
        instance.transform.position = CellCenterWorld(cell);
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        if (!_buildingViews.TryGetValue(cell, out List<GameObject> views))
        {
            views = new List<GameObject>();
            _buildingViews.Add(cell, views);
        }
        views.Add(instance);
        return true;
    }

    private bool DemolishAtInternal(Vector2Int cell)
    {
        if (_state == null || !_state.TryDemolish(cell, out _)) return false;

        // 拆除按格进行：清除该格的全部实例，金币只在状态事务里返还一次。
        if (_buildingViews.TryGetValue(cell, out List<GameObject> views))
        {
            foreach (GameObject view in views)
            {
                if (view != null) Destroy(view);
            }
            _buildingViews.Remove(cell);
        }

        return true;
    }

    public bool TryBuildAt(Vector2Int cell)
    {
        if (!_initialized) return false;
        bool changed = BuildAtInternal(cell);
        RefreshPresentation();
        return changed;
    }

    public bool TryDemolishAt(Vector2Int cell)
    {
        if (!_initialized) return false;
        bool changed = DemolishAtInternal(cell);
        RefreshPresentation();
        return changed;
    }

    public bool TryBuildSelected()
    {
        if (!_initialized || !_selectedCell.HasValue) return false;
        bool changed = BuildAtInternal(_selectedCell.Value);
        RefreshPresentation();
        return changed;
    }

    public bool TryDemolishSelected()
    {
        if (!_initialized || !_selectedCell.HasValue) return false;
        bool changed = DemolishAtInternal(_selectedCell.Value);
        RefreshPresentation();
        return changed;
    }

    public bool SelectCell(Vector2Int cell)
    {
        if (!_initialized || !Config.IsInside(cell)) return false;
        _selectedCell = cell;
        RefreshPresentation();
        return true;
    }

    public void ClearSelection()
    {
        if (!_initialized) return;
        _selectedCell = null;
        RefreshPresentation();
    }

    public void OpenMenu()
    {
        if (!_initialized || _webglGateVisible) return;
        _menuOpen = true;
        _webglAwaitingResume = false;
        _pendingCell = null;
        if (hud != null) hud.SetMenuVisible(true);
        ReleaseWebGLPointerLock();
        ApplyCursor(true);
        RefreshPresentation();
    }

    public void CloseMenu()
    {
        if (!_initialized) return;
        _menuOpen = false;
        if (hud != null) hud.SetMenuVisible(false);
        if (IsWebGLPlayer())
        {
            if (!_altHeld && !_webglGateVisible)
            {
                // 关闭按钮本身就是用户手势；直接向模板申请锁定，避免落回 Update 的延迟队列。
                _webglAwaitingResume = true;
                BeginWebGLPointerLockRequest();
            }
        }
        else
        {
            ApplyCursor(_altHeld);
        }
        RefreshPresentation();
    }

    /// <summary>从菜单或自动化入口调用；清空动态状态并恢复配置快照的初始值。</summary>
    public void ResetGame()
    {
        if (_state == null) return;

        foreach (KeyValuePair<Vector2Int, List<GameObject>> pair in _buildingViews)
        {
            foreach (GameObject view in pair.Value)
            {
                if (view != null) Destroy(view);
            }
        }
        _buildingViews.Clear();

        _state.Reset();
        _selectedCell = null;
        _pendingCell = null;
        _menuOpen = false;

        if (hud != null) hud.SetMenuVisible(false);
        ApplyGroundLayout();
        if (player != null) player.ResetToSpawn(_runConfig.playerSpawnCell);

        if (IsWebGLPlayer())
        {
            ReleaseWebGLPointerLock();
            _altHeld = false;
            _webglGateVisible = true;
            _webglPointerLocked = false;
            _webglLookResumeTime = 0f;
            _webglLockRequestPending = false;
            _webglAwaitingResume = false;
            if (hud != null) hud.SetWebGLStartGate(true, false);
            if (hud != null) hud.SetWebGLResumePending(false);
            ApplyCursor(true);
        }
        else
        {
            _webglGateVisible = false;
            _webglPointerLocked = false;
            _webglLockRequestPending = false;
            _webglAwaitingResume = false;
            ApplyCursor(_altHeld);
        }

        RefreshPresentation();
    }

    private void ApplyGroundLayout()
    {
        if (ground == null) return;

        MeshFilter filter = ground.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return;

        Bounds bounds = filter.sharedMesh.bounds;
        if (bounds.size.x <= 0f || bounds.size.z <= 0f) return;

        float sx = Width / bounds.size.x;
        float sz = Depth / bounds.size.z;

        ground.localRotation = Quaternion.identity;
        ground.localScale = new Vector3(sx, 1f, sz);
        ground.localPosition = new Vector3(
            Width * 0.5f - bounds.center.x * sx,
            0f,
            Depth * 0.5f - bounds.center.z * sz);
    }

    private void RefreshPresentation()
    {
        UpdateOutlineIndicators();
        if (hud != null) hud.Refresh();
    }

    private void UpdateOutlineIndicators()
    {
        if (_selectedOutline != null)
        {
            bool showSelected = _selectedCell.HasValue &&
                (!_pendingCell.HasValue || _pendingCell.Value != _selectedCell.Value);
            _selectedOutline.SetVisible(showSelected);
            if (showSelected)
            {
                _selectedOutline.transform.position = CellCenterWorld(_selectedCell.Value);
                _selectedOutline.transform.rotation = Quaternion.identity;
            }
        }

        if (_pendingOutline != null)
        {
            bool showPending = _pendingCell.HasValue;
            _pendingOutline.SetVisible(showPending);
            if (showPending)
            {
                _pendingOutline.transform.position = CellCenterWorld(_pendingCell.Value);
                _pendingOutline.transform.rotation = Quaternion.identity;
            }
        }
    }

    private void ResolveSceneReferences()
    {
        if (hud == null) hud = GetComponent<GameHud>();

        if (mapRoot == null)
        {
            GameObject mapObject = GameObject.Find("Map");
            if (mapObject != null) mapRoot = mapObject.transform;
        }

        if (ground == null && mapRoot != null)
            ground = mapRoot.Find("Ground");

        if (player == null)
            player = FindObjectOfType<FirstPersonPlayer>();
    }

    private bool ValidateSetup()
    {
        bool valid = true;

        if (mapRoot == null) { Debug.LogError("[BuildingGame] 缺少 Map 引用。"); valid = false; }
        if (ground == null) { Debug.LogError("[BuildingGame] 缺少 Ground 引用。"); valid = false; }
        if (player == null) { Debug.LogError("[BuildingGame] 缺少 FirstPersonPlayer 引用。"); valid = false; }
        if (hud == null) { Debug.LogError("[BuildingGame] 缺少 GameHud 引用。"); valid = false; }
        if (buildingPrefab == null) { Debug.LogError("[BuildingGame] 缺少 Building Prefab 引用。"); valid = false; }
        if (cellOutlinePrefab == null) { Debug.LogError("[BuildingGame] 缺少 CellOutline Prefab 引用。"); valid = false; }
        if (selectedOutlineMaterial == null) { Debug.LogError("[BuildingGame] 缺少红色线框材质引用。"); valid = false; }
        if (pendingOutlineMaterial == null) { Debug.LogError("[BuildingGame] 缺少黄色线框材质引用。"); valid = false; }

        if (!valid) enabled = false;
        return valid;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!IsWebGLPlayer() && hasFocus && _initialized && !_menuOpen && !_altHeld && !_webglGateVisible)
            ApplyCursor(false);
    }

    private void OnDestroy()
    {
        if (_initialized)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
