using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace UniGM
{
    internal sealed class GmConsoleView
    {
        private readonly List<GmLine> _lines = new List<GmLine>(128);
        private readonly List<string> _history = new List<string>(32);
        private readonly List<GMCommand> _usage = new List<GMCommand>();
        private readonly List<Label> _outputLabels = new List<Label>(128);
        private readonly List<Label> _usageLabels = new List<Label>(32);
        private readonly StringBuilder _line = new StringBuilder(64);

        public VisualElement Root { get; private set; }

        private GmTheme _theme;
        private ScrollView _scroll;
        private VisualElement _linesRoot;
        private VisualElement _usageRoot;
        private TextField _input;
        private Label _placeholder;
        private Label _prompt;
        private GmClick _run;

        private string _draft = string.Empty;
        private string _pendingLine;
        private int _historyIndex = -1;
        private int _historyMove;
        private bool _submit;
        private bool _clearRequested;
        private bool _clearHistoryRequested;
        private bool _enterHeld;
        private bool _refocusAfterEnter;
        private bool _previousHistoryHeld;
        private bool _nextHistoryHeld;
        private bool _forceScroll;
        private bool _placeholderShown = true;
        private int _seenVersion = -1;
        private int _usageRegistration = -1;
        private int _boundVersion = -2;

        public bool WantsTyping
        {
            get { return IsFocused; }
        }

        public void LoadHistory()
        {
            GmCommandHistoryFile.Read(_history);
        }

        public void SaveHistory()
        {
            GmCommandHistoryFile.Write(_history);
        }

        public void FocusInput()
        {
            if (_input == null)
                return;

            ApplyFocus();
            _input.schedule.Execute(ApplyFocus);
            _input.schedule.Execute(ApplyFocus).ExecuteLater(1);
        }

        private void ApplyFocus()
        {
            if (_input == null || _input.panel == null)
                return;

            _input.Focus();
            TextElement text = _input.Q<TextElement>();
            if (text != null)
                text.Focus();
        }

        public void BlurInput()
        {
            if (_input != null)
                _input.Blur();
        }

        public void Build(GmTheme theme)
        {
            _theme = theme;
            Root = new VisualElement { name = "gm-command" };
            Root.style.flexGrow = 1f;
            Root.style.minHeight = 0f;
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.backgroundColor = theme.CmdBack;

            _scroll = new ScrollView(ScrollViewMode.Vertical);
            theme.StyleScroll(_scroll);
            _scroll.style.backgroundColor = theme.CmdBack;
            _linesRoot = new VisualElement();
            _linesRoot.style.flexDirection = FlexDirection.Column;
            _linesRoot.style.paddingLeft = theme.Px(8f);
            _linesRoot.style.paddingRight = theme.Px(8f);
            _linesRoot.style.display = DisplayStyle.None;
            _usageRoot = new VisualElement();
            _usageRoot.style.flexDirection = FlexDirection.Column;
            _usageRoot.style.paddingLeft = theme.Px(8f);
            _usageRoot.style.paddingRight = theme.Px(8f);
            _usageRoot.style.paddingTop = theme.Px(6f);
            _scroll.Add(_linesRoot);
            _scroll.Add(_usageRoot);
            Root.Add(_scroll);

            VisualElement inputRow = new VisualElement();
            inputRow.style.flexDirection = FlexDirection.Row;
            inputRow.style.alignItems = Align.Stretch;
            inputRow.style.flexShrink = 0f;
            inputRow.style.height = theme.Px(30f);
            inputRow.style.marginLeft = theme.Px(8f);
            inputRow.style.marginRight = theme.Px(8f);
            inputRow.style.marginBottom = theme.Px(8f);
            inputRow.style.backgroundColor = theme.Input;
            inputRow.style.borderTopWidth = 1f;
            inputRow.style.borderRightWidth = 1f;
            inputRow.style.borderBottomWidth = 1f;
            inputRow.style.borderLeftWidth = 1f;
            inputRow.style.borderTopColor = theme.Line;
            inputRow.style.borderRightColor = theme.Line;
            inputRow.style.borderBottomColor = theme.Line;
            inputRow.style.borderLeftColor = theme.Line;

            _prompt = theme.MakeLabel(">", 12, FontStyle.Normal, theme.Text);
            _prompt.style.paddingLeft = theme.Px(8f);
            _prompt.style.paddingRight = theme.Px(4f);
            _prompt.style.unityTextAlign = TextAnchor.MiddleLeft;
            inputRow.Add(_prompt);

            VisualElement fieldHost = new VisualElement();
            fieldHost.style.flexGrow = 1f;
            fieldHost.style.position = Position.Relative;
            _input = new TextField();
            _input.multiline = false;
            _input.style.position = Position.Absolute;
            _input.style.left = 0f;
            _input.style.right = 0f;
            _input.style.top = 0f;
            _input.style.bottom = 0f;
            theme.FlatField(_input, Color.clear, theme.CmdEcho, false);
            _input.RegisterCallback<FocusInEvent>(_ => theme.FlatField(_input, Color.clear, theme.CmdEcho, false));
            _input.RegisterCallback<FocusOutEvent>(_ => theme.FlatField(_input, Color.clear, theme.CmdEcho, false));
            _input.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            _input.RegisterCallback<NavigationSubmitEvent>(evt =>
            {
                evt.StopPropagation();
                evt.PreventDefault();
            }, TrickleDown.TrickleDown);
            _placeholder = theme.MakeLabel("输入命令", 12, FontStyle.Normal, theme.CmdDim);
            _placeholder.style.position = Position.Absolute;
            _placeholder.style.left = theme.Px(2f);
            _placeholder.style.top = 0f;
            _placeholder.style.bottom = 0f;
            _placeholder.style.unityTextAlign = TextAnchor.MiddleLeft;
            fieldHost.Add(_input);
            fieldHost.Add(_placeholder);
            inputRow.Add(fieldHost);

            _run = new GmClick("执行");
            GmClick run = _run;
            run.style.width = theme.Px(72f);
            run.style.backgroundColor = theme.ButtonFace;
            run.style.borderLeftWidth = 1f;
            run.style.borderLeftColor = theme.Line;
            run.Caption.style.fontSize = theme.Font(12);
            run.Caption.style.color = theme.Text;
            run.Caption.style.unityFontStyleAndWeight = FontStyle.Normal;
            run.Clicked = SubmitFromButton;
            inputRow.Add(run);
            Root.Add(inputRow);
            RebuildUsage();
        }

        public void ApplyMetrics()
        {
            if (Root == null || _input == null)
                return;

            VisualElement inputRow = Root[Root.childCount - 1];
            inputRow.style.height = _theme.Px(30f);
            inputRow.style.marginLeft = _theme.Px(8f);
            inputRow.style.marginRight = _theme.Px(8f);
            inputRow.style.marginBottom = _theme.Px(8f);
            _prompt.style.fontSize = _theme.Font(12);
            _prompt.style.paddingLeft = _theme.Px(8f);
            _prompt.style.paddingRight = _theme.Px(4f);
            _placeholder.style.fontSize = _theme.Font(12);
            _placeholder.style.left = _theme.Px(2f);
            _theme.FlatField(_input, Color.clear, _theme.CmdEcho, false);
            if (_run != null)
            {
                _run.style.width = _theme.Px(72f);
                _run.Caption.style.fontSize = _theme.Font(12);
            }
            for (int i = 0; i < _outputLabels.Count; i++)
                _outputLabels[i].style.fontSize = _theme.Font(12);
            for (int i = 0; i < _usageLabels.Count; i++)
                _usageLabels[i].style.fontSize = _theme.Font(12);
        }

        public void Tick(bool present)
        {
            if (present)
            {
                PollHistoryKeys();
                if (_historyMove != 0)
                {
                    MoveHistory(_historyMove);
                    _historyMove = 0;
                }

                PollEnter();
            }
            if (_clearRequested)
            {
                GM.ClearOutput();
                _clearRequested = false;
            }

            if (_submit)
            {
                _submit = false;
                string line = _pendingLine ?? string.Empty;
                _pendingLine = null;
                if (!string.IsNullOrWhiteSpace(line))
                {
                    if (_history.Count == 0 || _history[_history.Count - 1] != line)
                        _history.Add(line);
                    if (_history.Count > GmCommandHistoryFile.Capacity)
                        _history.RemoveAt(0);
                    GM.Execute(line);
                }

                if (!_enterHeld)
                    FocusInput();
                else
                    _refocusAfterEnter = true;
            }

            if (_clearHistoryRequested || GM.ConsumeClearHistory())
            {
                _history.Clear();
                _historyIndex = -1;
                _draft = string.Empty;
                _historyMove = 0;
                GmCommandHistoryFile.Delete();
                _clearHistoryRequested = false;
            }

            int version = GM.OutputVersion;
            if (version != _seenVersion)
            {
                int previous = _lines.Count;
                GM.CopyOutput(_lines);
                _seenVersion = version;
                if (_lines.Count > previous)
                    _forceScroll = true;
            }

            if (!present)
                return;

            if (version != _boundVersion || GM.RegistrationVersion != _usageRegistration)
                BindOutput();

            if (_placeholder != null)
            {
                bool show = string.IsNullOrEmpty(_input.value) && !IsFocused;
                if (show != _placeholderShown)
                {
                    _placeholderShown = show;
                    _placeholder.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            if (_forceScroll && _scroll != null)
            {
                _forceScroll = false;
                _scroll.schedule.Execute(() => _scroll.scrollOffset = new Vector2(0f, float.MaxValue));
            }
        }

        private bool IsFocused
        {
            get
            {
                if (_input == null || _input.panel == null)
                    return false;

                VisualElement focused = _input.panel.focusController.focusedElement as VisualElement;
                return focused != null && (focused == _input || _input.Contains(focused));
            }
        }

        private void OnInputKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter
                && evt.character != '\n' && evt.character != '\r')
                return;

            evt.StopPropagation();
            evt.PreventDefault();
            if (_enterHeld)
                return;

            _enterHeld = true;
            _refocusAfterEnter = true;
            Submit(_input.value);
        }

        private void PollEnter()
        {
            bool enterDown = GmInput.GetSubmitGMCommandShortcutKeyTriggered(out _)
                || GmInput.GetSubmitGMCommandKeypadShortcutKeyTriggered(out _);
            if (!enterDown)
            {
                if (_enterHeld || _refocusAfterEnter)
                {
                    _enterHeld = false;
                    if (_refocusAfterEnter)
                    {
                        _refocusAfterEnter = false;
                        FocusInput();
                    }
                }
                else
                    _enterHeld = false;
                return;
            }

            if (_enterHeld || !IsFocused)
                return;

            _enterHeld = true;
            _refocusAfterEnter = true;
            Submit(_input.value);
        }

        private void SubmitFromButton()
        {
            _refocusAfterEnter = false;
            Submit(_input.value);
            FocusInput();
        }

        private void Submit(string line)
        {
            _pendingLine = line;
            _input.value = string.Empty;
            _historyIndex = -1;
            _submit = true;
        }

        private void PollHistoryKeys()
        {
            bool previous = GmInput.GetShowPreviousGMCommandShortcutKeyTriggered(out _);
            bool next = GmInput.GetShowNextGMCommandShortcutKeyTriggered(out _);
            if (IsFocused && previous && !_previousHistoryHeld)
                _historyMove = -1;
            if (IsFocused && next && !_nextHistoryHeld)
                _historyMove = 1;
            _previousHistoryHeld = previous;
            _nextHistoryHeld = next;
        }

        private void MoveHistory(int direction)
        {
            if (_history.Count == 0)
                return;

            if (direction < 0)
            {
                if (_historyIndex < 0)
                {
                    _draft = _input.value;
                    _historyIndex = _history.Count - 1;
                }
                else if (_historyIndex > 0)
                {
                    _historyIndex--;
                }

                _input.value = _history[_historyIndex];
                return;
            }

            if (_historyIndex < 0)
                return;

            _historyIndex++;
            if (_historyIndex >= _history.Count)
            {
                _historyIndex = -1;
                _input.value = _draft ?? string.Empty;
                return;
            }

            _input.value = _history[_historyIndex];
        }

        private void BindOutput()
        {
            _boundVersion = GM.OutputVersion;
            bool showUsage = _lines.Count == 0;
            _linesRoot.style.display = showUsage ? DisplayStyle.None : DisplayStyle.Flex;
            _usageRoot.style.display = showUsage ? DisplayStyle.Flex : DisplayStyle.None;
            if (showUsage)
            {
                if (_usageRegistration != GM.RegistrationVersion || _usageLabels.Count == 0)
                    RebuildUsage();
                return;
            }

            while (_outputLabels.Count < _lines.Count)
            {
                Label label = _theme.MakeLabel(string.Empty, 12, FontStyle.Normal, _theme.CmdText);
                label.enableRichText = true;
                label.style.whiteSpace = WhiteSpace.Normal;
                _linesRoot.Add(label);
                _outputLabels.Add(label);
            }

            for (int i = _lines.Count; i < _outputLabels.Count; i++)
                _outputLabels[i].style.display = DisplayStyle.None;

            for (int i = 0; i < _lines.Count; i++)
            {
                Label label = _outputLabels[i];
                GmLine line = _lines[i];
                label.style.display = DisplayStyle.Flex;
                string text = line.Text ?? string.Empty;
                int kind = (int)line.Kind;
                if (label.userData is int shownKind && shownKind == kind && label.text == text)
                    continue;

                label.userData = kind;
                _theme.Tighten(label);
                label.style.marginTop = line.Kind == GmLineKind.Echo ? 2f : 0f;
                switch (line.Kind)
                {
                    case GmLineKind.Echo:
                        label.style.unityFontStyleAndWeight = FontStyle.Bold;
                        label.style.color = _theme.CmdEcho;
                        label.text = text;
                        break;
                    case GmLineKind.Warn:
                        label.style.unityFontStyleAndWeight = FontStyle.Normal;
                        label.style.color = _theme.Warn;
                        label.text = text;
                        break;
                    case GmLineKind.Error:
                        label.style.unityFontStyleAndWeight = FontStyle.Normal;
                        label.style.color = _theme.Error;
                        label.text = text;
                        break;
                    default:
                        label.style.unityFontStyleAndWeight = FontStyle.Normal;
                        label.style.color = _theme.CmdText;
                        label.text = text;
                        break;
                }
            }
        }

        private void RebuildUsage()
        {
            _usageRegistration = GM.RegistrationVersion;
            GM.CopyUsageCommands(_usage);
            _usageRoot.Clear();
            _usageLabels.Clear();
            Label tip = _theme.MakeLabel("Enter 执行    ↑↓ 历史", 12, FontStyle.Normal, _theme.CmdDim);
            _theme.Tighten(tip);
            tip.style.marginBottom = 4f;
            _usageRoot.Add(tip);
            _usageLabels.Add(tip);
            for (int i = 0; i < _usage.Count; i++)
            {
                Label name = _theme.MakeLabel(_usage[i].Name, 12, FontStyle.Bold, _theme.CmdEcho);
                _theme.Tighten(name);
                name.style.marginTop = i == 0 ? 2f : 4f;
                _usageRoot.Add(name);
                _usageLabels.Add(name);
                string hint = _usage[i].Hint ?? string.Empty;
                int start = 0;
                while (start <= hint.Length)
                {
                    int end = hint.IndexOf('\n', start);
                    if (end < 0)
                        end = hint.Length;
                    if (end > start)
                    {
                        Label row = _theme.MakeLabel(PresentUsageLine(hint.Substring(start, end - start)), 12, FontStyle.Normal, _theme.CmdText);
                        row.enableRichText = true;
                        row.style.whiteSpace = WhiteSpace.Normal;
                        _theme.Tighten(row);
                        _usageRoot.Add(row);
                        _usageLabels.Add(row);
                    }

                    if (end == hint.Length)
                        break;
                    start = end + 1;
                }
            }
        }

        private string PresentUsageLine(string line)
        {
            int hash = line.IndexOf('#');
            if (hash < 0)
                return line;

            _line.Clear();
            _line.Append(line, 0, hash);
            while (_line.Length > 0 && _line[_line.Length - 1] == ' ')
                _line.Length--;
            _line.Append("  <color=#C8C8C8>");
            int comment = hash;
            while (comment < line.Length && line[comment] == ' ')
                comment++;
            _line.Append(line, comment, line.Length - comment);
            _line.Append("</color>");
            return _line.ToString();
        }
    }
}
