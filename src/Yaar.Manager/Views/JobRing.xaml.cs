using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Yaar.Manager.Views;

/// <summary>A ring ("donut") for the progress of running jobs: filled by <see cref="Value"/> (0 to 1), or a spinning
/// quarter arc while <see cref="Spinning"/> (amount not known). Change add-manager-progress-ring, design D3.</summary>
public partial class JobRing : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(JobRing), new PropertyMetadata(0d, (d, _) => ((JobRing)d).Redraw()));

    public static readonly DependencyProperty SpinningProperty = DependencyProperty.Register(
        nameof(Spinning), typeof(bool), typeof(JobRing), new PropertyMetadata(false, (d, _) => ((JobRing)d).Redraw()));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(JobRing), new PropertyMetadata(3d, (d, _) => ((JobRing)d).Redraw()));

    private bool _spinning;

    public JobRing()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool Spinning
    {
        get => (bool)GetValue(SpinningProperty);
        set => SetValue(SpinningProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    private void Redraw()
    {
        var size = Math.Min(ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height);
        if (double.IsNaN(size) || size <= Thickness)
        {
            return;
        }

        Track.StrokeThickness = Thickness;
        Arc.StrokeThickness = Thickness;
        var part = Spinning ? 0.25 : Math.Clamp(Value, 0, 1);
        Arc.Data = Geometry(size, part);
        if (Spinning && !_spinning)
        {
            Spin.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        else if (!Spinning && _spinning)
        {
            Spin.BeginAnimation(RotateTransform.AngleProperty, null);
            Spin.Angle = 0;
        }

        _spinning = Spinning;
    }

    /// <summary>Arc from the top, clockwise, for <paramref name="part"/> of the circle.</summary>
    private Geometry? Geometry(double size, double part)
    {
        var radius = (size - Thickness) / 2;
        var center = new Point(size / 2, size / 2);
        if (part <= 0.001)
        {
            return null;
        }

        if (part >= 0.999)
        {
            return new EllipseGeometry(center, radius, radius);
        }

        var angle = part * 2 * Math.PI;
        var start = new Point(center.X, center.Y - radius);
        var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, part > 0.5, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
