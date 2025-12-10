using System.IO;
using System.Linq;
using UnityEditor;

[InitializeOnLoad]
public static class BuildSettingsAutoAdd
{
    // Add required scenes if they exist but are missing from Build Settings.
    static readonly string[] RequiredScenePaths =
    {
        "Assets/Scenes/StartScene.unity",
        "Assets/Scenes/DifficultyScene.unity",
        "Assets/MobilePortraitJigsaw/MobilePortraitScene.unity",
    };

    static BuildSettingsAutoAdd()
    {
        EnsureScenesPresent();
    }

    static void EnsureScenesPresent()
    {
        var existing = EditorBuildSettings.scenes.ToList();
        bool changed = false;

        foreach (var path in RequiredScenePaths)
        {
            if (!File.Exists(path))
                continue;

            if (existing.Any(s => s.path == path))
                continue;

            existing.Add(new EditorBuildSettingsScene(path, true));
            changed = true;
        }

        if (changed)
        {
            EditorBuildSettings.scenes = existing.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
