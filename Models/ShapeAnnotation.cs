using System.Windows;

namespace PresentationApp.Models;

/// <summary>
/// Anotação de forma geométrica (círculo, retângulo).
/// </summary>
public class ShapeAnnotation : AnnotationBase
{
    public Point StartPoint { get; set; }
    public Point EndPoint { get; set; }

    /// <summary>
    /// Retângulo que representa a área da forma.
    /// </summary>
    public Rect Bounds
    {
        get
        {
            double x = System.Math.Min(StartPoint.X, EndPoint.X);
            double y = System.Math.Min(StartPoint.Y, EndPoint.Y);
            double width = System.Math.Abs(EndPoint.X - StartPoint.X);
            double height = System.Math.Abs(EndPoint.Y - StartPoint.Y);
            return new Rect(x, y, width, height);
        }
    }

    /// <summary>
    /// Centro da forma.
    /// </summary>
    public Point Center => new(
        (StartPoint.X + EndPoint.X) / 2,
        (StartPoint.Y + EndPoint.Y) / 2);

    /// <summary>
    /// Raio para círculos (baseado na menor dimensão).
    /// </summary>
    public double Radius => System.Math.Min(
        System.Math.Abs(EndPoint.X - StartPoint.X),
        System.Math.Abs(EndPoint.Y - StartPoint.Y)) / 2;

    public ShapeAnnotation(AnnotationType type) : base(type)
    {
        if (type != AnnotationType.Circle && type != AnnotationType.Rectangle && type != AnnotationType.Arrow)
        {
            throw new System.ArgumentException("ShapeAnnotation só suporta Circle, Rectangle e Arrow");
        }
    }
}
