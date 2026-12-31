using System;
using System.IO;

namespace Daymark
{
    internal static class StoreTest
    {
        private static void Check(bool ok, string test)
        {
            if (!ok) throw new Exception(test);
            Console.WriteLine("PASS " + test);
        }

        private static void ExpectInvalid(Action action, string test)
        {
            try { action(); }
            catch (InvalidDataException) { Console.WriteLine("PASS " + test); return; }
            throw new Exception(test);
        }

        public static void Main()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Daymark-test-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(dir, "data.json");
            string backup = file + ".bak";
            var store = new Store(dir);
            try
            {
                State data = store.Load();
                Check(data.Items.Count == 0 && !data.Left.HasValue && !Directory.Exists(dir), "empty initial load");
                Directory.CreateDirectory(dir);
                File.WriteAllText(file,@"{""Items"":[{""Id"":""existing"",""Day"":"""",""Start"":"""",""End"":"""",""Text"":""已有的备忘""}],""Pinned"":true}");
                var legacy=store.Load();
                Check(legacy.Pinned && legacy.Items[0].Text=="已有的备忘" && legacy.Focus==null && !legacy.QuotaMinutes.HasValue,
                    "first version data loads without new settings");
                var note = new Entry { Text = "备忘\n咖啡 ☕ 与 \"会议\" 🚀" };
                var plan = new Entry { Text = "准备周报", Day = "2028-02-29", Start = "09:05", End = "10:30", Done = true };
                data.Items.Add(note);
                data.Items.Add(plan);
                data.Pinned = true;
                data.Left = -240.25;
                data.Top = 501.5;
                data.PendingResetUtcTicks = DateTime.UtcNow.AddHours(1).Ticks;
                data.HandledResetUtcTicks = DateTime.UtcNow.AddHours(-4).Ticks;
                store.Save(data);
                var loaded = new Store(dir).Load();
                Check(loaded.PendingResetUtcTicks==data.PendingResetUtcTicks &&
                      loaded.HandledResetUtcTicks==data.HandledResetUtcTicks,"reset schedule survives restart");
                Check(loaded.Pinned && loaded.Left == data.Left && loaded.Top == data.Top && loaded.Items.Count == 2 &&
                      loaded.Items[0].Text == note.Text && loaded.Items[0].Day == "" && loaded.Items[0].Id == note.Id &&
                      loaded.Items[1].Id != note.Id && loaded.Items[1].Day == plan.Day && loaded.Items[1].Start == plan.Start &&
                      loaded.Items[1].End == plan.End && loaded.Items[1].Done, "Unicode / plan / window round trip");

                plan.Start = "25:00";
                ExpectInvalid(delegate { store.Save(data); }, "invalid time refused");
                plan.Start = "09:05";
                data.Items.Add(note);
                ExpectInvalid(delegate { store.Save(data); }, "duplicate ID refused");
                data.Items.RemoveAt(2);

                note.Text = "second";
                store.Save(data);
                note.Text = "third";
                store.Save(data);
                Check(File.Exists(backup) && store.Load().Items[0].Text == "third", "rotation");
                File.WriteAllText(file, "{broken");
                Check(store.Load().Items[0].Text == "second" && File.Exists(backup) &&
                      File.ReadAllText(Directory.GetFiles(dir, "*.corrupt-*")[0]) == "{broken",
                      "damaged original preserved and previous version restored");
                File.Delete(file);
                Check(store.Load().Items[0].Text == "second" && File.Exists(file), "missing primary restored");

                File.WriteAllText(file, "{}");
                File.Delete(backup);
                ExpectInvalid(delegate { store.Load(); }, "malformed state refused");
                ExpectInvalid(delegate { store.Save(data); }, "save cannot replace damaged state");
                File.WriteAllText(backup, "");
                ExpectInvalid(delegate { store.Save(data); }, "both damaged refused");
                Check(File.ReadAllText(file) == "{}" && File.ReadAllText(backup) == "" &&
                      Directory.GetFiles(dir, "*.tmp").Length == 0, "files untouched and no temp residue");
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    foreach (string testFile in Directory.GetFiles(dir)) File.Delete(testFile);
                    Directory.Delete(dir);
                }
            }
        }
    }
}
