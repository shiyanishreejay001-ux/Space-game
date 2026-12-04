using UnityEngine;

// Small additive progress store for the Orbital Star Map. Nothing else in the project reads it.
// Keyed by mission title so it works with the existing OrbitMissionData assets unchanged.
public static class MissionProgressStore
{
    private const string Prefix = "MissionSelect.";

    public static int GetBestStars(OrbitMissionData m)
    {
        return m == null ? 0 : PlayerPrefs.GetInt(Prefix + "stars." + m.title, 0);
    }

    public static bool IsCompleted(OrbitMissionData m)
    {
        return m != null && PlayerPrefs.GetInt(Prefix + "done." + m.title, 0) == 1;
    }

    /// <summary>Call from the mission-complete flow later. Keeps the best star count.</summary>
    public static void SetResult(OrbitMissionData m, int stars)
    {
        if (m == null) return;
        PlayerPrefs.SetInt(Prefix + "done." + m.title, 1);
        if (stars > GetBestStars(m)) PlayerPrefs.SetInt(Prefix + "stars." + m.title, Mathf.Clamp(stars, 0, 3));
        PlayerPrefs.Save();
    }

    public static int GetLastSelectedIndex() { return PlayerPrefs.GetInt(Prefix + "last", 0); }
    public static void SetLastSelectedIndex(int i) { PlayerPrefs.SetInt(Prefix + "last", i); }
}
