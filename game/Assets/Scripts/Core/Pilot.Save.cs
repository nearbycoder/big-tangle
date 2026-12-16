#if UNITY_EDITOR || BT_PILOT
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Saves a game to a folder of its own, loads it again and compares everything that matters.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSave() => All["save"] = p => p.SaveAndLoad();

        IEnumerator SaveAndLoad()
        {
            var folder = Path.Combine(Path.GetTempPath(), "big-tangle-save-test");
            Directory.CreateDirectory(folder);
            foreach (var f in new[] { "save.json", "save.json.old", "save.json.new" })
                File.Delete(Path.Combine(folder, f));
            SaveFile.Folder = folder;
            SaveFile.Disabled = false;
            Check(!SaveFile.Exists, "no save to begin with");
            yield return Fresh();
            var s = Game.I.Save;
            // a busy afternoon
            s.started = true;
            s.money = 1234.5f;
            s.chore = 14;
            s.day = 5;
            Hour(13);
            foreach (var i in new[] { "rake_1", "rake_2", "shears_2", "basket_2", "boots_1", "balloon_1", "pack_1" })
                s.items.Add(i);
            Game.I.Econ.AddStock("pins", 3);
            Game.I.Econ.AddStock("rocket_1", 2);
            s.cats[0] = 3;
            s.cats[4] = 1;
            s.dillos[1] = 2;
            s.basket[0] = 7;
            s.basket[3] = 4;
            s.tension = 41;
            s.perks.Add(new Count { id = "coffee", n = 2 });
            foreach (var p in Town.Places)
                s.unlocked.Add(p.unlock ?? p.id);
            P.Place(new Vector3(0, 0, -11.5f), 0);
            yield return Wait(0.3f);
            int pulled = 0;
            foreach (var st in Ball.I.straps.All)
                if (st.at.z < -0.8f && pulled < 9)
                {
                    Ball.I.Cut(st);
                    if (pulled++ < 6)
                        Ball.I.Pull(st, P.Eye, 0);
                }
            for (float z = -8.6f; z < -3; z += 0.5f)
                Ball.I.Dig(Ball.Centre + new Vector3(0, 0, z), 1.3f, 99, 4, P.Eye);
            Pins.I.Add(Ball.Centre + new Vector3(0, 0.8f, -6), Vector3.back);
            yield return Wait(1.5f);
            var field = new List<float>();
            var on = new List<int>();
            Sample(field, on);
            int loose = 0;
            foreach (var a in Loose.I.All)
                loose += a.n;
            Game.I.Store();
            var json = File.ReadAllText(Path.Combine(folder, "save.json"));
            Log($"save: {json.Length / 1024f:0.0} KB");
            Check(json.Length < 700_000, "the save fits into a browser's storage");
            Check(SaveFile.Exists, "there is a save now");
            var was = JsonUtility.FromJson<SaveData>(json);

            Game.Load(Game.Begin.Continue);
            yield return null;
            yield return null;
            while (!Game.I || !Game.I.Ready)
                yield return null;
            Hook();
            Controls.BotOn = true;
            Controls.Bot = default;
            var now = Game.I.Save;
            var f2 = new List<float>();
            var on2 = new List<int>();
            Sample(f2, on2);
            float worst = 0;
            for (int i = 0; i < field.Count; i++)
                worst = Mathf.Max(worst, Mathf.Abs(field[i] - f2[i]));
            int wrong = 0;
            for (int i = 0; i < on.Count; i++)
                if (on[i] != on2[i])
                    wrong++;
            Log($"largest difference in the field {worst:0.000}, straps that differ {wrong}");
            Check(worst < 0.06f, "every hole is where it was");
            Check(wrong == 0, "every strap is as it was");
            Check(now.money == was.money && now.chore == was.chore && now.day == was.day, "money, chore and day");
            Check(Mathf.Abs(now.clock - was.clock) < 3, "time of day");
            Check(string.Join(",", now.items) == string.Join(",", was.items), "belongings");
            Check(Game.I.Econ.Stock("pins") == 3 && Game.I.Econ.Stock("rocket_1") == 2, "things in the belt");
            Check(now.cats[0] == 3 && now.cats[4] == 1 && now.dillos[1] == 2, "staff");
            Check(was.basket[0] >= 7 && now.basket[0] == was.basket[0] && now.basket[3] == 4, "basket"); // what was pulled to the eyes has come into it
            Check(Ball.I.pins.Count == 1, "the pin is still in");
            Check(Mathf.Abs(now.tension - was.tension) < 4, "tension");
            yield return Wait(1);
            int loose2 = 0;
            foreach (var a in Loose.I.All)
                loose2 += a.n;
            Log($"loose yarn before {loose}, after {loose2}");
            Check(Mathf.Abs(loose - loose2) <= Mathf.Max(4, loose / 10), "loose yarn");
            Check(Vector3.Distance(P.Feet, was.playerAt) < 1.5f, "standing where you stood");
            Ui.Fade(0, 0.1f);
            yield return Wait(0.5f);
            yield return Shot("save_loaded");

            // a torn file falls back to the one before
            Game.I.Store();
            Game.I.Store();
            File.WriteAllText(Path.Combine(folder, "save.json"), json.Substring(0, json.Length / 2));
            var back = SaveFile.Read();
            Check(back != null && back.day == 5, "a torn save falls back to the older one");
            SaveFile.Delete();
            Check(!SaveFile.Exists, "deleted");
            SaveFile.Disabled = true;
            SaveFile.Folder = null;
        }

        static void Sample(List<float> field, List<int> on)
        {
            for (int x = -8; x <= 8; x++)
            for (int y = -8; y <= 8; y++)
            for (int z = -8; z <= 8; z++)
                field.Add(Ball.I.Density(Ball.Centre + new Vector3(x, y, z)));
            foreach (var s in Ball.I.straps.All)
                on.Add(
                    !s.on ? 0
                    : s.cut ? 2
                    : 1
                );
        }
    }
}
#endif
