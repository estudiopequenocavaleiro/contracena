namespace PresentationApp.Models;

public enum SourceType
{
    Window,
    Monitor,
    Region,
    Image
}

public enum PresentationState
{
    Idle = 0,
    Live,
    Frozen,
    Hidden
}

public enum ZoomLevel
{
    Percent100 = 100,
    Percent125 = 125,
    Percent150 = 150,
    Percent200 = 200,
    Percent250 = 250,
    Percent300 = 300
}

public enum AnnotationTool
{
    Pen,
    Line,
    Arrow,
    Circle,
    Rectangle,
    None
}

public enum InkLifetime
{
    Seconds3,
    Seconds5,
    Seconds10,
    Permanent
}

public enum SceneLayout
{
    Single,
    SideBySide,
    PIP,
    Grid2x2,
    Grid3x3
}
