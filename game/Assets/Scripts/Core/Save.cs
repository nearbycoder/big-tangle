using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BigTangle
{
    [Serializable]
    public class Count
    {
        public string id;
        public int n;
    }

    [Serializable]
    public class Stats
    {
        public float seconds,
            earned,
            spent,
            bestDay,
            bestSale;
        public int straps,
            balls,
            swings,
            bestRun,
            baskets,
            snapbacks,
            moths,
            tins,
            pets,
            curiosSold,
            rockets,
            haggles,
            catBalls,
            dilloTrips;
    }

    /// <summary>The whole game in one object. Everything in here is plain data.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string stamp;
        public float money,
            earnedToday,
            clock; // clock: seconds since 7 AM, see Day
        public int day = 1,
            chore;
        public float choreProgress;
        public bool choreOpen;
        public bool workedToday,
            started,
            slackOpen,
            sawPearl,
            pearlFree,
            finished;
        public string ending = "";
        public List<string> items = new(),
            unlocked = new(),
            museum = new(),
            cards = new(),
            ribbons = new(),
            barked = new(),
            perkOffer = new(),
            knownMats = new();
        public List<Count> stock = new(),
            perks = new();
        public int[] basket = new int[10],
            loose = new int[10]; // loose: yarn lying in the yard
        public int[] cats = new int[6],
            dillos = new int[4]; // 0 = not hired
        public string pocket = ""; // a lost thing in the fanny pack
        public List<string> lying = new(); // lost things that were out of the ball, in somebody's arms or in the sand
        public float tension;
        public string ball = "",
            straps = ""; // see BallField.Pack, Straps.Pack
        public List<int> tinsGone = new(),
            curiosGone = new();
        public List<Vector3> pins = new(),
            pinNormals = new();
        public List<int> movedId = new();
        public List<Vector3> movedAt = new(); // things that wound themselves back in somewhere else (tins: 1000 + id)
        public int bands;
        public float bandPart; // silk bands unwound, and how much of the next one
        public Vector3 playerAt;
        public float playerYaw;
        public int seed = 1911,
            loops; // loops: how often the ball has been wound up again
        public Stats stats = new();
        public List<int> todayMat = new();
        public List<float> todayPay = new(); // pay slip
        public float todayChores,
            todayCurios;
        public int haggleDay;
        public List<string> haggled = new(),
            deals = new(); // ids tried today, and won today ("id" or "id*" for a perfect one)
        public int[] soldMat = new int[10]; // balls sold of each material, ever
    }

    [Serializable]
    public class Prefs
    {
        public float master = 0.9f,
            music = 0.65f,
            sfx = 0.9f,
            look = 1f,
            fov = 67f;
        public bool invertY,
            shake = true,
            bigText;
        public int quality = -1;
        public bool touchTip;
    }

    public static class SaveFile
    {
        const string Key = "bigtangle.save",
            PrefKey = "bigtangle.prefs";
        public static string Folder; // another place for the save, for tests

        static string PathOf(string name) => System.IO.Path.Combine(Folder ?? Application.persistentDataPath, name + ".json");

        static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;
        public static bool Disabled; // the test pilot does not touch the player's save

        public static bool Exists => !Disabled && (Web ? PlayerPrefs.HasKey(Key) : File.Exists(PathOf("save")) || File.Exists(PathOf("save") + ".old"));

        public static void Write(SaveData d)
        {
            if (Disabled)
                return;
            d.stamp = DateTime.UtcNow.ToString("o");
            var json = JsonUtility.ToJson(d);
            try
            {
                if (Web)
                {
                    PlayerPrefs.SetString(Key, json);
                    PlayerPrefs.Save();
                    return;
                }
                var p = PathOf("save");
                File.WriteAllText(p + ".new", json);
                if (File.Exists(p))
                {
                    File.Delete(p + ".old");
                    File.Move(p, p + ".old");
                }
                File.Move(p + ".new", p);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not save: " + e.Message);
            }
        }

        public static SaveData Read()
        {
            if (Disabled)
                return null;
            foreach (var from in Web ? new[] { "" } : new[] { PathOf("save"), PathOf("save") + ".old" })
                try
                {
                    var json =
                        Web ? PlayerPrefs.GetString(Key, "")
                        : File.Exists(from) ? File.ReadAllText(from)
                        : "";
                    if (json.Length < 10)
                        continue;
                    var d = JsonUtility.FromJson<SaveData>(json);
                    if (d != null && d.version >= 1)
                        return Mend(d);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Could not read the save: " + e.Message);
                }
            return null;
        }

        static SaveData Mend(SaveData d)
        {
            Array.Resize(ref d.basket, 10);
            Array.Resize(ref d.loose, 10);
            Array.Resize(ref d.cats, 6);
            Array.Resize(ref d.dillos, 4);
            Array.Resize(ref d.soldMat, 10);
            d.chore = Mathf.Clamp(d.chore, 0, Content.Chores.Length);
            if (!(d.money >= 0) || float.IsInfinity(d.money))
                d.money = 0;
            return d;
        }

        public static void Delete()
        {
            if (Disabled)
                return;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            foreach (var s in new[] { "", ".old", ".new" })
                try
                {
                    if (!Web)
                        File.Delete(PathOf("save") + s);
                }
                catch (Exception) { }
        }

        public static Prefs ReadPrefs()
        {
            try
            {
                return JsonUtility.FromJson<Prefs>(PlayerPrefs.GetString(PrefKey, "{}")) ?? new Prefs();
            }
            catch (Exception)
            {
                return new Prefs();
            }
        }

        public static void WritePrefs(Prefs p)
        {
            if (Disabled)
                return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(p));
            PlayerPrefs.Save();
        }
    }
}
