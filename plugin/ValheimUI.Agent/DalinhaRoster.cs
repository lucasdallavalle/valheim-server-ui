using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        private sealed class Verdict
        {
            internal string Name, Status;
            internal long Updated;
        }

        // Same world/account/character key as the original curse marker.
        // Never send the underlying platform ID or any session token.
        private readonly Dictionary<string, Verdict> roster = new Dictionary<string, Verdict>();
        private string RosterDirectory => Path.Combine(BepInEx.Paths.ConfigPath, "valheimui-agent",
            "dalinha-players-" + world.ToString("x16"));

        private void LoadRoster()
        {
            roster.Clear();
            if (!Directory.Exists(RosterDirectory)) return;
            foreach (var file in Directory.GetFiles(RosterDirectory, "*.verdict"))
            {
                try
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    if (key.Length != 64 || !key.All(Uri.IsHexDigit)) continue;
                    string path = Path.Combine(Path.GetDirectoryName(RosterDirectory), "dalinha-" + key + ".curse");
                    using (var r = new BinaryReader(File.OpenRead(file)))
                    {
                        if (r.BaseStream.Length > 2048 || r.ReadByte() != 1) continue;
                        var row = new Verdict { Name = r.ReadString(), Status = r.ReadString(), Updated = r.ReadInt64() };
                        if (File.Exists(path)) row.Status = "cursed";
                        else if (File.Exists(Path.ChangeExtension(path,"revenge"))) row.Status = "avenged";
                        else if (row.Status == "cursed") row.Status = "unresolved";
                        roster[path] = row;
                    }
                }
                catch (Exception ex) { CurseError(ex); }
            }
        }

        private static string CharacterKey(string path) => Path.GetFileNameWithoutExtension(path).Substring(8);

        private void RecordVerdict(string path, string display, string status)
        {
            var row = new Verdict { Name = DisplayName(display), Status = status,
                Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            roster[path] = row;
            try
            {
                Directory.CreateDirectory(RosterDirectory);
                string file = Path.Combine(RosterDirectory, CharacterKey(path) + ".verdict");
                string tmp = file + ".tmp";
                using (var w = new BinaryWriter(File.Create(tmp)))
                {
                    w.Write((byte)1);
                    w.Write(row.Name);
                    w.Write(row.Status);
                    w.Write(row.Updated);
                }
                if (File.Exists(file)) File.Replace(tmp, file, null);
                else File.Move(tmp, file);
            }
            catch (Exception ex) { CurseError(ex); }
        }

        private void ImportMarker(string path, string display)
        {
            if (roster.ContainsKey(path)) return;
            if (File.Exists(path)) RecordVerdict(path, display, "cursed");
            else if (File.Exists(Path.ChangeExtension(path, "revenge"))) RecordVerdict(path, display, "avenged");
        }

        private void Pardon()
        {
            string path = CursePath(origin.Host, origin.Player);
            File.Delete(path);
            File.Delete(Path.ChangeExtension(path, "revenge"));
            target.RevengeAt = 0;
            target.RevengePath = null;
            RecordVerdict(path, name, "forgiven");
        }

        private void WriteRoster(JsonWriter w)
        {
            var online = new HashSet<string>(history.Values.Select(h => h.Key));
            w.Name("participants").BeginArray();
            foreach (var pair in roster.OrderByDescending(x => x.Value.Updated).ThenBy(x => x.Value.Name))
            {
                var row = pair.Value;
                w.BeginObject();
                w.Prop("id", CharacterKey(pair.Key).Substring(0, 16));
                w.Prop("name", row.Name);
                w.Prop("status", row.Status);
                w.Prop("online", online.Contains(pair.Key));
                w.Prop("updated", row.Updated);
                w.EndObject();
            }
            w.EndArray();
        }
    }
}
