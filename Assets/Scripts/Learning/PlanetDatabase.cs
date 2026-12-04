using System.Collections.Generic;
using UnityEngine;

// Phase C1 - loads PlanetData assets from Resources/PlanetData, or falls back
// to the built-in real-world defaults below when that folder is empty.
// Order: 0 Sun, 1 Mercury, 2 Venus, 3 Earth, 4 Moon, 5 Mars, 6 Jupiter, 7 Saturn, 8 Uranus, 9 Neptune.
public static class PlanetDatabase
{
    static List<PlanetData> cache;

    public static IReadOnlyList<PlanetData> All
    {
        get { if (cache == null) Load(); return cache; }
    }

    public static void Reset() { cache = null; }

    static void Load()
    {
        var list = new List<PlanetData>(Resources.LoadAll<PlanetData>("PlanetData"));
        if (list.Count == 0) list = PlanetDefaults.Create();
        list.Sort((a, b) => a.order.CompareTo(b.order));
        cache = list;
    }
}

public static class PlanetDefaults
{
    static PlanetData P(int order, string name, string type, Color accent, double diameterKm, float g,
        string day, string year, double au, double earthKm, string earthNote, string moons, string temp, string fact)
    {
        var d = ScriptableObject.CreateInstance<PlanetData>();
        d.name = name;
        d.order = order; d.displayName = name; d.sceneObjectName = name; d.bodyType = type; d.accentColor = accent;
        d.diameterKm = diameterKm; d.surfaceGravity = g; d.dayLength = day; d.yearLength = year;
        d.distanceFromSunAu = au; d.distanceFromEarthKm = earthKm; d.distanceFromEarthNote = earthNote;
        d.moons = moons; d.averageTemperature = temp; d.funFact = fact;
        return d;
    }

    public static List<PlanetData> Create()
    {
        return new List<PlanetData>
        {
            P(0, "Sun", "Star", new Color(1f, 0.78f, 0.25f), 1392700, 274f, "About 25 Earth days", "Orbits the galaxy in about 230 million years", 0, 149597871, "average distance", "0", "5,500 deg C at the surface",
              "The Sun holds about 99.8% of all the mass in the solar system. About 1.3 million Earths would fit inside it."),
            P(1, "Mercury", "Terrestrial planet", new Color(0.7f, 0.66f, 0.62f), 4879, 3.70f, "59 Earth days", "88 Earth days", 0.387, 77300000, "closest approach", "0", "167 deg C average",
              "Mercury has almost no air, so its days reach 430 deg C while its nights drop to -180 deg C."),
            P(2, "Venus", "Terrestrial planet", new Color(0.93f, 0.75f, 0.45f), 12104, 8.87f, "243 Earth days (spins backwards)", "225 Earth days", 0.723, 38200000, "closest approach", "0", "464 deg C average",
              "Venus is the hottest planet. Its thick carbon dioxide air traps heat, and a day there is longer than its year."),
            P(3, "Earth", "Terrestrial planet", new Color(0.3f, 0.6f, 1f), 12742, 9.81f, "24 hours", "365.25 days", 1.0, 0, "this is home", "1", "15 deg C average",
              "Earth is the only place we know with life. About 71% of its surface is covered by liquid water."),
            P(4, "Moon", "Natural satellite", new Color(0.8f, 0.8f, 0.82f), 3475, 1.62f, "27.3 Earth days", "27.3 Earth days around Earth", 1.0, 384400, "average distance", "0", "-20 deg C average",
              "The Moon always shows us the same face because it spins once for each trip around Earth. Gravity there is one sixth of Earth's."),
            P(5, "Mars", "Terrestrial planet", new Color(0.85f, 0.4f, 0.25f), 6779, 3.71f, "24.6 hours", "687 Earth days", 1.524, 54600000, "closest approach", "2", "-65 deg C average",
              "Mars has Olympus Mons, the tallest volcano known in the solar system, about 22 km high."),
            P(6, "Jupiter", "Gas giant", new Color(0.82f, 0.62f, 0.45f), 139820, 24.79f, "9.9 hours", "11.9 Earth years", 5.203, 588000000, "closest approach", "95+", "-110 deg C at the cloud tops",
              "Jupiter is so big that all the other planets would fit inside it. Its Great Red Spot is a storm wider than Earth."),
            P(7, "Saturn", "Gas giant", new Color(0.9f, 0.8f, 0.55f), 116460, 10.44f, "10.7 hours", "29.5 Earth years", 9.537, 1200000000, "closest approach", "145+", "-140 deg C at the cloud tops",
              "Saturn is so light for its size that it would float in a big enough bathtub. Its rings are mostly chunks of ice."),
            P(8, "Uranus", "Ice giant", new Color(0.55f, 0.85f, 0.9f), 50724, 8.69f, "17.2 hours", "84 Earth years", 19.19, 2600000000, "closest approach", "28", "-195 deg C at the cloud tops",
              "Uranus spins tipped on its side, so each pole gets 42 years of sunlight and then 42 years of darkness."),
            P(9, "Neptune", "Ice giant", new Color(0.25f, 0.4f, 0.95f), 49244, 11.15f, "16.1 hours", "165 Earth years", 30.07, 4300000000, "closest approach", "16", "-200 deg C at the cloud tops",
              "Neptune has the fastest winds in the solar system, more than 2,000 km/h. It has only completed one trip around the Sun since its discovery in 1846.")
        };
    }
}
