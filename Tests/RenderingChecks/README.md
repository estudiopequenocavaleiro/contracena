# Rendering Checks

Run on Windows with the .NET 8 SDK:

```powershell
dotnet run --project Tests/RenderingChecks/RenderingChecks.csproj
```

This dependency-free executable checks source aspect ratios, bitmap output sizing,
transition endpoints and black margins, delayed capture delivery after a scene
switch, idle preview delivery, color selection indicators, and thickness bindings.
It also renders the control panel at normal and minimum window sizes into
`TestResults/RenderingChecks` for visual inspection.

The default checks do not start an installed copy, capture desktop windows, or
check for updates. To also create temporary test windows and compare native DWM
source dimensions with PrintWindow captures, run:

```powershell
dotnet run --project Tests/RenderingChecks/RenderingChecks.csproj -- --native
```

Native checks cover normal, maximized and borderless windows at all capture
qualities, and verify that capture restores the caller's DPI context.

Use `--auxiliary` to verify owned-popup composition, exclusion of unrelated windows,
stable source dimensions at three capture scales, and removal when the popup closes.
Use `--photoshop` with Photoshop and its brush menu open to save the base and
composed captures for visual comparison. This diagnostic does not move the mouse.
Auxiliary capture is enabled automatically for Photoshop sources. Popups are clipped
to the source window's bounds so opening a menu cannot change source geometry.
Real application output and mixed-DPI monitors still need a manual comparison:

1. Capture a window with visible edges or a numbered grid.
2. Toggle annotation, spotlight at 1x, freeze, and hide, checking that returning
   to live output preserves the framing.
3. Switch scenes with every effect and duration, both with tools on and off.
4. Repeat with a 4:3 source and a second monitor, in windowed and fullscreen output.

Letterboxing for mismatched aspect ratios is intentional. Zoom and slide move
the image during the effect, but the first and last frames must match the scenes.
