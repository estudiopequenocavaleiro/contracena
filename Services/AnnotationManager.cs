using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Models;

namespace PresentationApp.Services;

/// <summary>
/// Gerencia todas as anotações do sistema.
/// </summary>
public class AnnotationManager
{
    private static AnnotationManager? _instance;
    public static AnnotationManager Instance => _instance ??= new AnnotationManager();

    public ObservableCollection<AnnotationBase> Annotations { get; } = new();

    private readonly DispatcherTimer _expirationTimer;
    private AnnotationBase? _currentAnnotation;

    // Eventos para notificar quando anotações mudam
    public event EventHandler? AnnotationsChanged;

    private AnnotationManager()
    {
        // Timer para verificar anotações expiradas
        _expirationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(80)
        };
        _expirationTimer.Tick += (s, e) => RemoveExpired();
        _expirationTimer.Start();

        LoggingService.Log("AnnotationManager initialized");
    }

    /// <summary>
    /// Adiciona uma anotação.
    /// </summary>
    public void AddAnnotation(AnnotationBase annotation)
    {
        Annotations.Add(annotation);
        AnnotationsChanged?.Invoke(this, EventArgs.Empty);
        LoggingService.Log($"Annotation added: {annotation.Type}");
    }

    /// <summary>
    /// Limpa todas as anotações.
    /// </summary>
    public void ClearAll()
    {
        Annotations.Clear();
        AnnotationsChanged?.Invoke(this, EventArgs.Empty);
        LoggingService.Log("All annotations cleared");
    }

    /// <summary>
    /// Remove anotações expiradas.
    /// </summary>
    public void RemoveExpired()
    {
        var expired = Annotations.Where(a => a.IsExpired).ToList();
        var hasFadingAnnotations = Annotations.Any(a => !a.IsExpired && a.ExpiresAt.HasValue && a.Opacity < 1.0);

        foreach (var annotation in expired)
        {
            Annotations.Remove(annotation);
            LoggingService.Log($"Annotation expired and removed: {annotation.Type}");
        }

        if (expired.Count > 0 || hasFadingAnnotations)
        {
            AnnotationsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Começa uma nova anotação.
    /// </summary>
    public AnnotationBase? StartAnnotation(AnnotationType type, Point start, InkLifetime lifetime)
    {
        _currentAnnotation = type switch
        {
            AnnotationType.Pen => new InkStroke(),
            AnnotationType.Arrow or AnnotationType.Circle or AnnotationType.Rectangle
                => new ShapeAnnotation(type == AnnotationType.Arrow ? AnnotationType.Arrow
                    : type == AnnotationType.Circle ? AnnotationType.Circle
                    : AnnotationType.Rectangle),
            _ => null
        };

        if (_currentAnnotation != null)
        {
            _currentAnnotation.Color = AnnotationState.CurrentColor;
            _currentAnnotation.Thickness = AnnotationState.CurrentThickness;
            _currentAnnotation.SetExpiration(lifetime);

            if (_currentAnnotation is ShapeAnnotation shape)
            {
                shape.StartPoint = start;
                shape.EndPoint = start;
            }
            else if (_currentAnnotation is InkStroke stroke)
            {
                stroke.AddPoint(start);
            }
        }

        return _currentAnnotation;
    }

    /// <summary>
    /// Continua a anotação atual (durante arrasto).
    /// </summary>
    public void ContinueAnnotation(Point currentPoint)
    {
        if (_currentAnnotation == null) return;

        if (_currentAnnotation is ShapeAnnotation shape)
        {
            shape.EndPoint = currentPoint;
        }
        else if (_currentAnnotation is InkStroke stroke)
        {
            // Para caneta, adiciona pontos intermediários
            if (stroke.Points.Count > 0)
            {
                var lastPoint = stroke.Points[^1];
                double dx = currentPoint.X - lastPoint.X;
                double dy = currentPoint.Y - lastPoint.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance > 1.5) // Só adiciona se moveu o suficiente (no espaço 1920x1080)
                {
                    const double smoothing = 0.45;
                    var smoothedPoint = new Point(
                        lastPoint.X + dx * smoothing,
                        lastPoint.Y + dy * smoothing);
                    stroke.AddPoint(smoothedPoint);
                }
            }
        }

        // Notifica para redesenhar
        AnnotationsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Termina a anotação atual.
    /// </summary>
    public void EndAnnotation()
    {
        if (_currentAnnotation != null)
        {
            // Só adiciona se tiver pontos suficientes
            if (_currentAnnotation is InkStroke stroke && stroke.Points.Count > 1)
            {
                LoggingService.Log($"[DEBUG] InkStroke finalized with {stroke.Points.Count} points - added to collection");
                AddAnnotation(_currentAnnotation);
            }
            else if (_currentAnnotation is InkStroke stroke2)
            {
                LoggingService.LogWarning($"[DEBUG] InkStroke REJECTED - only {stroke2.Points.Count} points");
            }
            else if (_currentAnnotation is ShapeAnnotation shape)
            {
                // Só adiciona se tiver tamanho mínimo
                if (shape.Bounds.Width > 5 || shape.Bounds.Height > 5)
                {
                    AddAnnotation(_currentAnnotation);
                }
            }

            _currentAnnotation = null;
        }
    }

    /// <summary>
    /// Obtém a anotação em andamento (para preview).
    /// </summary>
    public AnnotationBase? CurrentAnnotation => _currentAnnotation;
}
