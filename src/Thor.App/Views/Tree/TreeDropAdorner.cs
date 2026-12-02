using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Thor.App.Views.Tree;

/// <summary>Où le nœud glissé sera déposé.</summary>
public enum DropPlacement
{
    Inside,
    Before,
    After,
    Root,
}

/// <summary>Retour visuel du glisser-déposer : dossier cible encadré ou ligne d'insertion, et étiquette près du curseur.</summary>
public sealed class TreeDropAdorner : Adorner
{
    private Rect? _target;
    private DropPlacement _placement;
    private string _label = "";
    private bool _allowed;
    private Point _cursor;

    public TreeDropAdorner(UIElement tree)
        : base(tree)
    {
        IsHitTestVisible = false;
    }

    public void Update(Rect? target, DropPlacement placement, string label, bool allowed, Point cursor)
    {
        _target = target;
        _placement = placement;
        _label = label;
        _allowed = allowed;
        _cursor = cursor;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var accent = Brush("AccentFillColorDefaultBrush", Brushes.DodgerBlue);
        var pen = new Pen(accent, 2);
        var width = AdornedElement.RenderSize.Width;

        if (_allowed)
        {
            switch (_placement)
            {
                case DropPlacement.Inside when _target is { } rect:
                    var fill = accent.Clone();
                    fill.Opacity = 0.18;
                    dc.DrawRoundedRectangle(fill, pen, new Rect(rect.X, rect.Y, Math.Max(0, width - rect.X - 4), rect.Height), 4, 4);
                    break;
                case DropPlacement.Before or DropPlacement.After when _target is { } rect:
                    var y = _placement == DropPlacement.Before ? rect.Top : rect.Bottom;
                    dc.DrawLine(pen, new Point(rect.X, y), new Point(width - 4, y));
                    dc.DrawEllipse(accent, null, new Point(rect.X, y), 3.5, 3.5);
                    break;
                case DropPlacement.Root:
                    dc.DrawRoundedRectangle(null, new Pen(accent, 2) { DashStyle = DashStyles.Dash },
                        new Rect(new Point(2, 2), new Size(Math.Max(0, width - 4), Math.Max(0, AdornedElement.RenderSize.Height - 4))), 6, 6);
                    break;
            }
        }

        DrawLabel(dc, accent);
    }

    private void DrawLabel(DrawingContext dc, Brush accent)
    {
        if (_label.Length == 0)
        {
            return;
        }

        var text = new FormattedText(_label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 12, Brush("TextFillColorPrimaryBrush", Brushes.Black), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var origin = new Point(_cursor.X + 16, _cursor.Y + 14);
        var box = new Rect(origin.X - 8, origin.Y - 4, text.Width + 16, text.Height + 8);
        var border = _allowed ? accent : Brushes.IndianRed;
        dc.DrawRoundedRectangle(Brush("SolidBackgroundFillColorTertiaryBrush", Brushes.White), new Pen(border, 1.5), box, 4, 4);
        dc.DrawText(text, origin);
    }

    private Brush Brush(string key, Brush fallback) => (TryFindResource(key) as Brush) ?? fallback;
}
