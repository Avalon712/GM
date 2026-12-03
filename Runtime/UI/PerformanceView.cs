using System;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace UniGM
{
    /// <summary>
    /// 运行时性能页。帧率曲线覆盖最近两分钟，1% Low 与 0.1% Low 用最近 1000 帧计算。内存只在窗口打开时读取，之后每 10 秒刷新。
    /// </summary>
    internal sealed class PerformanceView
    {
        private const int Capacity = 1000;
        private const int GraphCapacity = 120;
        private const float MemoryRefreshSeconds = 10f;

        private static readonly Color[] BarColors =
        {
            new Color(0.35f, 0.62f, 0.95f, 1f),
            new Color(0.62f, 0.45f, 0.86f, 1f),
            new Color(0.35f, 0.78f, 0.55f, 1f),
            new Color(0.40f, 0.75f, 0.70f, 1f),
            new Color(0.90f, 0.62f, 0.28f, 1f),
            new Color(0.55f, 0.68f, 0.82f, 1f)
        };

        private readonly float[] _times = new float[Capacity];
        private readonly float[] _sort = new float[Capacity];
        private readonly float[] _graph = new float[GraphCapacity];
        private readonly StringBuilder _text = new StringBuilder(24);

        public VisualElement Root { get; private set; }

        private GmTheme _theme;
        private FpsGraphElement _graphElement;
        private Label _graphTip;
        private Label _axis;
        private Label _low1Number;
        private Label _low1Ms;
        private Label _low01Number;
        private Label _low01Ms;
        private readonly Label[] _memoryValues = new Label[6];
        private readonly VisualElement[] _memoryFills = new VisualElement[6];

        private int _count;
        private int _cursor;
        private int _lastFrame = -1;
        private int _secondFrames;
        private float _secondElapsed;
        private float _memoryElapsed;
        private bool _memoryWatching;
        private bool _ready;
        private int _generation;
        private int _applied = -1;
        private int _axisShown = -1;

        private float _avgFps;
        private float _low1Fps;
        private float _low01Fps;
        private float _low1Time;
        private float _low01Time;
        private int _graphCount;
        private int _graphHead;

        private readonly long[] _memoryBytes = { -1, -1, -1, -1, -1, -1 };
        private long _shownMemoryMax = -1;

        private float _shownLow1 = float.MinValue;
        private float _shownLow01 = float.MinValue;
        private bool _shownReady;
        private readonly long[] _shownMemory = { long.MinValue, long.MinValue, long.MinValue, long.MinValue, long.MinValue, long.MinValue };

        public void Build(GmTheme theme)
        {
            _theme = theme;
            Root = new VisualElement { name = "gm-stats" };
            Root.style.flexGrow = 1f;
            Root.style.minHeight = 0f;
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.backgroundColor = theme.Window;

            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
            theme.StyleScroll(scroll);
            VisualElement content = new VisualElement();
            content.style.flexDirection = FlexDirection.Column;
            content.style.paddingTop = theme.Px(6f);
            content.style.paddingLeft = theme.Px(8f);
            content.style.paddingRight = theme.Px(8f);
            content.style.paddingBottom = theme.Px(6f);
            scroll.Add(content);
            Root.Add(scroll);

            content.Add(BuildGraphCard());
            content.Add(BuildLowRow());
            content.Add(BuildMemoryCard());
            ApplyMetrics();
        }

        public void ApplyMetrics()
        {
            if (Root == null)
                return;

            _graphElement.style.height = _theme.Px(70f);
            _graphTip.style.fontSize = _theme.Font(10);
            _axis.style.fontSize = _theme.Font(10);
            _low1Number.style.fontSize = _theme.Font(26);
            _low01Number.style.fontSize = _theme.Font(26);
            _low1Ms.style.fontSize = _theme.Font(11);
            _low01Ms.style.fontSize = _theme.Font(11);
            for (int i = 0; i < _memoryValues.Length; i++)
                _memoryValues[i].style.fontSize = _theme.Font(12);
        }

        public void Refresh(bool visible)
        {
            if (!visible || _low1Number == null || _applied == _generation)
                return;

            _applied = _generation;
            bool readyChanged = _shownReady != _ready;
            _shownReady = _ready;
            if (readyChanged || _shownLow1 != _low1Fps)
            {
                _shownLow1 = _low1Fps;
                _low1Number.text = _ready ? Number(_low1Fps) : "—";
                _low1Ms.text = _ready ? Milliseconds(_low1Time) : "—";
            }

            if (readyChanged || _shownLow01 != _low01Fps)
            {
                _shownLow01 = _low01Fps;
                _low01Number.text = _ready ? Number(_low01Fps) : "—";
                _low01Ms.text = _ready ? Milliseconds(_low01Time) : "—";
            }

            long max = 1;
            bool memoryChanged = false;
            for (int i = 0; i < _memoryBytes.Length; i++)
            {
                if (_memoryBytes[i] > max)
                    max = _memoryBytes[i];
                if (_shownMemory[i] != _memoryBytes[i])
                    memoryChanged = true;
            }

            if (memoryChanged || _shownMemoryMax != max)
            {
                _shownMemoryMax = max;
                for (int i = 0; i < _memoryBytes.Length; i++)
                {
                    if (_shownMemory[i] != _memoryBytes[i])
                    {
                        _shownMemory[i] = _memoryBytes[i];
                        _memoryValues[i].text = FormatBytes(_memoryBytes[i]);
                    }

                    float ratio = _memoryBytes[i] < 0 ? 0f : (float)_memoryBytes[i] / max;
                    _memoryFills[i].style.width = Length.Percent(Mathf.Clamp01(ratio) * 100f);
                }
            }

            int axis = Mathf.Max(1, Mathf.CeilToInt(GraphMax()));
            if (_axisShown != axis)
            {
                _axisShown = axis;
                _text.Clear();
                _text.Append("0 – ");
                _text.Append(axis);
                _text.Append(" fps");
                _axis.text = _text.ToString();
            }

            _graphElement.Touch();
        }

        internal void Sample(bool windowOpen)
        {
            if (_lastFrame == Time.frameCount)
                return;

            _lastFrame = Time.frameCount;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
                return;

            _times[_cursor] = dt;
            _cursor = (_cursor + 1) % Capacity;
            if (_count < Capacity)
                _count++;

            _secondFrames++;
            _secondElapsed += dt;
            if (windowOpen && _memoryWatching)
            {
                _memoryElapsed += dt;
                if (_memoryElapsed >= MemoryRefreshSeconds)
                {
                    ReadMemory();
                    _memoryElapsed = 0f;
                    _generation++;
                }
            }
            else if (!windowOpen)
            {
                _memoryWatching = false;
            }

            if (_secondElapsed < 1f)
                return;

            _avgFps = _secondFrames / _secondElapsed;
            ComputeLows();
            PushGraph(_avgFps);
            _ready = true;
            _secondFrames = 0;
            _secondElapsed = 0f;
            _generation++;
        }

        internal void OnWindowOpened()
        {
            ReadMemory();
            _memoryElapsed = 0f;
            _memoryWatching = true;
            _generation++;
        }

        private VisualElement BuildGraphCard()
        {
            VisualElement card = Card();
            VisualElement head = Head();
            _graphTip = _theme.MakeLabel("Last 2 minutes", 10, FontStyle.Normal, _theme.Muted);
            head.Add(_graphTip);
            _axis = _theme.MakeLabel("0 – 60 fps", 10, FontStyle.Normal, _theme.Muted);
            _axis.style.marginLeft = StyleKeyword.Auto;
            head.Add(_axis);
            card.Add(head);

            _graphElement = new FpsGraphElement(_graph, _theme.Graph);
            _graphElement.style.height = _theme.Px(70f);
            _graphElement.style.marginTop = _theme.Px(2f);
            _graphElement.style.marginLeft = _theme.Px(8f);
            _graphElement.style.marginRight = _theme.Px(8f);
            _graphElement.style.marginBottom = _theme.Px(6f);
            _graphElement.Count = _graphCount;
            _graphElement.Head = _graphHead;
            card.Add(_graphElement);
            return card;
        }

        private VisualElement BuildLowRow()
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = _theme.Px(6f);
            row.Add(LowCard("1% Low", "最近 1000 帧里最慢的 1%", _theme.Low1, out _low1Number, out _low1Ms, false));
            row.Add(LowCard("0.1% Low", "最近 1000 帧里最慢的 0.1%", _theme.Low01, out _low01Number, out _low01Ms, true));
            return row;
        }

        private VisualElement LowCard(string title, string tip, Color accent, out Label number, out Label ms, bool gap)
        {
            VisualElement card = Card();
            card.style.flexGrow = 1f;
            card.style.flexShrink = 1f;
            card.style.flexBasis = 0;
            card.style.minWidth = 0f;
            card.style.marginLeft = gap ? _theme.Px(6f) : 0f;
            card.style.paddingTop = _theme.Px(6f);
            card.style.paddingLeft = _theme.Px(10f);
            card.style.paddingRight = _theme.Px(10f);
            card.style.paddingBottom = _theme.Px(6f);

            VisualElement titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            VisualElement dot = new VisualElement();
            dot.pickingMode = PickingMode.Ignore;
            dot.style.width = 8f;
            dot.style.height = 8f;
            dot.style.borderTopLeftRadius = 4f;
            dot.style.borderTopRightRadius = 4f;
            dot.style.borderBottomLeftRadius = 4f;
            dot.style.borderBottomRightRadius = 4f;
            dot.style.backgroundColor = accent;
            dot.style.marginRight = 6f;
            titleRow.Add(dot);
            titleRow.Add(_theme.MakeLabel(title, 11, FontStyle.Normal, _theme.Muted));
            card.Add(titleRow);
            Label hint = _theme.MakeLabel(tip, 10, FontStyle.Normal, _theme.Muted);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginTop = 2f;
            card.Add(hint);

            VisualElement valueRow = new VisualElement();
            valueRow.style.flexDirection = FlexDirection.Row;
            valueRow.style.alignItems = Align.FlexEnd;
            valueRow.style.marginTop = _theme.Px(4f);
            number = _theme.MakeLabel("—", 26, FontStyle.Normal, accent);
            valueRow.Add(number);
            Label unit = _theme.MakeLabel("fps", 12, FontStyle.Normal, _theme.Muted);
            unit.style.marginLeft = 4f;
            unit.style.marginBottom = 4f;
            valueRow.Add(unit);
            card.Add(valueRow);

            ms = _theme.MakeLabel("—", 11, FontStyle.Normal, _theme.Muted);
            ms.style.marginTop = 2f;
            card.Add(ms);
            return card;
        }

        private VisualElement BuildMemoryCard()
        {
            VisualElement card = Card();
            card.style.marginTop = _theme.Px(6f);
            VisualElement head = Head();
            head.Add(_theme.MakeLabel("内存", 12, FontStyle.Normal, _theme.Text));
            Label hint = _theme.MakeLabel("打开后每 10 秒", 10, FontStyle.Normal, _theme.Muted);
            hint.style.marginLeft = StyleKeyword.Auto;
            head.Add(hint);
            card.Add(head);

            string[] names = { "总分配", "总保留", "Mono 已用", "Mono 堆", "图形驱动", "托管内存" };
            for (int i = 0; i < names.Length; i++)
            {
                VisualElement row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = _theme.Px(24f);
                row.style.paddingLeft = _theme.Px(10f);
                row.style.paddingRight = _theme.Px(10f);

                Label name = _theme.MakeLabel(names[i], 12, FontStyle.Normal, _theme.Text);
                name.style.width = _theme.Px(72f);
                row.Add(name);

                VisualElement track = new VisualElement();
                track.pickingMode = PickingMode.Ignore;
                track.style.flexGrow = 1f;
                track.style.height = 4f;
                track.style.backgroundColor = _theme.Track;
                track.style.borderTopLeftRadius = 2f;
                track.style.borderTopRightRadius = 2f;
                track.style.borderBottomLeftRadius = 2f;
                track.style.borderBottomRightRadius = 2f;
                VisualElement fill = new VisualElement();
                fill.pickingMode = PickingMode.Ignore;
                fill.style.height = Length.Percent(100f);
                fill.style.width = Length.Percent(0f);
                fill.style.backgroundColor = BarColors[i];
                fill.style.borderTopLeftRadius = 2f;
                fill.style.borderBottomLeftRadius = 2f;
                track.Add(fill);
                row.Add(track);

                Label value = _theme.MakeLabel("—", 12, FontStyle.Normal, _theme.Text);
                value.style.width = _theme.Px(72f);
                value.style.unityTextAlign = TextAnchor.MiddleRight;
                value.style.marginLeft = _theme.Px(8f);
                row.Add(value);
                _memoryFills[i] = fill;
                _memoryValues[i] = value;
                card.Add(row);
            }

            return card;
        }

        private VisualElement Card()
        {
            VisualElement card = new VisualElement();
            card.style.flexShrink = 0f;
            GmTheme.Box(card, _theme.Card, _theme.CardLine);
            return card;
        }

        private static VisualElement Head()
        {
            VisualElement head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.paddingLeft = 10f;
            head.style.paddingRight = 10f;
            head.style.paddingTop = 6f;
            head.style.paddingBottom = 2f;
            return head;
        }

        private void PushGraph(float fps)
        {
            _graph[_graphHead] = fps;
            _graphHead = (_graphHead + 1) % GraphCapacity;
            if (_graphCount < GraphCapacity)
                _graphCount++;
            if (_graphElement == null)
                return;

            _graphElement.Count = _graphCount;
            _graphElement.Head = _graphHead;
        }

        private float GraphMax()
        {
            float max = 1f;
            int start = _graphCount < GraphCapacity ? 0 : _graphHead;
            for (int i = 0; i < _graphCount; i++)
            {
                float sample = _graph[(start + i) % GraphCapacity];
                if (sample > max)
                    max = sample;
            }

            return max;
        }

        private void ComputeLows()
        {
            if (_count == 0)
                return;

            Array.Copy(_times, _sort, _count);
            Array.Sort(_sort, 0, _count);
            _low1Time = AverageSlowest(_count, Mathf.Max(1, Mathf.CeilToInt(_count * 0.01f)));
            _low01Time = AverageSlowest(_count, Mathf.Max(1, Mathf.CeilToInt(_count * 0.001f)));
            _low1Fps = _low1Time > 0.001f ? 1000f / _low1Time : 0f;
            _low01Fps = _low01Time > 0.001f ? 1000f / _low01Time : 0f;
        }

        private float AverageSlowest(int count, int take)
        {
            double sum = 0d;
            int start = count - take;
            for (int i = start; i < count; i++)
                sum += _sort[i];

            return (float)(sum / take * 1000d);
        }

        private void ReadMemory()
        {
            _memoryBytes[0] = Profiler.GetTotalAllocatedMemoryLong();
            _memoryBytes[1] = Profiler.GetTotalReservedMemoryLong();
            _memoryBytes[2] = Profiler.GetMonoUsedSizeLong();
            _memoryBytes[3] = Profiler.GetMonoHeapSizeLong();
            _memoryBytes[4] = Profiler.GetAllocatedMemoryForGraphicsDriver();
            _memoryBytes[5] = GC.GetTotalMemory(false);
        }

        private string Number(float value)
        {
            return value.ToString("0.0");
        }

        private string Milliseconds(float ms)
        {
            _text.Clear();
            _text.Append(ms.ToString("0.00"));
            _text.Append(" ms");
            return _text.ToString();
        }

        private string FormatBytes(long bytes)
        {
            if (bytes < 0)
                return "—";

            _text.Clear();
            double mb = bytes / (1024d * 1024d);
            if (mb >= 1024d)
            {
                _text.Append((mb / 1024d).ToString("0.00"));
                _text.Append(" GB");
            }
            else
            {
                _text.Append(mb.ToString("0.0"));
                _text.Append(" MB");
            }

            return _text.ToString();
        }

        private sealed class FpsGraphElement : VisualElement
        {
            private readonly float[] _samples;
            private readonly Color _stroke;

            public int Count;
            public int Head;

            public FpsGraphElement(float[] samples, Color stroke)
            {
                _samples = samples;
                _stroke = stroke;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Paint;
            }

            public void Touch()
            {
                MarkDirtyRepaint();
            }

            private void Paint(MeshGenerationContext context)
            {
                int count = Count;
                if (count < 2)
                    return;

                float width = contentRect.width;
                float height = contentRect.height;
                if (width < 2f || height < 2f)
                    return;

                int capacity = _samples.Length;
                int start = count < capacity ? 0 : Head;
                float max = 1f;
                for (int i = 0; i < count; i++)
                {
                    float sample = _samples[(start + i) % capacity];
                    if (sample > max)
                        max = sample;
                }

                Painter2D painter = context.painter2D;
                painter.lineWidth = 1f;
                painter.strokeColor = new Color(1f, 1f, 1f, 0.08f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(0f, height - 1f));
                painter.LineTo(new Vector2(width, height - 1f));
                painter.Stroke();

                painter.lineWidth = 1.5f;
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                painter.strokeColor = _stroke;
                painter.BeginPath();
                float span = count - 1;
                for (int i = 0; i < count; i++)
                {
                    float sample = _samples[(start + i) % capacity];
                    float x = width * (i / span);
                    float y = height - 3f - (sample / max) * (height - 8f);
                    Vector2 point = new Vector2(x, y);
                    if (i == 0)
                        painter.MoveTo(point);
                    else
                        painter.LineTo(point);
                }

                painter.Stroke();
            }
        }
    }
}
