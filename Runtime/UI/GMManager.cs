using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace UniGM
{
    /// <summary>
    /// 运行时 GM 窗口。界面用 UI Toolkit 绘制，帧率和日志缓冲与窗口是否打开无关。
    /// </summary>
    internal sealed class GMManager : MonoBehaviour
    {
        private const string PrefX = "Game.GM.WinX";
        private const string PrefY = "Game.GM.WinY";
        private const string PrefW = "Game.GM.WinW";
        private const string PrefH = "Game.GM.WinH";
        private const string PrefTab = "Game.GM.Tab";
        private const string PrefPillX = "Game.GM.PillX";
        private const string PrefPillY = "Game.GM.PillY";

        private static GMManager _instance;

        private readonly GmTheme _theme = new GmTheme();
        private readonly DebugConsoleView _debug = new DebugConsoleView();
        private readonly GmConsoleView _command = new GmConsoleView();
        private readonly PerformanceView _stats = new PerformanceView();
        private readonly GmClick[] _tabs = new GmClick[3];

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _window;
        private VisualElement _titleBar;
        private VisualElement _tabBar;
        private VisualElement _content;
        private GmClick _close;
        private Label _title;
        private Label _shortcut;
        private ResizeEdge _resizeEdge;
        private ResizeEdge _hoverEdge;
        private Rect _resizeStartRect;
        private Vector2 _resizeStartPointer;
        private VisualElement _resizeHandle;
        private VisualElement _pill;
        private Label _pillLabel;

        private Rect _windowRect;
        private float _appliedScale = -1f;
        private int _tab;
        private bool _visible;
        private bool _uiReady;
        private bool _toggleRequested;
        private bool _showRequested;
        private bool _hideRequested;
        private int _tabRequest = -1;
        private bool _f1Held;
        private bool _escapeHeld;
        private bool _focusInput;
        private int _gesture;
        private Vector2 _dragOffset;
        private Vector2 _pillPos;
        private Vector2 _pillDown;
        private Vector2 _pillOffset;
        private bool _pillMoved;
        private bool _eventsReady;

        internal static void Ensure()
        {
            if (!Application.isPlaying || _instance != null)
                return;

            GameObject host = new GameObject("[GM]");
            GMManager manager = host.AddComponent<GMManager>();
            DontDestroyOnLoad(host);
            MarkRuntimeOnly(host, manager);
        }

        private static void MarkRuntimeOnly(GameObject host, GMManager manager)
        {
            host.hideFlags = HideFlags.HideInHierarchy;
            manager.hideFlags = HideFlags.HideInHierarchy;
        }

        private void Awake()
        {
            if (!Application.isPlaying)
            {
                DestroyImmediate(gameObject);
                return;
            }

            MarkRuntimeOnly(gameObject, this);
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            _command.LoadHistory();
            CreateDocument();
        }

        private void OnDestroy()
        {
            bool owner = _instance == this;
            if (owner)
                _instance = null;

            if (!owner)
                return;

            _command.SaveHistory();
            GmLogHub.Unsubscribe();
            GM.SetTyping(false);
            DetachPanel();
        }

        private void OnDisable()
        {
            DetachPanel();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_uiReady)
                return;

            // 拖拽时指针常离开细边，每帧强制纹理光标，避免回落到默认箭头闪烁。
            ResizeEdge edge = _gesture == 2 ? _resizeEdge : _hoverEdge;
            if (edge != ResizeEdge.None)
                ResizeCursor.Force(edge);
            else
                ResizeCursor.ClearForce();
        }

        private void DetachPanel()
        {
            if (_root != null)
                _root.RemoveFromHierarchy();
            if (_document != null)
                _document.panelSettings = null;
            _document = null;
            _root = null;
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                DestroyImmediate(gameObject);
                return;
            }

            _stats.Sample(_visible);
            if (!_uiReady)
                return;

            UpdateScale();
            if (!_eventsReady)
            {
                EnsureEventSystem();
                _eventsReady = true;
            }

            TrackHotkeys();
            ApplyRequests();
            if (_gesture != 0 && !GmInput.GetDragOrResizeGMPointerTriggered(out _))
                EndGesture();

            _debug.Tick(_visible);
            _command.Tick(_visible && _tab == 1);
            _stats.Refresh(_visible && _tab == 2);
            GM.SetTyping(_visible && _tab == 1 && _command.WantsTyping);
        }

        private void CreateDocument()
        {
            PanelSettings panel = GmRuntimeAssets.LoadPanelSettings();
            if (panel == null || panel.themeStyleSheet == null)
            {
                Debug.LogError("UniGM 找不到 GmRuntimeAssets / GmPanelSettings，GM 界面不会创建。");
                return;
            }

            UpdateScale();
            _document = gameObject.AddComponent<UIDocument>();
            _document.hideFlags = HideFlags.HideInHierarchy;
            _document.panelSettings = panel;

            _root = _document.rootVisualElement;
            _root.name = "gm-root";
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0f;
            _root.style.right = 0f;
            _root.style.top = 0f;
            _root.style.bottom = 0f;

            BuildWindow();
            BuildPill();
            _debug.Build(_theme);
            _command.Build(_theme);
            _stats.Build(_theme);
            _content.Add(_debug.Root);
            _content.Add(_command.Root);
            _content.Add(_stats.Root);

            LoadWindow();
            LoadPill();
            ApplyRect();
            ApplyTab();
            SetWindowVisible(false);
            _visible = false;
            _uiReady = true;
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null)
                return;

            EventSystem system = gameObject.AddComponent<EventSystem>();
            InputSystemUIInputModule module = gameObject.AddComponent<InputSystemUIInputModule>();
            system.hideFlags = HideFlags.HideAndDontSave;
            module.hideFlags = HideFlags.HideAndDontSave;
        }

        private void UpdateScale()
        {
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 1.2f, 1.85f);
            if (_appliedScale >= 0f && Mathf.Abs(scale - _appliedScale) < 0.02f)
                return;

            _appliedScale = scale;
            _theme.SetScale(scale);
            if (!_uiReady)
                return;

            LayoutChrome();
            _debug.ApplyMetrics();
            _command.ApplyMetrics();
            _stats.ApplyMetrics();
            ClampWindow();
            ApplyRect();
            ClampPill();
            ApplyPill();
        }

        private void BuildWindow()
        {
            _window = new VisualElement { name = "gm-window" };
            _window.pickingMode = PickingMode.Position;
            _window.style.position = Position.Absolute;
            _window.style.flexDirection = FlexDirection.Column;
            _window.style.backgroundColor = _theme.Window;
            _window.style.borderTopWidth = 1f;
            _window.style.borderRightWidth = 1f;
            _window.style.borderBottomWidth = 1f;
            _window.style.borderLeftWidth = 1f;
            _window.style.borderTopColor = _theme.Line;
            _window.style.borderRightColor = _theme.Line;
            _window.style.borderBottomColor = _theme.Line;
            _window.style.borderLeftColor = _theme.Line;
            _window.style.overflow = Overflow.Hidden;
            _window.style.display = DisplayStyle.None;
            _root.Add(_window);

            _titleBar = new VisualElement();
            _titleBar.style.flexDirection = FlexDirection.Row;
            _titleBar.style.alignItems = Align.Center;
            _titleBar.style.flexShrink = 0f;
            _titleBar.style.backgroundColor = _theme.TitleBar;
            _titleBar.style.paddingLeft = _theme.Px(10f);
            _titleBar.style.paddingRight = _theme.Px(6f);
            _titleBar.style.borderBottomWidth = 1f;
            _titleBar.style.borderBottomColor = _theme.Line;
            _titleBar.RegisterCallback<PointerDownEvent>(OnTitleDown);
            _titleBar.RegisterCallback<PointerMoveEvent>(OnTitleMove);
            _titleBar.RegisterCallback<PointerUpEvent>(OnTitleUp);
            _window.Add(_titleBar);

            _title = _theme.MakeLabel("GM 运行时管理器", 12, FontStyle.Normal, _theme.Text);
            _title.style.flexGrow = 1f;
            _titleBar.Add(_title);

            GmInput.GetOpenOrCloseGMShortcutKeyTriggered(out string openKey);
            _shortcut = _theme.MakeLabel(openKey ?? "F1", 10, FontStyle.Normal, _theme.Muted);
            _shortcut.style.marginRight = _theme.Px(6f);
            _titleBar.Add(_shortcut);

            _close = new GmClick("×");
            _theme.Tighten(_close.Caption);
            _close.Caption.style.unityFontStyleAndWeight = FontStyle.Normal;
            _close.Caption.style.color = _theme.Text;
            _close.Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            _close.Caption.style.flexGrow = 1f;
            _close.Caption.style.width = Length.Percent(100f);
            _close.Caption.style.height = Length.Percent(100f);
            _close.style.alignItems = Align.Center;
            _close.style.justifyContent = Justify.Center;
            _close.style.backgroundColor = _theme.CloseFace;
            _close.style.borderTopWidth = 1f;
            _close.style.borderRightWidth = 1f;
            _close.style.borderBottomWidth = 1f;
            _close.style.borderLeftWidth = 1f;
            _close.style.borderTopColor = _theme.CardLine;
            _close.style.borderRightColor = _theme.CardLine;
            _close.style.borderBottomColor = _theme.CardLine;
            _close.style.borderLeftColor = _theme.CardLine;
            _close.style.marginRight = _theme.Px(2f);
            _close.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _close.style.backgroundColor = _theme.CloseHover;
                _close.Caption.style.color = Color.white;
            });
            _close.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                _close.style.backgroundColor = _theme.CloseFace;
                _close.Caption.style.color = _theme.Text;
            });
            _close.Clicked = () => _hideRequested = true;
            _titleBar.Add(_close);

            _tabBar = new VisualElement();
            _tabBar.style.flexDirection = FlexDirection.Row;
            _tabBar.style.alignItems = Align.FlexEnd;
            _tabBar.style.flexShrink = 0f;
            _tabBar.style.paddingLeft = _theme.Px(10f);
            _tabBar.style.backgroundColor = _theme.Window;
            _window.Add(_tabBar);
            AddTab("Console", 0);
            AddTab("GM", 1);
            AddTab("性能", 2);

            VisualElement rule = new VisualElement();
            rule.pickingMode = PickingMode.Ignore;
            rule.style.height = 1f;
            rule.style.flexShrink = 0f;
            rule.style.backgroundColor = _theme.Line;
            _window.Add(rule);

            _content = new VisualElement();
            _content.style.flexGrow = 1f;
            _content.style.minHeight = 0f;
            _content.style.flexDirection = FlexDirection.Column;
            _window.Add(_content);

            AddResizeEdges();
            LayoutChrome();
        }

        private void AddTab(string text, int index)
        {
            VisualElement column = new VisualElement();
            column.style.flexDirection = FlexDirection.Column;
            column.style.alignItems = Align.Stretch;
            column.style.justifyContent = Justify.FlexEnd;
            column.style.marginRight = _theme.Px(16f);
            column.style.height = Length.Percent(100f);

            GmClick button = new GmClick(text);
            button.style.backgroundColor = Color.clear;
            button.style.paddingLeft = _theme.Px(2f);
            button.style.paddingRight = _theme.Px(2f);
            button.Caption.style.unityFontStyleAndWeight = FontStyle.Normal;
            int captured = index;
            button.Clicked = () =>
            {
                if (captured != _tab)
                    _tabRequest = captured;
            };
            column.Add(button);
            _tabs[index] = button;
            _tabBar.Add(column);
        }

        private void LayoutChrome()
        {
            _titleBar.style.height = _theme.Px(28f);
            _title.style.fontSize = _theme.Font(12);
            _shortcut.style.fontSize = _theme.Font(10);
            float close = _theme.Px(20f);
            _close.style.width = close;
            _close.style.height = close;
            _close.style.borderTopLeftRadius = 3f;
            _close.style.borderTopRightRadius = 3f;
            _close.style.borderBottomLeftRadius = 3f;
            _close.style.borderBottomRightRadius = 3f;
            _close.Caption.style.fontSize = _theme.Font(13);
            _close.Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            // Source Han 的 × 视觉偏上，略下移。
            _close.Caption.style.paddingTop = 1f;
            _close.Caption.style.paddingBottom = 0f;
            _tabBar.style.minHeight = _theme.Px(26f);
            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].Caption.style.fontSize = _theme.Font(11);
            if (_pill != null)
                LayoutPill();
        }

        private void BuildPill()
        {
            _pill = new VisualElement { name = "gm-pill" };
            _pill.pickingMode = PickingMode.Position;
            _pill.style.position = Position.Absolute;
            _pill.style.alignItems = Align.Center;
            _pill.style.justifyContent = Justify.Center;
            _pill.style.backgroundColor = _theme.ButtonFace;
            _pill.style.borderTopWidth = 1f;
            _pill.style.borderRightWidth = 1f;
            _pill.style.borderBottomWidth = 1f;
            _pill.style.borderLeftWidth = 1f;
            _pill.style.borderTopColor = _theme.Line;
            _pill.style.borderRightColor = _theme.Line;
            _pill.style.borderBottomColor = _theme.Line;
            _pill.style.borderLeftColor = _theme.Line;
            _pill.RegisterCallback<PointerDownEvent>(OnPillDown);
            _pill.RegisterCallback<PointerMoveEvent>(OnPillMove);
            _pill.RegisterCallback<PointerUpEvent>(OnPillUp);
            _pillLabel = _theme.MakeLabel("GM", 12, FontStyle.Bold, _theme.Text);
            _pillLabel.style.flexGrow = 1f;
            _pillLabel.style.alignSelf = Align.Stretch;
            _pillLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _pill.Add(_pillLabel);
            _root.Add(_pill);
            LayoutChrome();
        }

        private void TrackHotkeys()
        {
            if (!GmInput.GetOpenOrCloseGMShortcutKeyTriggered(out _))
                _f1Held = false;
            else if (!_f1Held)
            {
                _f1Held = true;
                _toggleRequested = true;
            }

            if (!GmInput.GetCloseGMShortcutKeyTriggered(out _))
                _escapeHeld = false;
            else if (_visible && !_escapeHeld)
            {
                _escapeHeld = true;
                Focusable focused = _root.panel != null ? _root.panel.focusController.focusedElement : null;
                if (focused != null)
                    focused.Blur();
                else
                    _hideRequested = true;
            }
        }

        private void ApplyRequests()
        {
            if (_hideRequested)
            {
                SetWindowVisible(false);
                _hideRequested = false;
                _showRequested = false;
                _toggleRequested = false;
                SaveWindow();
            }
            else if (_showRequested)
            {
                SetWindowVisible(true);
                _showRequested = false;
                _toggleRequested = false;
                if (_tab == 1)
                    _focusInput = true;
            }
            else if (_toggleRequested)
            {
                SetWindowVisible(!_visible);
                _toggleRequested = false;
                if (_visible && _tab == 1)
                    _focusInput = true;
            }

            if (_tabRequest >= 0)
            {
                _tab = _tabRequest;
                _tabRequest = -1;
                ApplyTab();
                if (_tab == 1)
                    _focusInput = true;
                else if (_root.panel != null && _root.panel.focusController.focusedElement != null)
                    _root.panel.focusController.focusedElement.Blur();
                SaveWindow();
            }

            if (_focusInput)
            {
                _focusInput = false;
                if (_visible && _tab == 1)
                    _command.FocusInput();
            }
        }

        private void SetWindowVisible(bool visible)
        {
            _visible = visible;
            _window.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _pill.style.display = visible ? DisplayStyle.None : DisplayStyle.Flex;
            if (visible)
                _stats.OnWindowOpened();
            else if (_root.panel != null && _root.panel.focusController.focusedElement != null)
                _root.panel.focusController.focusedElement.Blur();
        }

        private void ApplyTab()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                Label caption = _tabs[i].Caption;
                bool selected = i == _tab;
                caption.style.color = _theme.Text;
                caption.style.borderBottomWidth = selected ? 2f : 0f;
                caption.style.borderBottomColor = new Color(0.95f, 0.95f, 0.92f, 1f);
                caption.style.paddingBottom = 1f;
            }

            _debug.Root.style.display = _tab == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _command.Root.style.display = _tab == 1 ? DisplayStyle.Flex : DisplayStyle.None;
            _stats.Root.style.display = _tab == 2 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTitleDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || _gesture != 0)
                return;

            if (evt.target is VisualElement target && (_close == target || _close.Contains(target)))
                return;

            _gesture = 1;
            _dragOffset = (Vector2)evt.position - new Vector2(_windowRect.x, _windowRect.y);
            _titleBar.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnTitleMove(PointerMoveEvent evt)
        {
            if (_gesture != 1 || !_titleBar.HasPointerCapture(evt.pointerId))
                return;

            Vector2 pointer = evt.position;
            _windowRect.x = pointer.x - _dragOffset.x;
            _windowRect.y = pointer.y - _dragOffset.y;
            ClampWindow();
            ApplyRect();
        }

        private void OnTitleUp(PointerUpEvent evt)
        {
            if (_gesture != 1)
                return;

            _titleBar.ReleasePointer(evt.pointerId);
            EndGesture();
        }

        private void AddResizeEdges()
        {
            const float band = 8f;
            const float corner = 12f;
            AddResizeEdge(ResizeEdge.Left, 0f, band, band, StyleKeyword.Auto, band, StyleKeyword.Auto);
            AddResizeEdge(ResizeEdge.Right, StyleKeyword.Auto, band, band, 0f, band, StyleKeyword.Auto);
            AddResizeEdge(ResizeEdge.Top, band, 0f, StyleKeyword.Auto, band, StyleKeyword.Auto, band);
            AddResizeEdge(ResizeEdge.Bottom, band, StyleKeyword.Auto, 0f, band, StyleKeyword.Auto, band);
            AddResizeEdge(ResizeEdge.Top | ResizeEdge.Left, 0f, 0f, StyleKeyword.Auto, StyleKeyword.Auto, corner, corner);
            AddResizeEdge(ResizeEdge.Top | ResizeEdge.Right, StyleKeyword.Auto, 0f, StyleKeyword.Auto, 0f, corner, corner);
            AddResizeEdge(ResizeEdge.Bottom | ResizeEdge.Left, 0f, StyleKeyword.Auto, 0f, StyleKeyword.Auto, corner, corner);
            AddResizeEdge(ResizeEdge.Bottom | ResizeEdge.Right, StyleKeyword.Auto, StyleKeyword.Auto, 0f, 0f, corner, corner);
        }

        private void AddResizeEdge(ResizeEdge edge, StyleLength left, StyleLength top, StyleLength bottom, StyleLength right, StyleLength width, StyleLength height)
        {
            VisualElement handle = new VisualElement();
            handle.pickingMode = PickingMode.Position;
            handle.style.position = Position.Absolute;
            handle.style.left = left;
            handle.style.top = top;
            handle.style.bottom = bottom;
            handle.style.right = right;
            handle.style.width = width;
            handle.style.height = height;
            handle.style.cursor = ResizeCursor.Style(edge);
            handle.RegisterCallback<PointerEnterEvent>(_ => _hoverEdge = edge);
            handle.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_gesture != 2)
                    _hoverEdge = ResizeEdge.None;
            });
            handle.RegisterCallback<PointerDownEvent>(evt => OnResizeDown(evt, handle, edge));
            handle.RegisterCallback<PointerMoveEvent>(OnResizeMove);
            handle.RegisterCallback<PointerUpEvent>(OnResizeUp);
            _window.Add(handle);
        }

        private void OnResizeDown(PointerDownEvent evt, VisualElement handle, ResizeEdge edge)
        {
            if (evt.button != 0 || _gesture != 0)
                return;

            _gesture = 2;
            _resizeEdge = edge;
            _hoverEdge = edge;
            _resizeHandle = handle;
            _resizeStartRect = _windowRect;
            _resizeStartPointer = evt.position;
            // 拖拽时窗口在动，指针会离开细边；挂在 window 上才能保持拉伸光标不闪。
            _window.style.cursor = ResizeCursor.Style(edge);
            handle.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnResizeMove(PointerMoveEvent evt)
        {
            if (_gesture != 2 || _resizeHandle == null || !_resizeHandle.HasPointerCapture(evt.pointerId))
                return;

            Vector2 delta = (Vector2)evt.position - _resizeStartPointer;
            Rect next = _resizeStartRect;
            if ((_resizeEdge & ResizeEdge.Left) != 0)
            {
                next.x = _resizeStartRect.x + delta.x;
                next.width = _resizeStartRect.width - delta.x;
            }

            if ((_resizeEdge & ResizeEdge.Right) != 0)
                next.width = _resizeStartRect.width + delta.x;

            if ((_resizeEdge & ResizeEdge.Top) != 0)
            {
                next.y = _resizeStartRect.y + delta.y;
                next.height = _resizeStartRect.height - delta.y;
            }

            if ((_resizeEdge & ResizeEdge.Bottom) != 0)
                next.height = _resizeStartRect.height + delta.y;

            _windowRect = next;
            ClampWindow();
            ApplyRect();
        }

        private void OnResizeUp(PointerUpEvent evt)
        {
            if (_gesture != 2 || _resizeHandle == null)
                return;

            _resizeHandle.ReleasePointer(evt.pointerId);
            _resizeHandle = null;
            _resizeEdge = ResizeEdge.None;
            _window.style.cursor = StyleKeyword.Null;
            EndGesture();
        }

        private void OnPillDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || _gesture != 0)
                return;

            _gesture = 3;
            _pillMoved = false;
            _pillDown = evt.position;
            _pillOffset = (Vector2)evt.position - _pillPos;
            _pill.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnPillMove(PointerMoveEvent evt)
        {
            if (_gesture != 3 || !_pill.HasPointerCapture(evt.pointerId))
                return;

            if (((Vector2)evt.position - _pillDown).sqrMagnitude > 36f)
                _pillMoved = true;

            if (!_pillMoved)
                return;

            _pillPos = (Vector2)evt.position - _pillOffset;
            ClampPill();
            ApplyPill();
        }

        private void OnPillUp(PointerUpEvent evt)
        {
            if (_gesture != 3)
                return;

            _pill.ReleasePointer(evt.pointerId);
            EndGesture();
        }

        private void EndGesture()
        {
            int gesture = _gesture;
            _gesture = 0;
            if (gesture == 0)
                return;

            if (gesture == 2)
            {
                _resizeHandle = null;
                _resizeEdge = ResizeEdge.None;
                if (_window != null)
                    _window.style.cursor = StyleKeyword.Null;
            }

            if (gesture == 3)
            {
                if (_pillMoved)
                    SavePill();
                else
                    _showRequested = true;
                return;
            }

            SaveWindow();
        }

        private void LoadWindow()
        {
            int savedTab = PlayerPrefs.GetInt(PrefTab, 0);
            _tab = savedTab >= 0 && savedTab <= 2 ? savedTab : 0;
            if (!PlayerPrefs.HasKey(PrefX))
            {
                ResetWindow();
                return;
            }

            _windowRect = new Rect(
                PlayerPrefs.GetFloat(PrefX),
                PlayerPrefs.GetFloat(PrefY),
                PlayerPrefs.GetFloat(PrefW),
                PlayerPrefs.GetFloat(PrefH));
            ClampWindow();
        }

        private void ResetWindow()
        {
            float width = Mathf.Clamp(Screen.width * 0.62f, 720f, 1080f);
            float height = Mathf.Clamp(Screen.height * 0.72f, 560f, 820f);
            _windowRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            ClampWindow();
        }

        private void ClampWindow()
        {
            float minWidth = Mathf.Min(680f, Screen.width);
            float minHeight = Mathf.Min(520f, Screen.height);
            _windowRect.width = Mathf.Clamp(_windowRect.width, minWidth, Screen.width);
            _windowRect.height = Mathf.Clamp(_windowRect.height, minHeight, Screen.height);
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width - _windowRect.width));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height - _theme.Px(32f)));
        }

        private void ApplyRect()
        {
            _window.style.left = _windowRect.x;
            _window.style.top = _windowRect.y;
            _window.style.width = _windowRect.width;
            _window.style.height = _windowRect.height;
        }

        private void SaveWindow()
        {
            PlayerPrefs.SetFloat(PrefX, _windowRect.x);
            PlayerPrefs.SetFloat(PrefY, _windowRect.y);
            PlayerPrefs.SetFloat(PrefW, _windowRect.width);
            PlayerPrefs.SetFloat(PrefH, _windowRect.height);
            PlayerPrefs.SetInt(PrefTab, _tab);
            PlayerPrefs.Save();
        }

        private void LoadPill()
        {
            float height = PillHeight();
            _pillPos = new Vector2(
                PlayerPrefs.GetFloat(PrefPillX, _theme.Px(18f)),
                PlayerPrefs.GetFloat(PrefPillY, Screen.height - height - _theme.Px(18f)));
            ClampPill();
            ApplyPill();
        }

        private void PillExtent(out float width, out float height)
        {
            float font = _theme.Font(14);
            width = Mathf.Round(font * 2.6f);
            height = Mathf.Round(font * 2.2f);
        }

        private float PillHeight()
        {
            PillExtent(out _, out float height);
            return height;
        }

        private void LayoutPill()
        {
            PillExtent(out float width, out float height);
            float radius = 4f;
            _pill.style.width = width;
            _pill.style.height = height;
            _pill.style.borderTopLeftRadius = radius;
            _pill.style.borderTopRightRadius = radius;
            _pill.style.borderBottomLeftRadius = radius;
            _pill.style.borderBottomRightRadius = radius;
            _pillLabel.style.fontSize = _theme.Font(14);
            _pillLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        private void ClampPill()
        {
            PillExtent(out float width, out float height);
            _pillPos.x = Mathf.Clamp(_pillPos.x, 0f, Mathf.Max(0f, Screen.width - width));
            _pillPos.y = Mathf.Clamp(_pillPos.y, 0f, Mathf.Max(0f, Screen.height - height));
        }

        private void ApplyPill()
        {
            PillExtent(out float width, out float height);
            _pill.style.left = _pillPos.x;
            _pill.style.top = _pillPos.y;
            _pill.style.width = width;
            _pill.style.height = height;
        }

        private void SavePill()
        {
            PlayerPrefs.SetFloat(PrefPillX, _pillPos.x);
            PlayerPrefs.SetFloat(PrefPillY, _pillPos.y);
            PlayerPrefs.Save();
        }

        [System.Flags]
        private enum ResizeEdge
        {
            None = 0,
            Left = 1,
            Right = 2,
            Top = 4,
            Bottom = 8
        }

        private static class ResizeCursor
        {
            private const int Size = 32;
            private static readonly Vector2 Hotspot = new Vector2(15f, 15f);
            private static readonly StyleCursor[] Styles = new StyleCursor[5];
            private static readonly Texture2D[] Textures = new Texture2D[5];
            private static readonly bool[] Ready = new bool[5];
            private static readonly bool[] StyleReady = new bool[5];
            private static int _forcedKey = -1;

            public static StyleCursor Style(ResizeEdge edge)
            {
                Ensure(edge, out int key, out Texture2D texture);
                if (!StyleReady[key])
                {
                    Styles[key] = new StyleCursor(new UnityEngine.UIElements.Cursor
                    {
                        texture = texture,
                        hotspot = Hotspot
                    });
                    StyleReady[key] = true;
                }

                return Styles[key];
            }

            public static void Force(ResizeEdge edge)
            {
                Ensure(edge, out int key, out Texture2D texture);
                if (_forcedKey == key)
                {
                    UnityEngine.Cursor.SetCursor(texture, Hotspot, CursorMode.Auto);
                    return;
                }

                _forcedKey = key;
                UnityEngine.Cursor.SetCursor(texture, Hotspot, CursorMode.Auto);
            }

            public static void ClearForce()
            {
                if (_forcedKey < 0)
                    return;

                _forcedKey = -1;
                UnityEngine.Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }

            private static void Ensure(ResizeEdge edge, out int key, out Texture2D texture)
            {
                key = CacheKey(edge);
                if (!Ready[key])
                {
                    Textures[key] = Build(edge);
                    Ready[key] = true;
                }

                texture = Textures[key];
            }

            private static int CacheKey(ResizeEdge edge)
            {
                bool horizontal = (edge & (ResizeEdge.Left | ResizeEdge.Right)) != 0;
                bool vertical = (edge & (ResizeEdge.Top | ResizeEdge.Bottom)) != 0;
                if (horizontal && vertical)
                    return edge == (ResizeEdge.Top | ResizeEdge.Left) || edge == (ResizeEdge.Bottom | ResizeEdge.Right)
                        ? 1
                        : 2;
                if (horizontal)
                    return 3;
                if (vertical)
                    return 4;
                return 0;
            }

            private static Texture2D Build(ResizeEdge edge)
            {
                bool horizontal = (edge & (ResizeEdge.Left | ResizeEdge.Right)) != 0;
                bool vertical = (edge & (ResizeEdge.Top | ResizeEdge.Bottom)) != 0;
                // Cursor.SetCursor 要求：RGBA32、可读、无 mip；alphaIsTransparency 仅编辑器可用。
                Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    name = "GM.ResizeCursor",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
#if UNITY_EDITOR
                texture.alphaIsTransparency = true;
#endif

                Color[] pixels = new Color[Size * Size];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color(0f, 0f, 0f, 0f);

                // 先铺黑描边再铺白芯，深色/浅色底都能看清。
                if (horizontal && vertical)
                {
                    bool upLeft = edge == (ResizeEdge.Top | ResizeEdge.Left)
                        || edge == (ResizeEdge.Bottom | ResizeEdge.Right);
                    DrawDiagonal(pixels, upLeft, 3, Color.black);
                    DrawDiagonal(pixels, upLeft, 1, Color.white);
                }
                else if (horizontal)
                {
                    DrawHorizontal(pixels, 3, Color.black);
                    DrawHorizontal(pixels, 1, Color.white);
                }
                else if (vertical)
                {
                    DrawVertical(pixels, 3, Color.black);
                    DrawVertical(pixels, 1, Color.white);
                }

                texture.SetPixels(pixels);
                texture.Apply(false, false);
                return texture;
            }

            private static void DrawHorizontal(Color[] pixels, int radius, Color color)
            {
                for (int x = 4; x <= 27; x++)
                    Dot(pixels, x, 15, radius, color);
                for (int i = 0; i <= 6; i++)
                {
                    Dot(pixels, 4 + i, 15 - i, radius, color);
                    Dot(pixels, 4 + i, 15 + i, radius, color);
                    Dot(pixels, 27 - i, 15 - i, radius, color);
                    Dot(pixels, 27 - i, 15 + i, radius, color);
                }
            }

            private static void DrawVertical(Color[] pixels, int radius, Color color)
            {
                for (int y = 4; y <= 27; y++)
                    Dot(pixels, 15, y, radius, color);
                for (int i = 0; i <= 6; i++)
                {
                    Dot(pixels, 15 - i, 4 + i, radius, color);
                    Dot(pixels, 15 + i, 4 + i, radius, color);
                    Dot(pixels, 15 - i, 27 - i, radius, color);
                    Dot(pixels, 15 + i, 27 - i, radius, color);
                }
            }

            private static void DrawDiagonal(Color[] pixels, bool upLeft, int radius, Color color)
            {
                // Texture2D 行 0 在底部，和屏幕 Y 相反，这里按屏幕观感画。
                if (upLeft)
                {
                    for (int i = 5; i <= 26; i++)
                        Dot(pixels, i, 31 - i, radius, color);
                    for (int i = 0; i <= 5; i++)
                    {
                        Dot(pixels, 5 + i, 26, radius, color);
                        Dot(pixels, 5, 26 - i, radius, color);
                        Dot(pixels, 26 - i, 5, radius, color);
                        Dot(pixels, 26, 5 + i, radius, color);
                    }
                }
                else
                {
                    for (int i = 5; i <= 26; i++)
                        Dot(pixels, i, i, radius, color);
                    for (int i = 0; i <= 5; i++)
                    {
                        Dot(pixels, 26 - i, 26, radius, color);
                        Dot(pixels, 26, 26 - i, radius, color);
                        Dot(pixels, 5 + i, 5, radius, color);
                        Dot(pixels, 5, 5 + i, radius, color);
                    }
                }
            }

            private static void Dot(Color[] pixels, int x, int y, int radius, Color color)
            {
                int r2 = radius * radius;
                for (int oy = -radius; oy <= radius; oy++)
                for (int ox = -radius; ox <= radius; ox++)
                {
                    if (ox * ox + oy * oy > r2)
                        continue;
                    int px = x + ox;
                    int py = y + oy;
                    if (px < 0 || py < 0 || px >= Size || py >= Size)
                        continue;
                    pixels[py * Size + px] = color;
                }
            }
        }
    }
}
