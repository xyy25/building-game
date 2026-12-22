using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 运行时生成并刷新 HUD。Canvas 为 Screen Space - Overlay，所有元素按 1920x1080 参考分辨率布局。
/// HUD 只读取 Main 的状态并通过 Main 的公开操作入口切换状态。
/// </summary>
public sealed class GameHud : MonoBehaviour
{
    private const string ControlHintText = "WASD 移动   ·   鼠标调整视角   ·   Alt 呼出鼠标   ·   左键选择   ·   右键快速建造";
    private const string WebGLResumeHintText = "鼠标已释放，点击画面重新锁定并继续";

    private static readonly Color PanelColor = new Color32(15, 23, 33, 244);
    private static readonly Color ButtonNeutral = new Color32(39, 55, 72, 255);
    private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.10f);
    private static readonly Color PanelEdgeColor = new Color(1f, 1f, 1f, 0.08f);
    private static readonly Color PrimaryText = new Color32(239, 244, 249, 255);
    private static readonly Color SecondaryText = new Color32(158, 175, 190, 255);
    private static readonly Color GoldColor = new Color32(255, 197, 84, 255);
    private static readonly Color FreeColor = new Color32(112, 215, 172, 255);
    private static readonly Color OccupiedColor = new Color32(255, 188, 108, 255);
    private static readonly Color BuildColor = new Color32(37, 136, 105, 255);
    private static readonly Color DemolishColor = new Color32(177, 79, 67, 255);
    private static readonly Color ResetColor = new Color32(196, 132, 42, 255);
    private static readonly Color DisabledBackground = new Color32(43, 52, 65, 255);
    private static readonly Color DisabledText = new Color32(112, 126, 141, 255);

    private Main _game;
    private Font _font;
    private Font _boldFont;
    private bool _wired;

    private GameObject _statusPanel;
    private GameObject _actionPanel;
    private GameObject _menuOverlay;
    private GameObject _webglStartOverlay;

    private Text _goldValue;
    private Text _cellCoord;
    private Text _cellState;
    private Text _buildLabel;
    private Text _demolishLabel;
    private Text _webglStartTitle;
    private Text _webglStartSubtitle;
    private Text _controlHintText;

    private Button _menuButton;
    private Button _closeButton;
    private Button _resetButton;
    private Button _buildButton;
    private Button _demolishButton;

    private void Awake()
    {
        LoadInterfaceFonts();
        EnsureEventSystem();
        BuildInterface();

        _game = GetComponent<Main>();
        if (_game != null) Bind(_game);
    }

    private void Start()
    {
        if (_game == null)
        {
            _game = GetComponent<Main>();
            if (_game != null) Bind(_game);
        }
    }

    public void Bind(Main game)
    {
        _game = game;

        if (!_wired)
        {
            _menuButton.onClick.AddListener(HandleMenuButton);
            _closeButton.onClick.AddListener(HandleCloseButton);
            _resetButton.onClick.AddListener(HandleResetButton);
            _buildButton.onClick.AddListener(HandleBuildButton);
            _demolishButton.onClick.AddListener(HandleDemolishButton);
            _wired = true;
        }

        Refresh();
    }

    private void HandleMenuButton()
    {
        if (_game != null) _game.OpenMenu();
    }

    private void HandleCloseButton()
    {
        if (_game != null) _game.CloseMenu();
    }

    private void HandleResetButton()
    {
        if (_game != null) _game.ResetGame();
    }

    private void HandleBuildButton()
    {
        if (_game != null) _game.TryBuildSelected();
    }

    private void HandleDemolishButton()
    {
        if (_game != null) _game.TryDemolishSelected();
    }

    public void SetMenuVisible(bool visible)
    {
        if (_menuOverlay == null) return;
        if (_menuOverlay.activeSelf != visible) _menuOverlay.SetActive(visible);
    }

    /// <summary>WebGL 只能在用户手势后申请鼠标锁定，所以先显示覆盖全屏的点击入口。</summary>
    public void SetWebGLStartGate(bool visible, bool resume)
    {
        if (_webglStartOverlay == null) return;

        if (visible)
        {
            _webglStartTitle.text = resume ? "点击画面继续" : "点击开始游戏";
            _webglStartSubtitle.text = resume
                ? "鼠标已释放，点击画面重新锁定并继续"
                : "点击后锁定鼠标并开始游玩";
        }

        if (_webglStartOverlay.activeSelf != visible) _webglStartOverlay.SetActive(visible);
    }

    /// <summary>非阻塞提示：WebGL 松开 Alt 后鼠标保持可用，点击画面才重新锁定。</summary>
    public void SetWebGLResumePending(bool pending)
    {
        if (_controlHintText == null) return;

        string text = pending ? WebGLResumeHintText : ControlHintText;
        if (_controlHintText.text != text) _controlHintText.text = text;
        Color color = pending ? GoldColor : SecondaryText;
        if (_controlHintText.color != color) _controlHintText.color = color;
    }

    public void Refresh()
    {
        if (_game == null || _goldValue == null) return;

        _goldValue.text = _game.Coins.ToString();

        Vector2Int? selected = _game.SelectedCell;
        bool hasSelection = selected.HasValue;
        if (_statusPanel.activeSelf != hasSelection) _statusPanel.SetActive(hasSelection);
        if (_actionPanel.activeSelf != hasSelection) _actionPanel.SetActive(hasSelection);

        if (!hasSelection) return;

        Vector2Int cell = selected.Value;
        _cellCoord.text = "坐标 (" + cell.x + ", 0, " + cell.y + ")";

        bool occupied = _game.IsOccupied(cell);
        _cellState.text = occupied ? "占用状态：已占用" : "占用状态：未占用";
        _cellState.color = occupied ? OccupiedColor : FreeColor;

        GameConfig activeConfig = _game.Config;
        bool canBuild = _game.CanBuildSelected;
        bool buildBlockedByCoins = !occupied && _game.Coins < activeConfig.buildCost;
        string buildHint = occupied ? "已占用" : (buildBlockedByCoins ? "金币不足" : "-" + activeConfig.buildCost + " 金币");
        ApplyActionButton(_buildButton, _buildLabel, canBuild, BuildColor,
            "建造\n<size=18>" + buildHint + "</size>");

        bool canDemolish = _game.CanDemolishSelected;
        string demolishHint = canDemolish ? "+" + activeConfig.demolishRefund + " 金币" : "无建筑";
        ApplyActionButton(_demolishButton, _demolishLabel, canDemolish, DemolishColor,
            "拆除\n<size=18>" + demolishHint + "</size>");
    }

    private static void ApplyActionButton(Button button, Text label, bool enabled, Color accent, string content)
    {
        button.interactable = enabled;
        Image background = button.targetGraphic as Image;
        if (background != null) background.color = enabled ? accent : DisabledBackground;
        label.color = enabled ? PrimaryText : DisabledText;
        label.text = content;
    }

    private void LoadInterfaceFonts()
    {
        // WebGL 无法访问用户操作系统字体，字体必须随工程打包（SIL OFL 的 Noto Sans SC）。
        _font = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
        _boldFont = Resources.Load<Font>("Fonts/NotoSansSC-Bold");

        if (_font == null)
        {
            Debug.LogError("[BuildingGame] 缺少内置字体 Resources/Fonts/NotoSansSC-Regular。");
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        if (_boldFont == null) _boldFont = _font;
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystem.transform.SetParent(null);
    }

    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject(
            "HudCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.layer = 5;
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)canvasObject.transform;

        BuildCrosshair(root);
        BuildCellStatusHud(root);
        BuildTopRightHud(root);
        BuildControlHint(root);
        BuildMenuOverlay(root);
        BuildWebGLStartGate(root);

        _statusPanel.SetActive(false);
        _actionPanel.SetActive(false);
        _menuOverlay.SetActive(false);
        _webglStartOverlay.SetActive(false);
    }

    private void BuildCrosshair(Transform parent)
    {
        RectTransform root = NewRect("Crosshair", parent);
        Pin(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));

        RectTransform haloH = NewRect("HaloHorizontal", root);
        Pin(haloH, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 4f));
        AddImage(haloH, new Color(0f, 0f, 0f, 0.55f));

        RectTransform haloV = NewRect("HaloVertical", root);
        Pin(haloV, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 30f));
        AddImage(haloV, new Color(0f, 0f, 0f, 0.55f));

        RectTransform lineH = NewRect("LineHorizontal", root);
        Pin(lineH, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 2f));
        AddImage(lineH, new Color(0.97f, 0.99f, 1f, 0.96f));

        RectTransform lineV = NewRect("LineVertical", root);
        Pin(lineV, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 22f));
        AddImage(lineV, new Color(0.97f, 0.99f, 1f, 0.96f));

        RectTransform dot = NewRect("CenterDot", root);
        Pin(dot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
        AddImage(dot, GoldColor);
    }

    private void BuildCellStatusHud(Transform parent)
    {
        RectTransform status = NewRect("CellStatusPanel", parent);
        Pin(status, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(360f, 112f));
        Image statusBackground = AddImage(status, PanelColor);
        AddOutline(statusBackground, PanelEdgeColor);
        _statusPanel = status.gameObject;

        RectTransform accent = NewRect("Accent", status);
        Pin(accent, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 112f));
        AddImage(accent, GoldColor);

        RectTransform title = NewRect("Title", status);
        Pin(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(300f, 24f));
        AddText(title, "格子信息", 16, GoldColor, TextAnchor.MiddleLeft, FontStyle.Bold);

        RectTransform coord = NewRect("CellCoord", status);
        Pin(coord, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -38f), new Vector2(326f, 34f));
        _cellCoord = AddText(coord, "坐标 (0, 0, 0)", 24, PrimaryText, TextAnchor.MiddleLeft, FontStyle.Bold);

        RectTransform state = NewRect("CellState", status);
        Pin(state, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -72f), new Vector2(326f, 28f));
        _cellState = AddText(state, "占用状态：未占用", 19, FreeColor, TextAnchor.MiddleLeft);

        RectTransform actions = NewRect("CellActions", parent);
        Pin(actions, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -146f), new Vector2(360f, 60f));
        _actionPanel = actions.gameObject;

        _buildButton = CreateButton(actions, "BuildButton", new Vector2(0f, 1f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(174f, 60f), out _buildLabel, 25);
        _demolishButton = CreateButton(actions, "DemolishButton", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(186f, 0f), new Vector2(174f, 60f), out _demolishLabel, 25);
    }

    private void BuildTopRightHud(Transform parent)
    {
        RectTransform group = NewRect("TopRightGroup", parent);
        Pin(group, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(306f, 58f));

        RectTransform currency = NewRect("CurrencyBar", group);
        Pin(currency, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(220f, 58f));
        Image currencyBackground = AddImage(currency, PanelColor);
        AddOutline(currencyBackground, PanelEdgeColor);

        RectTransform accent = NewRect("Accent", currency);
        Pin(accent, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 58f));
        AddImage(accent, GoldColor);

        RectTransform title = NewRect("CurrencyLabel", currency);
        Pin(title, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(60f, 34f));
        AddText(title, "金币", 18, GoldColor, TextAnchor.MiddleLeft, FontStyle.Bold);

        RectTransform value = NewRect("CurrencyValue", currency);
        Pin(value, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(130f, 42f));
        _goldValue = AddText(value, "0", 31, PrimaryText, TextAnchor.MiddleRight, FontStyle.Bold);

        _menuButton = CreateButton(group, "MenuButton", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(228f, 0f), new Vector2(78f, 58f), out Text menuLabel, 21);
        menuLabel.text = "菜单";
        _menuButton.targetGraphic.color = ButtonNeutral;
    }

    private void BuildControlHint(Transform parent)
    {
        RectTransform bar = NewRect("ControlsHint", parent);
        Pin(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(880f, 38f));
        Image background = AddImage(bar, new Color(0.06f, 0.09f, 0.12f, 0.72f));
        AddOutline(background, PanelEdgeColor);

        RectTransform label = NewRect("Label", bar);
        StretchFull(label);
        _controlHintText = AddText(label,
            ControlHintText,
            17, SecondaryText, TextAnchor.MiddleCenter);
    }

    private void BuildWebGLStartGate(Transform parent)
    {
        RectTransform overlay = NewRect("WebGLStartOverlay", parent);
        StretchFull(overlay);
        Image overlayBackground = AddImage(overlay, new Color(0.015f, 0.025f, 0.035f, 0.82f));
        overlayBackground.raycastTarget = true;

        PointerDownTrigger trigger = overlay.gameObject.AddComponent<PointerDownTrigger>();
        trigger.Pressed = HandleWebGLGatePressed;
        _webglStartOverlay = overlay.gameObject;

        RectTransform panel = NewRect("StartPanel", overlay);
        Pin(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 346f));
        Image panelBackground = AddImage(panel, new Color32(20, 30, 42, 255));
        AddOutline(panelBackground, PanelEdgeColor);

        RectTransform accent = NewRect("Accent", panel);
        Pin(accent, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(780f, 4f));
        AddImage(accent, GoldColor);

        RectTransform eyebrow = NewRect("Eyebrow", panel);
        Pin(eyebrow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(700f, 24f));
        AddText(eyebrow, "第一人称放置小游戏", 17, GoldColor, TextAnchor.MiddleCenter, FontStyle.Bold);

        RectTransform title = NewRect("Title", panel);
        Pin(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(680f, 62f));
        _webglStartTitle = AddText(title, "点击开始游戏", 44, PrimaryText, TextAnchor.MiddleCenter, FontStyle.Bold);

        RectTransform subtitle = NewRect("Subtitle", panel);
        Pin(subtitle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(680f, 28f));
        _webglStartSubtitle = AddText(subtitle, "点击后锁定鼠标并开始游玩", 19, SecondaryText, TextAnchor.MiddleCenter);

        RectTransform divider = NewRect("Divider", panel);
        Pin(divider, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(660f, 1f));
        AddImage(divider, DividerColor);

        RectTransform controls = NewRect("Controls", panel);
        Pin(controls, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(660f, 26f));
        AddText(controls, "WASD 移动   ·   鼠标调整视角   ·   Alt 呼出鼠标", 19, SecondaryText, TextAnchor.MiddleCenter);

        RectTransform mouse = NewRect("MouseActions", panel);
        Pin(mouse, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(660f, 30f));
        AddText(mouse, "左键选择   ·   右键快速建造", 21, GoldColor, TextAnchor.MiddleCenter, FontStyle.Bold);

        RectTransform footer = NewRect("Footer", panel);
        Pin(footer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -272f), new Vector2(700f, 24f));
        AddText(footer, "按 Esc 可释放鼠标锁定", 16, SecondaryText, TextAnchor.MiddleCenter);
    }

    private void HandleWebGLGatePressed()
    {
        if (_game != null) _game.OnWebGLGatePointerDown();
    }

    private void BuildMenuOverlay(Transform parent)
    {
        RectTransform overlay = NewRect("MenuOverlay", parent);
        StretchFull(overlay);
        Image overlayBackground = AddImage(overlay, new Color(0.015f, 0.025f, 0.035f, 0.68f));
        overlayBackground.raycastTarget = true;
        _menuOverlay = overlay.gameObject;

        RectTransform panel = NewRect("MenuPanel", overlay);
        Pin(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 264f));
        Image panelBackground = AddImage(panel, new Color32(20, 30, 42, 255));
        AddOutline(panelBackground, PanelEdgeColor);

        RectTransform accent = NewRect("Accent", panel);
        Pin(accent, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(480f, 4f));
        AddImage(accent, GoldColor);

        RectTransform title = NewRect("Title", panel);
        Pin(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -24f), new Vector2(260f, 44f));
        AddText(title, "菜单", 30, PrimaryText, TextAnchor.MiddleLeft, FontStyle.Bold);

        RectTransform divider = NewRect("Divider", panel);
        Pin(divider, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -80f), new Vector2(416f, 1f));
        AddImage(divider, DividerColor);

        _closeButton = CreateButton(panel, "CloseButton", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -16f), new Vector2(44f, 44f), out Text closeLabel, 32);
        closeLabel.text = "×";
        _closeButton.targetGraphic.color = new Color32(43, 59, 74, 255);

        _resetButton = CreateButton(panel, "ResetButton", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -102f), new Vector2(400f, 62f), out Text resetLabel, 25);
        resetLabel.text = "重置游戏";
        _resetButton.targetGraphic.color = ResetColor;

        RectTransform hint = NewRect("ResetHint", panel);
        Pin(hint, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(410f, 26f));
        AddText(hint, "清空建筑，恢复金币、玩家位置和视角", 16, SecondaryText, TextAnchor.MiddleCenter);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = 5;
        RectTransform rect = (RectTransform)gameObject.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Pin(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text AddText(RectTransform rect, string content, int fontSize, Color color, TextAnchor alignment, FontStyle style = FontStyle.Normal)
    {
        Text text = rect.gameObject.AddComponent<Text>();
        // 只保留“常规/粗体”两种需求，分别使用随工程打包的静态字重，避免依赖操作系统合成。
        text.font = style == FontStyle.Bold ? _boldFont : _font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Normal;
        text.color = color;
        text.alignment = alignment;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 0.95f;
        return text;
    }

    private static void AddOutline(Graphic graphic, Color color)
    {
        Outline outline = graphic.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = true;
    }

    private Button CreateButton(
        Transform parent,
        string name,
        Vector2 anchor,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        out Text label,
        int fontSize)
    {
        RectTransform rect = NewRect(name, parent);
        Pin(rect, anchor, pivot, anchoredPosition, size);

        Image background = AddImage(rect, ButtonNeutral);
        background.raycastTarget = true;
        AddOutline(background, PanelEdgeColor);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.14f, 1.14f, 1.14f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        RectTransform labelRect = NewRect("Label", rect);
        StretchFull(labelRect);
        label = AddText(labelRect, string.Empty, fontSize, PrimaryText, TextAnchor.MiddleCenter, FontStyle.Bold);
        return button;
    }
}
