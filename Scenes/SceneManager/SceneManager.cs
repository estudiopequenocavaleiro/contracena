using System.Collections.ObjectModel;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Scenes;

/// <summary>
/// Manages scenes and the active scene selection.
/// Scenes control what the audience sees.
/// </summary>
public class SceneManager
{
    private static SceneManager? _instance;
    public static SceneManager Instance => _instance ??= new SceneManager();

    private ObservableCollection<Scene> _scenes = new();
    public ObservableCollection<Scene> Scenes => _scenes;

    private Scene? _activeScene;
    public Scene? ActiveScene
    {
        get => _activeScene;
        set
        {
            if (_activeScene != value)
            {
                if (_activeScene != null)
                    _activeScene.IsSelected = false;

                _activeScene = value;

                if (_activeScene != null)
                    _activeScene.IsSelected = true;

                ActiveSceneChanged?.Invoke(this, _activeScene);
            }
        }
    }

    public event EventHandler<Scene?>? ActiveSceneChanged;

    private SceneManager()
    {
        // Create default scene
        var defaultScene = new Scene("Tela Inteira");
        _scenes.Add(defaultScene);
        ActiveScene = defaultScene;
    }

    public Scene CreateScene(string name)
    {
        var scene = new Scene(name);
        _scenes.Add(scene);
        LoggingService.Log($"Scene created: {name}");
        return scene;
    }

    public Scene DuplicateScene(Scene source)
    {
        var clone = source.Clone();
        _scenes.Add(clone);
        LoggingService.Log($"Scene duplicated: {source.Name} -> {clone.Name}");
        return clone;
    }

    public void DeleteScene(Scene scene)
    {
        if (_scenes.Count <= 1)
        {
            LoggingService.LogWarning("Cannot delete the last scene");
            return;
        }

        var index = _scenes.IndexOf(scene);
        _scenes.Remove(scene);

        if (ActiveScene == scene)
        {
            ActiveScene = index > 0 ? _scenes[index - 1] : _scenes.FirstOrDefault();
        }

        LoggingService.Log($"Scene deleted: {scene.Name}");
    }

    public void RenameScene(Scene scene, string newName)
    {
        scene.Name = newName;
        LoggingService.Log($"Scene renamed to: {newName}");
    }

    public void MoveScene(Scene scene, int newIndex)
    {
        if (newIndex < 0 || newIndex >= _scenes.Count) return;

        var currentIndex = _scenes.IndexOf(scene);
        if (currentIndex == newIndex) return;

        _scenes.Move(currentIndex, newIndex);
        LoggingService.Log($"Scene moved: {scene.Name} to index {newIndex}");
    }

    public void SelectSceneByIndex(int index)
    {
        if (index >= 0 && index < _scenes.Count)
        {
            ActiveScene = _scenes[index];
        }
    }

    public void AddSourceToActiveScene(SourceBase source)
    {
        if (ActiveScene != null)
        {
            source.ZIndex = ActiveScene.Sources.Count;
            ActiveScene.Sources.Add(source);
            LoggingService.Log($"Source added to scene {ActiveScene.Name}: {source.Name}");
        }
    }

    public void RemoveSourceFromActiveScene(SourceBase source)
    {
        if (ActiveScene != null)
        {
            ActiveScene.Sources.Remove(source);
            LoggingService.Log($"Source removed from scene {ActiveScene.Name}: {source.Name}");
        }
    }
}
