using System;
using System.IO;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    // One outstanding trip per world. Persist before the first network call.
    internal sealed class DalinhaReturn
    {
        public string Run, Host;
        public long Player;
        public Vector3 Point;
        public float Yaw;
        public DateTime Created;
        public bool Recent => DateTime.UtcNow >= Created && (DateTime.UtcNow - Created).TotalMinutes < 15;
        private static string PathFor(long world) => Path.Combine(BepInEx.Paths.ConfigPath,
            "valheimui-agent", "dalinha-" + world.ToString("x16") + ".return");

        private void Validate()
        {
            if (!IsId(Run) || string.IsNullOrWhiteSpace(Host) || Host.Length > 256 || Player == 0
                || !(Point.sqrMagnitude <= 15000f * 15000f) || !(Math.Abs(Yaw) <= 360))
                throw new InvalidDataException("Registro de retorno inválido.");
        }

        public void Save(long world)
        {
            Validate();
            string path = PathFor(world);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Run + ".tmp";
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var w = new BinaryWriter(file))
            {
                w.Write(1);
                w.Write(world);
                w.Write(Run);
                w.Write(Host);
                w.Write(Player);
                w.Write(Point.x);
                w.Write(Point.y);
                w.Write(Point.z);
                w.Write(Yaw);
                w.Write(Created.Ticks);
                w.Flush();
                file.Flush(true);
            }
            File.Move(temp, path);
        }

        public static DalinhaReturn Load(long world)
        {
            string path = PathFor(world);
            if (!File.Exists(path)) return null;
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (r.BaseStream.Length > 2048 || r.ReadInt32() != 1 || r.ReadInt64() != world)
                    throw new InvalidDataException("Registro de retorno incompatível.");
                var record = new DalinhaReturn {
                    Run = r.ReadString(), Host = r.ReadString(), Player = r.ReadInt64(),
                    Point = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                    Yaw = r.ReadSingle(), Created = new DateTime(r.ReadInt64(), DateTimeKind.Utc)
                };
                record.Validate();
                return record;
            }
        }

        public void Clear(long world)
        {
            if (Load(world)?.Run == Run) File.Delete(PathFor(world));
        }
    }
}
