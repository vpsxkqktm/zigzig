using UnityEditor;
using UnityEngine;

public static class CreateMobilePuzzleConfigAsset
{
    private const string DefaultPath = "Assets/MobilePortraitJigsaw/MobilePuzzleConfig.asset";

    [MenuItem("Mobile Jigsaw/Create Config Asset")]
    public static void CreateAsset()
    {
        var instance = ScriptableObject.CreateInstance<MobilePuzzleConfig>();
        AssetDatabase.CreateAsset(instance, DefaultPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = instance;
        Debug.Log($"Created MobilePuzzleConfig at {DefaultPath}");
    }
}
