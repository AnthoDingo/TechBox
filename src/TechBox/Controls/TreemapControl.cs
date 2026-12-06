using System.IO;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TechBox.Models.Folders;

namespace TechBox.Controls
{
    /// <summary>
    /// WinDirStat-like squarified treemap drawn directly in OnRender (no element per file).
    /// Left click zooms into a folder, right click zooms out.
    /// </summary>
    public class TreemapControl : FrameworkElement
    {
        private const double MinSize = 2.0;

        public static readonly DependencyProperty RootProperty = DependencyProperty.Register(
            nameof(Root), typeof(SizeNode), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnRootChanged));

        private readonly List<KeyValuePair<Rect, SizeNode>> _hitRects = new List<KeyValuePair<Rect, SizeNode>>();
        private readonly Dictionary<string, Brush> _brushes = new Dictionary<string, Brush>(StringComparer.OrdinalIgnoreCase);
        private readonly Brush _mergedBrush = Freeze(new SolidColorBrush(Color.FromRgb(110, 110, 110)));
        private readonly Pen _pen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 0.5));
        private readonly ToolTip _toolTip = new ToolTip();
        private SizeNode? _displayed;

        public TreemapControl()
        {
            ToolTip = _toolTip;
            ClipToBounds = true;
            // OnRender is called again on resize because the layout changes.
            SizeChanged += (s, e) => InvalidateVisual();
        }

        public SizeNode? Root
        {
            get => (SizeNode?)GetValue(RootProperty);
            set => SetValue(RootProperty, value);
        }

        private static void OnRootChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((TreemapControl)d)._displayed = e.NewValue as SizeNode;
        }

        protected override void OnRender(DrawingContext dc)
        {
            _hitRects.Clear();
            Rect bounds = new Rect(0, 0, ActualWidth, ActualHeight);
            dc.DrawRectangle(Brushes.Transparent, null, bounds);
            if (_displayed == null || _displayed.Size <= 0 || bounds.Width < MinSize || bounds.Height < MinSize)
                return;
            DrawNode(dc, _displayed, bounds);
        }

        private void DrawNode(DrawingContext dc, SizeNode node, Rect rect)
        {
            _hitRects.Add(new KeyValuePair<Rect, SizeNode>(rect, node));

            if (!node.IsDirectory)
            {
                dc.DrawRectangle(GetBrush(node.Name), _pen, rect);
                return;
            }

            // Too small to subdivide (or empty folder): draw as one merged block.
            if (rect.Width < MinSize * 2 || rect.Height < MinSize * 2 || node.Children.Count == 0 || node.Size <= 0)
            {
                dc.DrawRectangle(_mergedBrush, null, rect);
                return;
            }

            Squarify(dc, node.Children, rect, rect.Width * rect.Height / node.Size);
        }

        // Children are sorted by size descending (done at scan time).
        private void Squarify(DrawingContext dc, List<SizeNode> items, Rect rect, double scale)
        {
            int i = 0;
            while (i < items.Count && items[i].Size > 0)
            {
                if (rect.Width < MinSize || rect.Height < MinSize)
                {
                    // Remaining items would be sub-pixel: merge them.
                    dc.DrawRectangle(_mergedBrush, null, rect);
                    return;
                }

                double side = Math.Min(rect.Width, rect.Height);
                int end = i;
                double rowArea = 0;
                double worst = double.MaxValue;
                while (end < items.Count && items[end].Size > 0)
                {
                    double area = items[end].Size * scale;
                    double newRowArea = rowArea + area;
                    // Row is sorted desc: max = first item, min = new item.
                    double maxArea = items[i].Size * scale;
                    double newWorst = Math.Max(side * side * maxArea / (newRowArea * newRowArea), newRowArea * newRowArea / (side * side * area));
                    if (newWorst > worst)
                        break;
                    worst = newWorst;
                    rowArea = newRowArea;
                    end++;
                }

                bool vertical = rect.Width >= rect.Height; // lay the row as a column on the left
                double thickness = vertical ? rowArea / rect.Height : rowArea / rect.Width;
                double offset = 0;
                for (int k = i; k < end; k++)
                {
                    double length = items[k].Size * scale / thickness;
                    Rect child = vertical
                        ? new Rect(rect.X, rect.Y + offset, thickness, length)
                        : new Rect(rect.X + offset, rect.Y, length, thickness);
                    offset += length;
                    if (child.Width >= 1 && child.Height >= 1)
                        DrawNode(dc, items[k], child);
                }

                rect = vertical
                    ? new Rect(rect.X + thickness, rect.Y, Math.Max(0, rect.Width - thickness), rect.Height)
                    : new Rect(rect.X, rect.Y + thickness, rect.Width, Math.Max(0, rect.Height - thickness));
                i = end;
            }
        }

        private Brush GetBrush(string fileName)
        {
            string ext = Path.GetExtension(fileName);
            if (_brushes.TryGetValue(ext, out Brush? brush))
                return brush;

            int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(ext);
            double hue = (hash & 0x7FFFFFFF) % 360;
            Color c = FromHsv(hue, 0.55, 0.85);
            Color dark = FromHsv(hue, 0.65, 0.55);
            // Radial gradient gives a cheap "cushion" look.
            brush = Freeze(new RadialGradientBrush(c, dark) { GradientOrigin = new Point(0.35, 0.35) });
            _brushes[ext] = brush;
            return brush;
        }

        private static Color FromHsv(double h, double s, double v)
        {
            double c = v * s;
            double x = c * (1 - Math.Abs(h / 60 % 2 - 1));
            double m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
        }

        private static T Freeze<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        // Deepest node under the point (children are added after their parent).
        private SizeNode? HitTest(Point p)
        {
            for (int i = _hitRects.Count - 1; i >= 0; i--)
            {
                if (_hitRects[i].Key.Contains(p))
                    return _hitRects[i].Value;
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SizeNode? node = HitTest(e.GetPosition(this));
            _toolTip.Content = node == null ? null : $"{node.FullPath}\n{node.SizeText}";
            _toolTip.IsOpen = node != null;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _toolTip.IsOpen = false;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            SizeNode? node = HitTest(e.GetPosition(this));
            // Climb to the direct child of the displayed folder.
            while (node != null && node.Parent != _displayed)
                node = node.Parent;
            if (node != null && node.IsDirectory)
            {
                _displayed = node;
                InvalidateVisual();
            }
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonUp(e);
            if (_displayed?.Parent != null)
            {
                _displayed = _displayed.Parent;
                InvalidateVisual();
            }
        }
    }
}
