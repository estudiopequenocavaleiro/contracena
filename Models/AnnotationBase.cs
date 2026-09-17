using System.Windows.Media;

namespace PresentationApp.Models;

/// <summary>
/// Tipos de ferramentas de anotação.
/// </summary>
public enum AnnotationType
{
    Pen,
    Arrow,
    Circle,
    Rectangle
}

/// <summary>
/// Tempo de vida da anotação.
/// </summary>
public enum AnnotationLifetime
{
    Fixed,      // Não expira
    Temporary   // Expira após X segundos
}

/// <summary>
/// Classe base para todas as anotações.
/// </summary>
public abstract class AnnotationBase
{
    public Guid Id { get; } = Guid.NewGuid();
    public AnnotationType Type { get; }
    public Color Color { get; set; } = Colors.Red;
    public double Thickness { get; set; } = 3.0;
    public AnnotationLifetime Lifetime { get; set; } = AnnotationLifetime.Fixed;
    public DateTime CreatedAt { get; } = DateTime.Now;
    public DateTime? ExpiresAt { get; set; }

    protected AnnotationBase(AnnotationType type)
    {
        Type = type;
    }

    /// <summary>
    /// Verifica se a anotação expirou.
    /// </summary>
    public bool IsExpired => ExpiresAt.HasValue && DateTime.Now > ExpiresAt.Value;
    public double Opacity
    {
        get
        {
            if (!ExpiresAt.HasValue) return 1.0;

            var remaining = (ExpiresAt.Value - DateTime.Now).TotalSeconds;
            if (remaining <= 0) return 0.0;

            const double fadeDurationSeconds = 1.25;
            return remaining >= fadeDurationSeconds
                ? 1.0
                : Math.Max(0.0, remaining / fadeDurationSeconds);
        }
    }

    /// <summary>
    /// Configura o tempo de expiração baseado na opção selecionada.
    /// </summary>
    public void SetExpiration(InkLifetime lifetime)
    {
        if (lifetime == InkLifetime.Permanent)
        {
            Lifetime = AnnotationLifetime.Fixed;
            ExpiresAt = null;
        }
        else
        {
            Lifetime = AnnotationLifetime.Temporary;
            int seconds = lifetime switch
            {
                InkLifetime.Seconds3 => 3,
                InkLifetime.Seconds5 => 5,
                InkLifetime.Seconds10 => 10,
                _ => 5
            };
            ExpiresAt = DateTime.Now.AddSeconds(seconds);
        }
    }
}
