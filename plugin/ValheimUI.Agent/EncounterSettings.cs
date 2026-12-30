using System;
using System.IO;
using System.Globalization;

namespace ValheimUI.Agent
{
    internal sealed class EncounterSettings
    {
        // Stable bit positions shared with the admin form. Append only.
        internal static readonly string[] Ids = { "dalinha", "revenge", "fenrir", "trial", "party",
            "watcher", "stranger", "rabbits", "deer", "seal", "chicks", "bear", "inspection", "fish",
            "vaccine", "visions", "medic", "afterlife" };
        internal const string Defaults = "262143,1,5,1,100,60,40,30";
        internal readonly string Csv;
        public readonly int Coal, Gear, FishChance, FishCount, Duration, Cooldown, MaxFish, MaxSeconds, BossChance, ForgeChance;
        internal readonly bool Auto;
        private readonly int mask;

        private EncounterSettings(string csv, int[] n)
        {
            MaxFish = n.Length >= 10 ? n[8] : 200;
            MaxSeconds = n.Length >= 10 ? n[9] : 120;
            BossChance = n.Length == 12 ? n[10] : 100;
            ForgeChance = n.Length == 12 ? n[11] : 50;
            Csv = (n.Length >= 10 ? csv : csv + ",200,120") + (n.Length == 12 ? "" : ",100,50");
            mask = n[0]; Auto = n[1] == 1; Coal = n[2]; Gear = n[3];
            FishChance = n[4]; FishCount = n[5]; Duration = n[6]; Cooldown = n[7];
        }

        public bool Enabled(string id)
        {
            int bit = Array.IndexOf(Ids, id);
            return bit >= 0 && (mask & (1 << bit)) != 0;
        }

        public int RainChance(int points) => (points <= 0 ? 0 : points <= 10 ? 10 : points <= 25 ? 25 :
            points <= 50 ? 50 : points <= 75 ? 70 : points <= 100 ? 85 : points <= 150 ? 95 : 100) * FishChance;

        internal static EncounterSettings Parse(string csv)
        {
            if (csv == null || csv.Length > 48) return null;
            var parts = csv.Split(',');
            int[] min = {0,0,1,0,0,1,15,1,1,15,0,0}, max = {262143,1,10,1,100,80,90,240,200,120,100,100};
            if (parts.Length != 8 && parts.Length != 10 && parts.Length != min.Length) return null;
            var n = new int[parts.Length];
            for (int i = 0; i < n.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])
                    || n[i] < min[i] || n[i] > max[i] || n[i].ToString(CultureInfo.InvariantCulture) != parts[i]) return null;
            return new EncounterSettings(csv, n);
        }

        internal static string FileFor(long world) => Path.Combine(BepInEx.Paths.ConfigPath,
            "valheimui-agent", "encounters-" + world.ToString("x16") + ".csv");

        internal static EncounterSettings Load(long world)
        {
            string file = FileFor(world);
            if (!File.Exists(file)) return Parse(Defaults);
            return Parse(File.ReadAllText(file)) ?? throw new InvalidDataException("Configuração de eventos inválida.");
        }

        internal void Save(long world)
        {
            string file = FileFor(world);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, Csv);
            if (File.Exists(file)) File.Replace(tmp, file, null);
            else File.Move(tmp, file);
        }
    }
}
