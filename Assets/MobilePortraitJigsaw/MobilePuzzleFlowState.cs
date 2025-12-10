using UnityEngine;

public static class MobilePuzzleFlowState
{
    public static bool pendingStart;
    public static int overrideCols;
    public static int overrideRows;
    public static bool overrideRotation;
    public static float overrideTimeLimit = 120f;
    public static int currentLevel = -1;
    public static int lastLevelPlayed = -1;

    const string HighestUnlockedKey = "MPJ_HighestUnlocked";

    public static void SetDifficulty(int cols, int rows, bool allowRotation, float timeLimitSeconds = 120f)
    {
        pendingStart = true;
        overrideCols = cols;
        overrideRows = rows;
        overrideRotation = allowRotation;
        overrideTimeLimit = timeLimitSeconds;
        currentLevel = -1;
    }

    public static void SetLevel(int levelIndex, int cols, int rows, bool allowRotation, float timeLimitSeconds = 120f)
    {
        pendingStart = true;
        overrideCols = cols;
        overrideRows = rows;
        overrideRotation = allowRotation;
        overrideTimeLimit = timeLimitSeconds;
        currentLevel = levelIndex;
        lastLevelPlayed = levelIndex;
    }

    public static int HighestUnlockedLevel
    {
        get
        {
            int v = PlayerPrefs.GetInt(HighestUnlockedKey, 1);
            return Mathf.Max(1, v);
        }
    }

    public static void Clear()
    {
        pendingStart = false;
    }

    public static void MarkLevelCompleted()
    {
        int level = currentLevel > 0 ? currentLevel : lastLevelPlayed;
        if (level <= 0) return;
        int nextUnlock = Mathf.Max(HighestUnlockedLevel, level + 1);
        if (nextUnlock > HighestUnlockedLevel)
        {
            PlayerPrefs.SetInt(HighestUnlockedKey, nextUnlock);
            PlayerPrefs.Save();
        }
    }
}
