using System.Windows;

namespace PresentationApp.Models;

/// <summary>
/// Traço de caneta para desenho livre.
/// Usa List&lt;Point&gt; em vez de PointCollection para ser thread-safe.
/// PointCollection eh um objeto WPF que so pode ser acessado no UI thread.
/// </summary>
public class InkStroke : AnnotationBase
{
    public List<Point> Points { get; } = new();

    public InkStroke() : base(AnnotationType.Pen)
    {
    }

    public void AddPoint(Point point)
    {
        Points.Add(point);
    }
}
