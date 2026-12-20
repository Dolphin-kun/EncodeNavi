using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace EncodeNavi.OutputDialog
{
    internal sealed class SketchHintPresenter(Window owner) : OverlayHintPresenter(owner)
    {
        private const double PenThickness = 2.2;
        private const double LoopPadding = 6;
        private const double LoopOvershoot = 0.12;
        private const double LoopStep = 3;
        private const double LineStep = 6;
        private const double ArrowLength = 9;
        private const double ArrowAngle = 28;
        private const double NoteTilt = 1.6;

        private static readonly Color RedInk = Color.FromRgb(0xE5, 0x39, 0x35);
        private static readonly Color Ink = Color.FromRgb(0x2B, 0x2B, 0x2B);
        private static readonly Color NotePaper = Color.FromRgb(0xFF, 0xF5, 0x9D);
        private static readonly Color NoteEdge = Color.FromRgb(0xE8, 0xD8, 0x5A);
        private static readonly Color Tape = Color.FromArgb(0x99, 0xF0, 0xE6, 0xD2);
        private static readonly FontFamily PenFont = new("UD Digi Kyokasho NP, UD Digi Kyokasho N, Yu Gothic UI");

        protected override string ThemeName => Texts.HintThemeSketch;

        protected override string PrepareStyle() => ThemeName;

        protected override void BeginDraw()
        {
        }

        protected override FrameworkElement CreateLabel(OutputHint hint, int number, double labelWidth)
        {
            var buttonsWidth = hint.CopyText != null ? 70 : 0;
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock
            {
                Text = $"{number}.",
                Foreground = Frozen(RedInk),
                FontFamily = PenFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            content.Children.Add(new TextBlock
            {
                Text = hint.Text,
                Foreground = Frozen(Ink),
                FontFamily = PenFont,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = Math.Max(80, labelWidth - buttonsWidth - 40),
            });
            if (hint.CopyText is { } copyText)
                content.Children.Add(CreateButton(copyText));

            var note = new Border
            {
                Background = Frozen(NotePaper),
                BorderBrush = Frozen(NoteEdge),
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(10, 6, 10, 5),
                Child = content,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 2, Direction = 290, Opacity = 0.35 },
            };
            var tape = new Border
            {
                Background = Frozen(Tape),
                Width = 38,
                Height = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -6, 0, 0),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(number % 2 == 0 ? 4 : -4),
                IsHitTestVisible = false,
            };

            var group = new TransformGroup();
            group.Children.Add(new RotateTransform(number % 2 == 0 ? NoteTilt : -NoteTilt));
            group.Children.Add(new TranslateTransform());
            var root = new Grid
            {
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = group,
            };
            root.Children.Add(note);
            root.Children.Add(tape);
            root.Measure(new Size(labelWidth, double.PositiveInfinity));
            return root;
        }

        protected override void AddHint(OutputHint hint, int number, Rect target, FrameworkElement label, Point[] points, double labelLeft, double labelY)
        {
            var random = new Random(HashCode.Combine(number, hint.Target, hint.Text));
            var ink = Frozen(RedInk);

            var loopPoints = CreateLoop(target, random);
            var loop = CreatePen(loopPoints, ink);

            var linePoints = CreateLeader(target, points, random);
            var line = CreatePen(linePoints, ink);
            var arrow = CreateArrow(linePoints, ink);

            PlaceLabel(label, labelLeft, labelY);

            Canvas.Children.Add(loop);
            Canvas.Children.Add(line);
            Canvas.Children.Add(arrow);
            Canvas.Children.Add(label);

            if (!IsFirstShow(hint))
                return;
            var begin = TimeSpan.FromMilliseconds((number - 1) * 90);
            DrawOn(loop, loopPoints, begin, TimeSpan.FromMilliseconds(380));
            DrawOn(line, linePoints, begin + TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(220));
            FadeIn(arrow, begin + TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(120));
            DropIn(label, begin + TimeSpan.FromMilliseconds(420));
        }

        private static List<Point> CreateLoop(Rect target, Random random)
        {
            var halfWidth = target.Width / 2 + LoopPadding;
            var halfHeight = target.Height / 2 + LoopPadding;
            var radius = Math.Min(halfHeight, 14);
            var center = new Point(target.Left + target.Width / 2, target.Top + target.Height / 2);
            var straightX = halfWidth - radius;
            var straightY = halfHeight - radius;
            var arc = Math.PI * radius / 2;
            double[] segments = [straightX * 2, arc, straightY * 2, arc, straightX * 2, arc, straightY * 2, arc];
            var perimeter = segments.Sum();

            (Point Point, Vector Normal) At(double s)
            {
                s %= perimeter;
                if (s < 0)
                    s += perimeter;
                var index = 0;
                while (s > segments[index] && index < segments.Length - 1)
                {
                    s -= segments[index];
                    index++;
                }
                var t = segments[index] <= 0 ? 0 : s / segments[index];
                switch (index)
                {
                    case 0: return (new Point(center.X - straightX + t * straightX * 2, center.Y - halfHeight), new Vector(0, -1));
                    case 2: return (new Point(center.X + halfWidth, center.Y - straightY + t * straightY * 2), new Vector(1, 0));
                    case 4: return (new Point(center.X + straightX - t * straightX * 2, center.Y + halfHeight), new Vector(0, 1));
                    case 6: return (new Point(center.X - halfWidth, center.Y + straightY - t * straightY * 2), new Vector(-1, 0));
                }
                var (cornerX, cornerY, startAngle) = index switch
                {
                    1 => (center.X + straightX, center.Y - straightY, -Math.PI / 2),
                    3 => (center.X + straightX, center.Y + straightY, 0.0),
                    5 => (center.X - straightX, center.Y + straightY, Math.PI / 2),
                    _ => (center.X - straightX, center.Y - straightY, Math.PI),
                };
                var angle = startAngle + t * Math.PI / 2;
                var normal = new Vector(Math.Cos(angle), Math.Sin(angle));
                return (new Point(cornerX, cornerY) + normal * radius, normal);
            }

            var start = segments[0] * (0.75 + random.NextDouble() * 0.2);
            var length = perimeter * (1 + LoopOvershoot);
            var phase1 = random.NextDouble() * Math.PI * 2;
            var phase2 = random.NextDouble() * Math.PI * 2;
            var tilt = (random.NextDouble() - 0.5) * 2 * Math.PI / 180;
            var points = new List<Point>();
            for (var s = 0.0; s <= length; s += LoopStep)
            {
                var progress = s / perimeter;
                var wobble = Math.Sin(progress * Math.PI * 2 * 3 + phase1) * 1.4 + Math.Sin(progress * Math.PI * 2 * 7 + phase2) * 0.5;
                var (point, normal) = At(start + s);
                var offset = point + normal * (wobble + progress * 2) - center;
                points.Add(new Point(
                    center.X + offset.X * Math.Cos(tilt) - offset.Y * Math.Sin(tilt),
                    center.Y + offset.X * Math.Sin(tilt) + offset.Y * Math.Cos(tilt)));
            }
            return points;
        }

        private static List<Point> CreateLeader(Rect target, Point[] points, Random random)
        {
            var path = new List<Point>(points);
            if (path.Count > 2)
                path.RemoveAt(path.Count - 1);
            if (path.Count >= 2)
            {
                var headingRight = path[1].X >= path[0].X;
                var edgeX = headingRight ? target.Right + LoopPadding + 4 : target.Left - LoopPadding - 4;
                path[0] = new Point(edgeX, path[0].Y);
                if (path.Count > 2 && (headingRight ? path[1].X <= edgeX : path[1].X >= edgeX))
                    path.RemoveAt(1);
            }

            var phase = random.NextDouble() * Math.PI * 2;
            var result = new List<Point> { path[0] };
            var travelled = 0.0;
            for (var i = 1; i < path.Count; i++)
            {
                var from = path[i - 1];
                var to = path[i];
                var segment = to - from;
                var length = segment.Length;
                if (length < 0.5)
                    continue;
                var normal = new Vector(-segment.Y / length, segment.X / length);
                var steps = Math.Max(1, (int)(length / LineStep));
                for (var step = 1; step <= steps; step++)
                {
                    var t = (double)step / steps;
                    var wobble = step == steps ? 0 : Math.Sin((travelled + t * length) / 23 + phase) * 1.1;
                    result.Add(from + segment * t + normal * wobble);
                }
                travelled += length;
            }
            return result;
        }

        private static Polyline CreatePen(List<Point> points, Brush ink) => new()
        {
            Points = [.. points],
            Stroke = ink,
            StrokeThickness = PenThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = 0.92,
        };

        private static Polyline CreateArrow(List<Point> line, Brush ink)
        {
            var tip = line[0];
            var next = line.Skip(1).FirstOrDefault(x => (x - tip).Length > 4, tip + new Vector(1, 0));
            var back = next - tip;
            back.Normalize();
            var radians = ArrowAngle * Math.PI / 180;
            Vector Rotate(Vector v, double a) => new(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));
            return CreatePen([tip + Rotate(back, radians) * ArrowLength, tip, tip + Rotate(back, -radians) * ArrowLength], ink);
        }

        private static void DrawOn(Polyline pen, List<Point> points, TimeSpan begin, TimeSpan duration)
        {
            var length = 0.0;
            for (var i = 1; i < points.Count; i++)
                length += (points[i] - points[i - 1]).Length;
            var units = length / PenThickness + 2;
            pen.StrokeDashArray = [units, units];
            pen.StrokeDashOffset = units;
            pen.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(units, 0, duration)
            {
                BeginTime = begin,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
            });
        }

        private static void FadeIn(UIElement element, TimeSpan begin, TimeSpan duration)
        {
            var opacity = element.Opacity;
            element.Opacity = 0;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, opacity, duration) { BeginTime = begin });
        }

        private static void DropIn(FrameworkElement label, TimeSpan begin)
        {
            FadeIn(label, begin, TimeSpan.FromMilliseconds(200));
            if (label.RenderTransform is not TransformGroup { Children: [_, TranslateTransform move] })
                return;
            move.Y = -8;
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-8, 0, TimeSpan.FromMilliseconds(260))
            {
                BeginTime = begin,
                EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut },
            });
        }

        private static TextBlock CreateButton(string copyText)
        {
            var button = new TextBlock
            {
                Text = Texts.Copy,
                Foreground = Frozen(RedInk),
                FontFamily = PenFont,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                TextDecorations = TextDecorations.Underline,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
            };
            button.MouseLeftButtonUp += (_, e) =>
            {
                Clipboard.SetText(copyText);
                button.Text = "✓ " + Texts.Copied;
                e.Handled = true;
            };
            return button;
        }
    }
}
