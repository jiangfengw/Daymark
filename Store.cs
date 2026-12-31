using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace Daymark
{
    [DataContract]
    internal sealed class Entry
    {
        [DataMember(IsRequired = true)] public string Id { get; set; }
        [DataMember(IsRequired = true)] public string Text { get; set; }
        [DataMember(IsRequired = true)] public string Day { get; set; }
        [DataMember(IsRequired = true)] public string Start { get; set; }
        [DataMember(IsRequired = true)] public string End { get; set; }
        [DataMember] public bool Done { get; set; }

        public Entry()
        {
            Id = Guid.NewGuid().ToString("N");
            Text = Day = Start = End = "";
        }
    }

    [DataContract]
    internal sealed class State
    {
        [DataMember(IsRequired = true)] public List<Entry> Items { get; set; }
        [DataMember] public bool Pinned { get; set; }
        [DataMember] public double? Left { get; set; }
        [DataMember] public double? Top { get; set; }
        [DataMember] public FocusData Focus { get; set; }
        [DataMember] public int? QuotaMinutes { get; set; }
        [DataMember] public long PendingResetUtcTicks { get; set; }
        [DataMember] public long HandledResetUtcTicks { get; set; }
        [DataMember] public int? LowThreshold { get; set; }
        [DataMember] public int Theme { get; set; }
        [DataMember] public bool Dark { get; set; }
        [DataMember] public int? Opacity { get; set; }

        public State()
        {
            Items = new List<Entry>();
        }
    }

    internal sealed class Store
    {
        private readonly string directory, path, backup;

        public Store(string directory)
        {
            this.directory = Path.GetFullPath(directory);
            path = Path.Combine(this.directory, "data.json");
            backup = path + ".bak";
        }

        public State Load()
        {
            State current = null;
            InvalidDataException damage = null;
            try { current = Read(path); }
            catch (InvalidDataException ex) { damage = ex; }
            if (current != null) return current;

            State previous = Read(backup);
            if (previous == null)
            {
                if (damage != null)
                    throw new InvalidDataException("数据损坏且未找到备份，已保留原文件。", damage);
                return new State();
            }

            // Restore without overwriting the good backup or losing the broken file.
            Write(previous, damage == null ? null : path + ".corrupt-" + Guid.NewGuid().ToString("N"));
            return previous;
        }

        public void Save(State data)
        {
            Validate(data);
            // Never rotate a damaged primary over a usable backup.
            Load();
            Write(data, File.Exists(path) ? backup : null);
        }

        private static State Read(string file)
        {
            try
            {
                using (var input = File.OpenRead(file))
                {
                    var data = (State)new DataContractJsonSerializer(typeof(State)).ReadObject(input);
                    Validate(data);
                    return data;
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (Exception ex)
            {
                if (!(ex is SerializationException || ex is XmlException || ex is FormatException ||
                      ex is InvalidDataException || ex is OverflowException)) throw;
                throw new InvalidDataException("无法解析数据文件 " + file, ex);
            }
        }

        private void Write(State data, string archive)
        {
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(State)).WriteObject(output, data);
                    output.Flush(true);
                }
                if (archive == null) File.Move(temp, path);
                else File.Replace(temp, path, archive);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static void Validate(State data)
        {
            if (data == null || data.Items == null || !Finite(data.Left) || !Finite(data.Top))
                throw new InvalidDataException("数据格式无效。");
            var ids = new HashSet<string>();
            foreach (var item in data.Items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id) ||
                    item.Text == null || !Matches(item.Day, "yyyy-MM-dd") ||
                    !Matches(item.Start, "HH:mm") || !Matches(item.End, "HH:mm"))
                    throw new InvalidDataException("计划或备忘格式无效。");
            }
        }

        private static bool Finite(double? value)
        {
            return !value.HasValue || !(double.IsNaN(value.Value) || double.IsInfinity(value.Value));
        }

        private static bool Matches(string value, string format)
        {
            DateTime parsed;
            return value == "" || DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out parsed);
        }
    }
}
