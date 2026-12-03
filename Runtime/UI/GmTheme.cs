using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UniGM
{
    internal sealed class GmTheme
    {
        public readonly Color Window = new Color(0.145f, 0.145f, 0.150f, 1f);
        public readonly Color Header = new Color(0.118f, 0.118f, 0.122f, 1f);
        public readonly Color TitleBar = new Color(0.168f, 0.172f, 0.182f, 1f);
        public readonly Color CloseFace = new Color(0.250f, 0.250f, 0.260f, 1f);
        public readonly Color CloseHover = new Color(0.720f, 0.250f, 0.230f, 1f);
        public readonly Color Card = new Color(0.176f, 0.180f, 0.190f, 1f);
        public readonly Color CardLine = new Color(0.30f, 0.31f, 0.34f, 1f);
        public readonly Color Line = new Color(0.22f, 0.22f, 0.24f, 1f);
        public readonly Color Text = new Color(0.880f, 0.880f, 0.860f, 1f);
        public readonly Color Muted = new Color(0.560f, 0.560f, 0.540f, 1f);
        public readonly Color EditorBlue = new Color(0.286f, 0.510f, 0.780f, 1f);
        public readonly Color Console = new Color(0.360f, 0.560f, 0.860f, 1f);
        public readonly Color Warn = new Color(0.920f, 0.620f, 0.220f, 1f);
        public readonly Color Error = new Color(0.860f, 0.340f, 0.300f, 1f);
        public readonly Color ButtonFace = new Color(0.230f, 0.230f, 0.240f, 1f);
        public readonly Color ButtonHover = new Color(0.290f, 0.290f, 0.300f, 1f);
        public readonly Color Row = new Color(0.210f, 0.214f, 0.224f, 1f);
        public readonly Color DetailBack = new Color(0.110f, 0.110f, 0.114f, 1f);
        public readonly Color CmdBack = new Color(0.070f, 0.070f, 0.074f, 1f);
        public readonly Color CmdText = new Color(0.820f, 0.820f, 0.800f, 1f);
        public readonly Color CmdEcho = new Color(0.940f, 0.940f, 0.920f, 1f);
        public readonly Color CmdDim = new Color(0.500f, 0.500f, 0.480f, 1f);
        public readonly Color Input = new Color(0.100f, 0.100f, 0.108f, 1f);
        public readonly Color Graph = new Color(0.450f, 0.700f, 0.980f, 1f);
        public readonly Color Low1 = new Color(0.960f, 0.780f, 0.280f, 1f);
        public readonly Color Low01 = new Color(0.940f, 0.420f, 0.380f, 1f);
        public readonly Color Track = new Color(0.280f, 0.280f, 0.300f, 1f);

        public float Scale { get; private set; } = 1.2f;

        public void SetScale(float scale)
        {
            Scale = scale;
        }

        public float Px(float value)
        {
            return Mathf.Round(value * Scale);
        }

        public int Font(int size)
        {
            return Mathf.Max(10, Mathf.RoundToInt(size * Scale));
        }

        public Label MakeLabel(string text, int size, FontStyle fontStyle, Color color)
        {
            Label label = new Label(text);
            label.pickingMode = PickingMode.Ignore;
            label.style.fontSize = Font(size);
            label.style.unityFontStyleAndWeight = fontStyle;
            label.style.color = color;
            label.style.flexShrink = 0;
            return label;
        }

        public void Tighten(Label label)
        {
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.style.minHeight = 0f;
            label.style.unityParagraphSpacing = 0f;
        }

        public void StyleScroll(ScrollView scroll)
        {
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.style.flexGrow = 1f;
            scroll.style.minHeight = 0f;
            scroll.AddToClassList("gm-scroll");
            ApplyScroll(scroll);
            scroll.RegisterCallback<AttachToPanelEvent>(_ => ApplyScroll(scroll));
        }

        private static readonly Color ScrollTrack = new Color(0.15f, 0.15f, 0.15f, 1f);
        private static readonly Color Thumb = new Color(0.46f, 0.46f, 0.46f, 1f);
        private const float ScrollSize = 12f;

        private static void ApplyScroll(ScrollView scroll)
        {
            StyleBar(scroll.verticalScroller);
            scroll.horizontalScroller.style.display = DisplayStyle.None;
        }

        private static void StyleBar(Scroller scroller)
        {
            if (scroller == null)
                return;

            scroller.style.width = ScrollSize;
            scroller.style.minWidth = ScrollSize;
            scroller.style.maxWidth = ScrollSize;
            scroller.style.backgroundColor = ScrollTrack;
            scroller.style.backgroundImage = StyleKeyword.None;
            StyleArrow(scroller.lowButton, "\u25B2");
            StyleArrow(scroller.highButton, "\u25BC");
            scroller.slider.style.marginTop = 0f;
            scroller.slider.style.marginBottom = 0f;
            scroller.slider.style.marginLeft = 0f;
            scroller.slider.style.marginRight = 0f;
            scroller.slider.style.backgroundColor = ScrollTrack;
            scroller.slider.style.backgroundImage = StyleKeyword.None;

            VisualElement tracker = scroller.slider.Q(null, "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = ScrollTrack;
                tracker.style.backgroundImage = StyleKeyword.None;
                tracker.style.borderTopWidth = 0f;
                tracker.style.borderRightWidth = 0f;
                tracker.style.borderBottomWidth = 0f;
                tracker.style.borderLeftWidth = 0f;
            }

            VisualElement dragger = scroller.slider.Q(null, "unity-base-slider__dragger");
            if (dragger == null)
                return;

            dragger.style.width = 8f;
            dragger.style.alignSelf = Align.Center;
            dragger.style.backgroundColor = Thumb;
            dragger.style.backgroundImage = StyleKeyword.None;
            dragger.style.borderTopWidth = 0f;
            dragger.style.borderRightWidth = 0f;
            dragger.style.borderBottomWidth = 0f;
            dragger.style.borderLeftWidth = 0f;
            dragger.style.borderTopLeftRadius = 4f;
            dragger.style.borderTopRightRadius = 4f;
            dragger.style.borderBottomLeftRadius = 4f;
            dragger.style.borderBottomRightRadius = 4f;
        }

        private static void StyleArrow(VisualElement button, string arrow)
        {
            if (button == null)
                return;

            button.style.display = DisplayStyle.Flex;
            button.style.visibility = Visibility.Visible;
            button.style.height = ScrollSize;
            button.style.minHeight = ScrollSize;
            button.style.maxHeight = ScrollSize;
            button.style.marginTop = 0f;
            button.style.marginBottom = 0f;
            button.style.paddingTop = 0f;
            button.style.paddingBottom = 0f;
            button.style.paddingLeft = 0f;
            button.style.paddingRight = 0f;
            button.style.backgroundColor = ScrollTrack;
            button.style.backgroundImage = StyleKeyword.None;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            if (button.Q("gm-arrow") != null)
                return;

            button.Clear();
            Label mark = new Label(arrow) { name = "gm-arrow" };
            mark.pickingMode = PickingMode.Ignore;
            mark.style.fontSize = 8;
            mark.style.color = new Color(0.72f, 0.72f, 0.72f, 1f);
            mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.style.marginTop = 0f;
            mark.style.marginBottom = 0f;
            mark.style.paddingTop = 0f;
            mark.style.paddingBottom = 0f;
            button.Add(mark);
        }

        public static void Box(VisualElement element, Color fill, Color line)
        {
            element.style.backgroundColor = fill;
            element.style.borderTopWidth = 1f;
            element.style.borderRightWidth = 1f;
            element.style.borderBottomWidth = 1f;
            element.style.borderLeftWidth = 1f;
            element.style.borderTopColor = line;
            element.style.borderRightColor = line;
            element.style.borderBottomColor = line;
            element.style.borderLeftColor = line;
            element.style.borderTopLeftRadius = 4f;
            element.style.borderTopRightRadius = 4f;
            element.style.borderBottomLeftRadius = 4f;
            element.style.borderBottomRightRadius = 4f;
        }

        public void FlatField(TextField field, Color fill, Color text, bool border)
        {
            field.style.marginLeft = 0f;
            field.style.marginRight = 0f;
            field.style.marginTop = 0f;
            field.style.marginBottom = 0f;
            field.style.paddingLeft = 0f;
            field.style.paddingRight = 0f;
            field.style.paddingTop = 0f;
            field.style.paddingBottom = 0f;
            field.style.backgroundColor = fill;
            field.style.color = text;
            field.style.fontSize = Font(12);
            field.style.flexGrow = 1f;
            field.style.minWidth = 0f;
            field.style.minHeight = 0f;
            float width = border ? 1f : 0f;
            field.style.borderTopWidth = width;
            field.style.borderRightWidth = width;
            field.style.borderBottomWidth = width;
            field.style.borderLeftWidth = width;
            field.style.borderTopColor = Line;
            field.style.borderRightColor = Line;
            field.style.borderBottomColor = Line;
            field.style.borderLeftColor = Line;
            field.style.borderTopLeftRadius = border ? 3f : 0f;
            field.style.borderTopRightRadius = border ? 3f : 0f;
            field.style.borderBottomLeftRadius = border ? 3f : 0f;
            field.style.borderBottomRightRadius = border ? 3f : 0f;
            field.labelElement.style.display = DisplayStyle.None;
            field.labelElement.style.width = 0f;
            field.labelElement.style.minWidth = 0f;
            field.labelElement.style.marginLeft = 0f;
            field.labelElement.style.marginRight = 0f;

            VisualElement input = field.Q(className: TextInputBaseField<string>.inputUssClassName);
            if (input == null)
                return;

            input.style.marginLeft = 0f;
            input.style.marginRight = 0f;
            input.style.marginTop = 0f;
            input.style.marginBottom = 0f;
            input.style.paddingTop = 0f;
            input.style.paddingBottom = 0f;
            input.style.paddingLeft = border ? Px(8f) : Px(2f);
            input.style.paddingRight = Px(6f);
            input.style.borderTopWidth = 0f;
            input.style.borderRightWidth = 0f;
            input.style.borderBottomWidth = 0f;
            input.style.borderLeftWidth = 0f;
            input.style.borderTopColor = Color.clear;
            input.style.borderRightColor = Color.clear;
            input.style.borderBottomColor = Color.clear;
            input.style.borderLeftColor = Color.clear;
            input.style.backgroundColor = fill;
            input.style.color = text;
            input.style.fontSize = Font(12);
            CaretBlink.Bind(field, input);
            input.style.minHeight = 0f;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
            input.style.borderTopLeftRadius = 0f;
            input.style.borderTopRightRadius = 0f;
            input.style.borderBottomLeftRadius = 0f;
            input.style.borderBottomRightRadius = 0f;
        }

        // UITK 2022.x has no built-in caret blink; Unity staff recommend schedule + --unity-cursor-color / USS class.
        private sealed class CaretBlink
        {
            private const string HiddenClass = "gm-caret-hidden";
            private readonly TextField _field;
            private readonly VisualElement _input;
            private IVisualElementScheduledItem _tick;
            private bool _visible = true;

            private CaretBlink(TextField field, VisualElement input)
            {
                _field = field;
                _input = input;
            }

            public static void Bind(TextField field, VisualElement input)
            {
                CaretBlink state = field.userData as CaretBlink;
                if (state == null)
                {
                    state = new CaretBlink(field, input);
                    field.userData = state;
                    field.RegisterCallback<FocusInEvent>(_ => state.Start());
                    field.RegisterCallback<FocusOutEvent>(_ => state.Stop());
                    field.RegisterCallback<KeyDownEvent>(_ => state.Show(), TrickleDown.TrickleDown);
                    field.RegisterValueChangedCallback(_ => state.Show());
                    field.RegisterCallback<AttachToPanelEvent>(_ => state.Paint(true));
                }

                state.Paint(true);
                if (IsFocused(field))
                    state.Start();
            }

            private static bool IsFocused(TextField field)
            {
                if (field.panel == null)
                    return false;

                VisualElement focused = field.panel.focusController.focusedElement as VisualElement;
                return focused != null && (focused == field || field.Contains(focused));
            }

            private void Start()
            {
                Paint(true);
                if (_tick != null)
                {
                    _tick.Resume();
                    return;
                }

                _tick = _field.schedule.Execute(Toggle).Every(530);
            }

            private void Stop()
            {
                if (_tick != null)
                    _tick.Pause();

                Paint(true);
            }

            private void Show()
            {
                Paint(true);
            }

            private void Toggle()
            {
                if (!IsFocused(_field))
                {
                    Stop();
                    return;
                }

                Paint(!_visible);
            }

            private void Paint(bool visible)
            {
                _visible = visible;
                _input.EnableInClassList(HiddenClass, !visible);
            }
        }
    }

    internal sealed class GmClick : VisualElement
    {
        public readonly Label Caption;
        public Action Clicked;

        public GmClick(string text)
        {
            focusable = false;
            pickingMode = PickingMode.Position;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.flexShrink = 0f;
            Caption = new Label(text);
            Caption.pickingMode = PickingMode.Ignore;
            Caption.style.unityFontStyleAndWeight = FontStyle.Normal;
            Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(Caption);
            RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button == 0 && Clicked != null)
                    Clicked();
            });
        }
    }
}
