using UnityEngine;

/// <summary>
/// Story progress that lasts across levels and Continue (stored in PlayerPrefs).
/// Cleared when a new game starts.
/// </summary>
public static class StoryFlags
{
    public const string BrannFreed = "brann_freed";

    static readonly string[] all = { BrannFreed };
    const string Prefix = "story_";

    public static bool Has(string id) => !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static void Set(string id)
    {
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
    }

    public static void ClearAll()
    {
        foreach (var id in all) PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
    }
}
