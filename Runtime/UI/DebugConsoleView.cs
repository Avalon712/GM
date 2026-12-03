using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace UniGM
{
    internal sealed class DebugConsoleView
    {
        private readonly List<GmLogEntry> _raw = new List<GmLogEntry>(256);
        private readonly List<GmLogEntry> _view = new List<GmLogEntry>(256);
        private readonly Dictionary<string, GmLogEntry> _groups = new Dictionary<string, GmLogEntry>(128);
        private readonly List<LogRow> _rows = new List<LogRow>(128);
        private readonly StringBuilder _line = new StringBuilder(128);

        public VisualElement Root { get; private set; }

        private GmTheme _theme;
        private GmClick _infoButton;
        private GmClick _warnButton;
        private GmClick _errorButton;
        private TextField _searchField;
        private Label _searchPlaceholder;
        private GmClick _collapseButton;
        private GmClick _clearButton;
        private ScrollView _list;
        private VisualElement _listContent;
        private Label _empty;
        private VisualElement _detail;
        private Label _detailKind;
        private Label _detailTime;
        private Label _detailMessage;
        private Label _detailStack;

        private string _appliedSearch = string.Empty;
        private string _searchPattern;
        private Regex _searchRegex;
        private bool _info = true;
        private bool _warn = true;
        private bool _error = true;
        private bool _collapse;
        private bool _appliedInfo = true;
        private bool _appliedWarn = true;
        private bool _appliedError = true;
        private bool _appliedCollapse;
        private bool _clearRequested;
        private bool _dirty = true;
        private bool _selectionDirty = true;
        private bool _forceScroll;
        private bool _searchPlaceholderShown = true;
        private int _expandedId;

        public void Build(GmTheme theme)
        {
            _theme = theme;
            Root = new VisualElement { name = "gm-debug" };
            Root.style.flexGrow = 1f;
            Root.style.minHeight = 0f;
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.backgroundColor = theme.Window;

            VisualElement toolbar = new VisualElement();
            toolbar.style.flexDirection = FlexDirection.Row;
            toolbar.style.alignItems = Align.Center;
            toolbar.style.flexShrink = 0f;
            toolbar.style.height = theme.Px(32f);
            toolbar.style.paddingLeft = theme.Px(8f);
            toolbar.style.paddingRight = theme.Px(8f);
            Root.Add(toolbar);

            _infoButton = Filter("i", theme.Console, ToggleInfo);
            _warnButton = Filter("⚠", theme.Warn, ToggleWarn);
            _errorButton = Filter("x", theme.Error, ToggleError);
            toolbar.Add(_infoButton);
            toolbar.Add(_warnButton);
            toolbar.Add(_errorButton);

            VisualElement searchHost = new VisualElement();
            searchHost.style.flexGrow = 1f;
            searchHost.style.flexShrink = 1f;
            searchHost.style.minWidth = theme.Px(40f);
            searchHost.style.height = theme.Px(24f);
            searchHost.style.marginLeft = theme.Px(8f);
            searchHost.style.position = Position.Relative;
            _searchField = new TextField();
            _searchField.style.position = Position.Absolute;
            _searchField.style.left = 0f;
            _searchField.style.right = 0f;
            _searchField.style.top = 0f;
            _searchField.style.bottom = 0f;
            theme.FlatField(_searchField, theme.Input, theme.Text, true);
            _searchField.RegisterCallback<FocusInEvent>(_ => theme.FlatField(_searchField, theme.Input, theme.Text, true));
            _searchField.RegisterCallback<FocusOutEvent>(_ => theme.FlatField(_searchField, theme.Input, theme.Text, true));
            _searchPlaceholder = theme.MakeLabel("搜索日志，支持正则", 11, FontStyle.Normal, theme.Muted);
            _searchPlaceholder.style.position = Position.Absolute;
            _searchPlaceholder.style.left = theme.Px(8f);
            _searchPlaceholder.style.top = 0f;
            _searchPlaceholder.style.bottom = 0f;
            _searchPlaceholder.style.unityTextAlign = TextAnchor.MiddleLeft;
            searchHost.Add(_searchField);
            searchHost.Add(_searchPlaceholder);
            toolbar.Add(searchHost);

            _collapseButton = Quiet("折叠", ToggleCollapse);
            _clearButton = Quiet("清空", () => _clearRequested = true);
            _collapseButton.style.marginLeft = theme.Px(8f);
            toolbar.Add(_collapseButton);
            toolbar.Add(_clearButton);

            _list = new ScrollView(ScrollViewMode.Vertical);
            theme.StyleScroll(_list);
            _list.style.marginTop = theme.Px(4f);
            _listContent = new VisualElement();
            _listContent.style.flexDirection = FlexDirection.Column;
            _listContent.style.paddingLeft = theme.Px(8f);
            _listContent.style.paddingRight = theme.Px(8f);
            _empty = theme.MakeLabel("没有日志", 11, FontStyle.Normal, theme.Muted);
            _empty.style.marginTop = theme.Px(8f);
            _listContent.Add(_empty);
            _list.Add(_listContent);
            Root.Add(_list);

            _detail = new VisualElement();
            _detail.style.display = DisplayStyle.None;
            _detail.style.flexShrink = 0f;
            _detail.style.marginTop = theme.Px(6f);
            _detail.style.marginLeft = theme.Px(8f);
            _detail.style.marginRight = theme.Px(8f);
            _detail.style.marginBottom = theme.Px(8f);
            _detail.style.height = theme.Px(120f);
            _detail.style.maxHeight = Length.Percent(40f);
            _detail.style.backgroundColor = theme.DetailBack;
            _detail.style.borderTopWidth = 1f;
            _detail.style.borderTopColor = theme.Line;
            ScrollView detailScroll = new ScrollView(ScrollViewMode.Vertical);
            theme.StyleScroll(detailScroll);
            detailScroll.contentContainer.style.paddingLeft = theme.Px(8f);
            detailScroll.contentContainer.style.paddingRight = theme.Px(8f);
            detailScroll.contentContainer.style.paddingTop = theme.Px(6f);
            detailScroll.contentContainer.style.paddingBottom = theme.Px(6f);
            VisualElement detailHead = new VisualElement();
            detailHead.style.flexDirection = FlexDirection.Row;
            detailHead.style.alignItems = Align.Center;
            _detailKind = theme.MakeLabel(string.Empty, 11, FontStyle.Normal, theme.Text);
            _detailTime = theme.MakeLabel(string.Empty, 11, FontStyle.Normal, theme.Muted);
            _detailTime.style.marginLeft = theme.Px(8f);
            detailHead.Add(_detailKind);
            detailHead.Add(_detailTime);
            _detailMessage = theme.MakeLabel(string.Empty, 11, FontStyle.Normal, theme.Text);
            _detailMessage.style.width = Length.Percent(100f);
            _detailMessage.style.whiteSpace = WhiteSpace.Normal;
            _detailMessage.style.marginTop = theme.Px(4f);
            _detailStack = theme.MakeLabel(string.Empty, 10, FontStyle.Normal, theme.Muted);
            _detailStack.style.width = Length.Percent(100f);
            _detailStack.style.whiteSpace = WhiteSpace.Normal;
            _detailStack.style.marginTop = theme.Px(6f);
            detailScroll.Add(detailHead);
            detailScroll.Add(_detailMessage);
            detailScroll.Add(_detailStack);
            _detail.Add(detailScroll);
            Root.Add(_detail);
            PaintFilters();
        }

        public void ApplyMetrics()
        {
            if (_infoButton == null)
                return;

            Root[0].style.height = _theme.Px(32f);
            ApplyFilterMetrics(_infoButton);
            ApplyFilterMetrics(_warnButton);
            ApplyFilterMetrics(_errorButton);
            StyleToolButton(_collapseButton);
            StyleToolButton(_clearButton);
            _theme.FlatField(_searchField, _theme.Input, _theme.Text, true);
            _searchPlaceholder.style.fontSize = _theme.Font(11);
            _searchPlaceholder.style.left = _theme.Px(8f);
            _empty.style.fontSize = _theme.Font(11);
            _detail.style.height = _theme.Px(120f);
            _detailKind.style.fontSize = _theme.Font(11);
            _detailTime.style.fontSize = _theme.Font(11);
            _detailMessage.style.fontSize = _theme.Font(11);
            _detailStack.style.fontSize = _theme.Font(10);
            for (int i = 0; i < _rows.Count; i++)
                _rows[i].ApplyMetrics();
        }

        private void ApplyFilterMetrics(GmClick button)
        {
            float size = _theme.Px(22f);
            button.style.width = size;
            button.style.height = size;
            button.Caption.style.fontSize = _theme.Font(13);
            ClearRadius(button);
        }

        private void StyleToolButton(GmClick button)
        {
            button.style.height = _theme.Px(22f);
            button.style.paddingLeft = _theme.Px(8f);
            button.style.paddingRight = _theme.Px(8f);
            button.Caption.style.fontSize = _theme.Font(11);
        }

        public void Tick(bool present)
        {
            if (_clearRequested)
            {
                _raw.Clear();
                _expandedId = 0;
                _clearRequested = false;
                _dirty = true;
                _forceScroll = true;
            }

            int added = 0;
            while (GmLogHub.TryDequeue(out GmLogEntry entry))
            {
                _raw.Add(entry);
                added++;
            }

            if (_raw.Count > GmLogHub.Capacity)
            {
                _raw.RemoveRange(0, _raw.Count - GmLogHub.Capacity);
                _dirty = true;
            }

            if (added > 0)
            {
                _dirty = true;
                _forceScroll = true;
            }

            if (!present)
                return;

            string search = _searchField != null ? _searchField.value ?? string.Empty : string.Empty;
            bool showSearchHint = string.IsNullOrEmpty(search);
            if (_searchPlaceholder != null && showSearchHint != _searchPlaceholderShown)
            {
                _searchPlaceholderShown = showSearchHint;
                _searchPlaceholder.style.display = showSearchHint ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (search != _appliedSearch
                || _info != _appliedInfo
                || _warn != _appliedWarn
                || _error != _appliedError
                || _collapse != _appliedCollapse)
            {
                _appliedSearch = search;
                _appliedInfo = _info;
                _appliedWarn = _warn;
                _appliedError = _error;
                _appliedCollapse = _collapse;
                _dirty = true;
            }

            if (_dirty)
            {
                Rebuild();
                _dirty = false;
                _selectionDirty = true;
            }

            if (!_selectionDirty)
                return;

            SyncRows();
            BindDetail();
            _selectionDirty = false;
            if (_forceScroll)
            {
                _forceScroll = false;
                _list.schedule.Execute(() => _list.scrollOffset = new Vector2(0f, float.MaxValue));
            }
        }

        private GmClick Filter(string icon, Color accent, Action clicked)
        {
            GmClick button = new GmClick(icon);
            float size = _theme.Px(22f);
            button.style.width = size;
            button.style.height = size;
            button.style.marginRight = _theme.Px(4f);
            ClearRadius(button);
            button.userData = accent;
            button.Clicked = clicked;
            button.Caption.style.fontSize = _theme.Font(13);
            return button;
        }

        private static void ClearRadius(VisualElement element)
        {
            element.style.borderTopLeftRadius = 0f;
            element.style.borderTopRightRadius = 0f;
            element.style.borderBottomLeftRadius = 0f;
            element.style.borderBottomRightRadius = 0f;
        }

        private GmClick Quiet(string text, Action clicked)
        {
            GmClick button = new GmClick(text);
            button.style.height = _theme.Px(22f);
            button.style.marginLeft = _theme.Px(4f);
            button.style.paddingLeft = _theme.Px(8f);
            button.style.paddingRight = _theme.Px(8f);
            button.style.backgroundColor = _theme.ButtonFace;
            button.style.borderTopWidth = 1f;
            button.style.borderRightWidth = 1f;
            button.style.borderBottomWidth = 1f;
            button.style.borderLeftWidth = 1f;
            button.style.borderTopColor = _theme.Line;
            button.style.borderRightColor = _theme.Line;
            button.style.borderBottomColor = _theme.Line;
            button.style.borderLeftColor = _theme.Line;
            button.style.borderTopLeftRadius = 2f;
            button.style.borderTopRightRadius = 2f;
            button.style.borderBottomLeftRadius = 2f;
            button.style.borderBottomRightRadius = 2f;
            button.Caption.style.fontSize = _theme.Font(11);
            button.Caption.style.color = _theme.Text;
            button.Caption.style.unityFontStyleAndWeight = FontStyle.Normal;
            button.Clicked = clicked;
            return button;
        }

        private void ToggleInfo()
        {
            _info = !_info;
            PaintFilters();
        }

        private void ToggleWarn()
        {
            _warn = !_warn;
            PaintFilters();
        }

        private void ToggleError()
        {
            _error = !_error;
            PaintFilters();
        }

        private void ToggleCollapse()
        {
            _collapse = !_collapse;
            _collapseButton.style.backgroundColor = _collapse ? _theme.ButtonHover : _theme.ButtonFace;
            _collapseButton.Caption.style.color = _theme.Text;
        }

        private void PaintFilters()
        {
            PaintFilter(_infoButton, _info);
            PaintFilter(_warnButton, _warn);
            PaintFilter(_errorButton, _error);
        }

        private void PaintFilter(GmClick button, bool on)
        {
            Color accent = (Color)button.userData;
            button.style.backgroundColor = on ? accent : _theme.ButtonFace;
            button.Caption.style.color = on ? Color.white : _theme.Muted;
        }

        private void Rebuild()
        {
            _view.Clear();
            if (!_appliedCollapse)
            {
                for (int i = 0; i < _raw.Count; i++)
                {
                    if (Pass(_raw[i]))
                        _view.Add(_raw[i]);
                }

                return;
            }

            _groups.Clear();
            for (int i = 0; i < _raw.Count; i++)
            {
                GmLogEntry source = _raw[i];
                if (!Pass(source))
                    continue;

                string key = ((int)source.Type) + "\n" + source.Message + "\n" + source.Stack;
                if (_groups.TryGetValue(key, out GmLogEntry existing))
                {
                    existing.Count += source.Count;
                    existing.Time = source.Time;
                    continue;
                }

                GmLogEntry copy = new GmLogEntry
                {
                    Id = source.Id,
                    Message = source.Message,
                    Stack = source.Stack,
                    Type = source.Type,
                    Count = source.Count,
                    Time = source.Time
                };
                _groups.Add(key, copy);
                _view.Add(copy);
            }
        }

        private bool Pass(GmLogEntry entry)
        {
            switch (entry.Type)
            {
                case LogType.Warning:
                    if (!_appliedWarn)
                        return false;
                    break;
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception:
                    if (!_appliedError)
                        return false;
                    break;
                default:
                    if (!_appliedInfo)
                        return false;
                    break;
            }

            if (string.IsNullOrEmpty(_appliedSearch))
                return true;

            return MatchSearch(entry.Message);
        }

        private bool MatchSearch(string message)
        {
            if (_searchPattern != _appliedSearch)
            {
                _searchPattern = _appliedSearch;
                try
                {
                    _searchRegex = new Regex(_appliedSearch, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                }
                catch (ArgumentException)
                {
                    _searchRegex = null;
                }
            }

            if (string.IsNullOrEmpty(message))
                return false;

            if (_searchRegex == null)
                return message.IndexOf(_appliedSearch, StringComparison.OrdinalIgnoreCase) >= 0;

            return _searchRegex.IsMatch(message);
        }

        private void SyncRows()
        {
            while (_rows.Count < _view.Count)
            {
                LogRow row = new LogRow(_theme, ToggleRow);
                _listContent.Add(row);
                _rows.Add(row);
            }

            while (_rows.Count > _view.Count)
            {
                int last = _rows.Count - 1;
                _rows[last].RemoveFromHierarchy();
                _rows.RemoveAt(last);
            }

            _empty.style.display = _view.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_view.Count == 0)
                _empty.text = _raw.Count == 0 ? "没有日志" : "没有符合筛选的日志";

            for (int i = 0; i < _view.Count; i++)
                _rows[i].Bind(_view[i], _view[i].Id == _expandedId, _line);
        }

        private void ToggleRow(int id)
        {
            _expandedId = _expandedId == id ? 0 : id;
            _selectionDirty = true;
        }

        private void BindDetail()
        {
            GmLogEntry selected = null;
            for (int i = 0; i < _view.Count; i++)
            {
                if (_view[i].Id == _expandedId)
                {
                    selected = _view[i];
                    break;
                }
            }

            if (selected == null)
            {
                _detail.style.display = DisplayStyle.None;
                return;
            }

            _detail.style.display = DisplayStyle.Flex;
            _detailKind.text = LevelName(selected.Type);
            _detailKind.style.color = LevelColor(selected.Type);
            _line.Clear();
            _line.Append('[');
            _line.Append(selected.Time);
            _line.Append(']');
            _detailTime.text = _line.ToString();
            _detailTime.style.color = _theme.Muted;
            _detailMessage.text = selected.Message ?? string.Empty;
            _detailMessage.style.color = _theme.Text;
            _detailStack.text = selected.Stack ?? string.Empty;
        }

        private Color LevelColor(LogType type)
        {
            switch (type)
            {
                case LogType.Warning:
                    return _theme.Warn;
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception:
                    return _theme.Error;
                default:
                    return _theme.Console;
            }
        }

        private static string LevelName(LogType type)
        {
            switch (type)
            {
                case LogType.Warning:
                    return "Warning";
                case LogType.Error:
                case LogType.Assert:
                case LogType.Exception:
                    return "Error";
                default:
                    return "Info";
            }
        }

        private sealed class LogRow : VisualElement
        {
            private readonly GmTheme _theme;
            private readonly Label _badge;
            private readonly Label _text;
            private readonly Action<int> _toggle;
            private int _id;
            private int _count = -1;
            private string _time;
            private LogType _type;
            private bool _selected;

            public LogRow(GmTheme theme, Action<int> toggle)
            {
                _theme = theme;
                _toggle = toggle;
                pickingMode = PickingMode.Position;
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.overflow = Overflow.Hidden;
                style.width = Length.Percent(100f);
                style.height = theme.Px(24f);
                style.marginBottom = 2f;
                style.paddingLeft = theme.Px(6f);
                style.paddingRight = theme.Px(8f);
                style.backgroundColor = theme.Row;
                style.borderTopLeftRadius = 3f;
                style.borderTopRightRadius = 3f;
                style.borderBottomLeftRadius = 3f;
                style.borderBottomRightRadius = 3f;

                _badge = theme.MakeLabel("i", 10, FontStyle.Bold, Color.white);
                theme.Tighten(_badge);
                _badge.style.width = theme.Px(16f);
                _badge.style.height = theme.Px(16f);
                _badge.style.flexShrink = 0f;
                _badge.style.unityTextAlign = TextAnchor.MiddleCenter;
                _badge.style.marginRight = theme.Px(6f);
                _badge.style.borderTopLeftRadius = 3f;
                _badge.style.borderTopRightRadius = 3f;
                _badge.style.borderBottomLeftRadius = 3f;
                _badge.style.borderBottomRightRadius = 3f;
                Add(_badge);

                _text = theme.MakeLabel(string.Empty, 11, FontStyle.Normal, theme.Text);
                theme.Tighten(_text);
                _text.style.flexGrow = 1f;
                _text.style.flexShrink = 1f;
                _text.style.minWidth = 0f;
                _text.style.height = Length.Percent(100f);
                _text.style.unityTextAlign = TextAnchor.MiddleLeft;
                _text.style.overflow = Overflow.Hidden;
                _text.style.whiteSpace = WhiteSpace.NoWrap;
                _text.style.textOverflow = TextOverflow.Ellipsis;
                Add(_text);
                RegisterCallback<ClickEvent>(evt =>
                {
                    if (evt.button == 0)
                        _toggle(_id);
                });
            }

            public void ApplyMetrics()
            {
                style.height = _theme.Px(24f);
                style.paddingLeft = _theme.Px(6f);
                style.paddingRight = _theme.Px(8f);
                _badge.style.width = _theme.Px(16f);
                _badge.style.height = _theme.Px(16f);
                _badge.style.fontSize = _theme.Font(10);
                _badge.style.marginRight = _theme.Px(6f);
                _text.style.fontSize = _theme.Font(11);
                _text.style.height = Length.Percent(100f);
                _text.style.unityTextAlign = TextAnchor.MiddleLeft;
            }

            public void Bind(GmLogEntry entry, bool selected, StringBuilder line)
            {
                if (_selected != selected)
                {
                    _selected = selected;
                    style.backgroundColor = selected ? _theme.ButtonHover : _theme.Row;
                }

                if (_id == entry.Id && _count == entry.Count && _time == entry.Time && _type == entry.Type)
                    return;

                _id = entry.Id;
                _count = entry.Count;
                _time = entry.Time;
                _type = entry.Type;
                bool warn = entry.Type == LogType.Warning;
                bool error = entry.Type == LogType.Error || entry.Type == LogType.Assert || entry.Type == LogType.Exception;
                Color accent = error ? _theme.Error : warn ? _theme.Warn : _theme.Console;
                _badge.text = error ? "x" : warn ? "⚠" : "i";
                _badge.style.backgroundColor = accent;
                _badge.style.color = Color.white;

                line.Clear();
                line.Append('[');
                line.Append(entry.Time);
                line.Append("]  ");
                AppendFirstLine(line, entry.Message);
                if (entry.Count > 1)
                {
                    line.Append("  ×");
                    line.Append(entry.Count);
                }

                _text.text = line.ToString();
                _text.style.color = _theme.Text;
            }

            private static void AppendFirstLine(StringBuilder line, string message)
            {
                if (string.IsNullOrEmpty(message))
                    return;

                int cut = message.IndexOf('\n');
                int carriage = message.IndexOf('\r');
                if (carriage >= 0 && (cut < 0 || carriage < cut))
                    cut = carriage;
                if (cut < 0)
                    line.Append(message);
                else
                    line.Append(message, 0, cut);
            }
        }
    }
}
