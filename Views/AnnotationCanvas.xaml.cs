using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using PresentationApp.Helpers;
using PresentationApp.Models;
using PresentationApp.Services;

namespace PresentationApp.Views;

/// <summary>
/// Canvas para desenho de anotações sobre o preview.
/// O XAML usa um Viewbox com Canvas interno fixo de 1920x1080.
/// Isso garante que o sistema de coordenadas das anotações seja SEMPRE 1920x1080,
/// independente do tamanho visual do preview. As coordenadas coincidem 1:1 com o
/// frame de transmissão (também 1920x1080).
/// </summary>
public partial class AnnotationCanvas : UserControl
{
    private bool _isDrawing;
    private AnnotationType _currentTool = AnnotationType.Pen;
    private InkLifetime _currentLifetime = InkLifetime.Permanent;

    public AnnotationCanvas()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Indica se o modo de anotação está ativo.
    /// </summary>
    public static readonly DependencyProperty IsAnnotationEnabledProperty =
        DependencyProperty.Register(nameof(IsAnnotationEnabled), typeof(bool), typeof(AnnotationCanvas),
            new PropertyMetadata(false, OnIsAnnotationEnabledChanged));

    public bool IsAnnotationEnabled
    {
        get => (bool)GetValue(IsAnnotationEnabledProperty);
        set => SetValue(IsAnnotationEnabledProperty, value);
    }

    private static void OnIsAnnotationEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnotationCanvas canvas)
        {
            bool enabled = (bool)e.NewValue;
            canvas.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            // IsHitTestVisible True apenas quando anotacao esta ativa,
            // para nao interceptar cliques em fontes quando desativado
            canvas.IsHitTestVisible = enabled;
        }
    }

    /// <summary>
    /// Ferramenta atual selecionada.
    /// </summary>
    public static readonly DependencyProperty CurrentToolProperty =
        DependencyProperty.Register(nameof(CurrentTool), typeof(AnnotationType), typeof(AnnotationCanvas),
            new PropertyMetadata(AnnotationType.Pen));

    public AnnotationType CurrentTool
    {
        get => (AnnotationType)GetValue(CurrentToolProperty);
        set => SetValue(CurrentToolProperty, value);
    }

    /// <summary>
    /// Tempo de vida atual.
    /// </summary>
    public static readonly DependencyProperty CurrentLifetimeProperty =
        DependencyProperty.Register(nameof(CurrentLifetime), typeof(InkLifetime), typeof(AnnotationCanvas),
            new PropertyMetadata(InkLifetime.Permanent));

    public InkLifetime CurrentLifetime
    {
        get => (InkLifetime)GetValue(CurrentLifetimeProperty);
        set => SetValue(CurrentLifetimeProperty, value);
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!AnnotationState.IsEnabled) return;

        _isDrawing = true;
        _currentTool = AnnotationState.CurrentTool;
        _currentLifetime = AnnotationState.CurrentLifetime;
        // Como o InkCanvas tem Width=1920 Height=1080 dentro do Viewbox,
        // e.GetPosition(InkCanvas) ja retorna coords no espaco 1920x1080
        var position = e.GetPosition(InkCanvas);

        AnnotationManager.Instance.StartAnnotation(_currentTool, position, _currentLifetime);

        InkCanvas.CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!AnnotationState.IsEnabled || !_isDrawing) return;

        var position = e.GetPosition(InkCanvas);
        AnnotationManager.Instance.ContinueAnnotation(position);
        e.Handled = true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing) return;

        var position = e.GetPosition(InkCanvas);
        AnnotationManager.Instance.ContinueAnnotation(position);
        _isDrawing = false;
        AnnotationManager.Instance.EndAnnotation();
        InkCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    /// <summary>
    /// Atualiza o canvas com as anotações atuais.
    /// As coordenadas armazenadas estão no espaço 1920x1080 e o InkCanvas tem
    /// exatamente esse tamanho, então desenhamos diretamente sem conversão.
    /// </summary>
    public void RefreshAnnotations()
    {
        InkCanvas.Children.Clear();

        foreach (var annotation in AnnotationManager.Instance.Annotations)
        {
            DrawAnnotation(annotation);
        }

        var current = AnnotationManager.Instance.CurrentAnnotation;
        if (current != null)
        {
            DrawAnnotation(current);
        }
    }

    private void DrawAnnotation(AnnotationBase annotation)
    {
        if (annotation.Opacity <= 0) return;

        var brush = new SolidColorBrush(annotation.Color);
        brush.Opacity = annotation.Opacity;
        brush.Freeze();

        switch (annotation)
        {
            case InkStroke stroke:
                DrawInkStroke(stroke, brush);
                break;
            case ShapeAnnotation shape:
                DrawShape(shape, brush);
                break;
        }
    }

    private void DrawInkStroke(InkStroke stroke, Brush brush)
    {
        if (stroke.Points.Count < 2) return;

        var path = new System.Windows.Shapes.Path
        {
            Data = CreateSmoothGeometry(stroke.Points),
            Stroke = brush,
            StrokeThickness = stroke.Thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };

        InkCanvas.Children.Add(path);
    }

    private static Geometry CreateSmoothGeometry(IReadOnlyList<Point> points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], false, false);

            if (points.Count == 2)
            {
                context.LineTo(points[1], true, true);
            }
            else
            {
                for (int i = 1; i < points.Count - 1; i++)
                {
                    var mid = new Point(
                        (points[i].X + points[i + 1].X) / 2.0,
                        (points[i].Y + points[i + 1].Y) / 2.0);
                    context.QuadraticBezierTo(points[i], mid, true, true);
                }
                context.LineTo(points[^1], true, true);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawShape(ShapeAnnotation shape, Brush brush)
    {
        var bounds = shape.Bounds;

        switch (shape.Type)
        {
            case AnnotationType.Rectangle:
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Stroke = brush,
                    StrokeThickness = shape.Thickness,
                    Width = bounds.Width,
                    Height = bounds.Height
                };
                Canvas.SetLeft(rect, bounds.X);
                Canvas.SetTop(rect, bounds.Y);
                InkCanvas.Children.Add(rect);
                break;

            case AnnotationType.Circle:
                var ellipse = new System.Windows.Shapes.Ellipse
                {
                    Stroke = brush,
                    StrokeThickness = shape.Thickness,
                    Width = bounds.Width,
                    Height = bounds.Height
                };
                Canvas.SetLeft(ellipse, bounds.X);
                Canvas.SetTop(ellipse, bounds.Y);
                InkCanvas.Children.Add(ellipse);
                break;

            case AnnotationType.Arrow:
                DrawArrow(shape, brush);
                break;
        }
    }

    private void DrawArrow(ShapeAnnotation shape, Brush brush)
    {
        var start = shape.StartPoint;
        var end = shape.EndPoint;
        if (!ArrowGeometryHelper.TryCreate(start, end, shape.Thickness, out var shaftEnd, out var head))
            return;

        var line = new Line
        {
            X1 = start.X,
            Y1 = start.Y,
            X2 = shaftEnd.X,
            Y2 = shaftEnd.Y,
            Stroke = brush,
            StrokeThickness = shape.Thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };

        InkCanvas.Children.Add(line);
        InkCanvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = head,
            Fill = brush
        });
    }
}
