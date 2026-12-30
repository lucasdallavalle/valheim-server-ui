using System;
using System.Collections.Generic;
using System.Linq;

namespace ValheimUI.Agent
{
    internal sealed class FishRain
    {
        internal const string Reward = "valheimui.thor.reward";
        private static readonly Dictionary<string,string[]> Species = new Dictionary<string,string[]>
        {
            ["meadows"] = new[] { "Fish1", "Fish2" },
            ["forest"] = new[] { "Fish5" },
            ["swamp"] = new[] { "Fish6" },
            ["mountain"] = new[] { "Fish4_cave" },
            ["plains"] = new[] { "Fish7" },
            ["mistlands"] = new[] { "Fish9", "Fish12" },
            ["ashlands"] = new[] { "Fish11" },
            ["ocean"] = new[] { "Fish3", "Fish8" },
            ["deepnorth"] = new[] { "Fish10" }
        };
        internal static bool Known(string biome) => Species.ContainsKey(biome);
        internal sealed class Catch
        {
            internal string Prefab;
            internal int Quality;
        }
        private sealed class Share
        {
            internal string Biome;
            internal int Weight, Grade;
        }
        private readonly List<Share> shares = new List<Share>();
        private int weight;
        internal int Points => weight;
        internal static int GearPoints(int units, int grade) =>
            grade >= 4 ? units * 3 : grade == 3 ? units * 2 : grade == 2 ? units * 3 / 2 : units;
        internal bool Victory;
        internal bool Forge;
        internal int Count, Seconds, Intensity;
        internal string Biome = "all";
        internal string Message => Victory ? "Thor oferece um banquete aos guerreiros de Midgard!" :
            Forge ? "Os deuses reconhecem sua devoção." : Intensity == 3 ? "THOR ACEITA SEU GRANDIOSO SACRIFÍCIO!" :
            Biome == "mountain" ? "Thor traz as riquezas dos lagos congelados." :
            Biome == "mistlands" ? "Das profundezas da névoa, Thor envia sua recompensa." :
            Biome == "ashlands" ? "Até os mares de fogo se curvam diante de Thor." :
            "Thor recompensa seu sacrifício.";

        internal void Add(string biome, int units, int grade = 1)
        {
            if (!Known(biome) || units <= 0) throw new ArgumentException("Invalid offering");
            weight = checked(weight + units);
            shares.Add(new Share { Biome = biome, Weight = units, Grade = Math.Max(1,Math.Min(5,grade)) });
        }

        private static readonly int[] Thresholds = {10,25,50,100,200,300,500,1000,int.MaxValue};
        private static readonly int[] Counts = {5,10,20,35,50,75,100,150,200};
        private static readonly int[] Durations = {15,20,30,40,50,60,75,90,120};

        internal FishRain Scale(EncounterSettings settings)
        {
            if (weight == 0) throw new InvalidOperationException("Empty offering");
            int tier = Array.FindIndex(Thresholds, n => weight <= n);
            Count = Math.Min(settings.MaxFish, Counts[tier]);
            Seconds = Math.Min(settings.MaxSeconds, Durations[tier]);
            Intensity = tier == 8 ? 3 : tier >= 5 ? 2 : tier >= 2 ? 1 : 0;
            var groups = shares.GroupBy(s => s.Biome).Select(g => new { Id = g.Key, Sum = g.Sum(x => x.Weight) })
                .OrderByDescending(g => g.Sum).ToArray();
            Biome = groups.Length > 1 && groups[0].Sum == groups[1].Sum ? "all" : groups[0].Id;
            return this;
        }

        internal static FishRain Boss(string boss)
        {
            string biome;
            int count, time;
            switch (boss.ToLowerInvariant())
            {
                case "eikthyr": biome="meadows"; count=30; time=30; break;
                case "gd_king": case "gdking": biome="forest"; count=50; time=40; break;
                case "bonemass": biome="swamp"; count=70; time=50; break;
                case "dragon": case "dragonqueen": biome="mountain"; count=90; time=60; break;
                case "goblinking": biome="plains"; count=110; time=70; break;
                case "seekerqueen": biome="mistlands"; count=150; time=90; break;
                case "fader": biome="ashlands"; count=200; time=120; break;
                default: return null;
            }
            var rain = new FishRain { Biome=biome, Count=count, Seconds=time, Intensity=2, Victory=true };
            rain.Add(biome, 1);
            return rain;
        }

        internal static FishRain Manual(string biome, EncounterSettings settings)
        {
            var rain = new FishRain { Count = settings.FishCount, Seconds = settings.Duration,
                Intensity = 2, Biome = biome };
            if (biome != "all") rain.Add(biome, 1);
            return rain;
        }

        // Festival pool: Tetra, Anglerfish, Pufferfish, Magmafish, Northern Salmon.
        private static readonly string[] Legendary = {"Fish4_cave", "Fish9", "Fish12", "Fish11", "Fish10"};
        internal Catch[] Draw(Random random)
        {
            var result = new Catch[Count];
            if (Forge)
            {
                for (int i = 0; i < Count; i++)
                    result[i] = new Catch { Prefab = Legendary[random.Next(Legendary.Length)], Quality = random.Next(3,6) };
                return result;
            }
            var all = Species.Values.SelectMany(x => x).ToArray();
            // Round cumulative quotas, then shuffle so every wave can mix biomes.
            int filled = 0, cumulative = 0;
            foreach (var s in shares.Count == 0 ? new List<Share>{ new Share { Grade = 1 } } : shares)
            {
                cumulative += s.Weight;
                int end = weight == 0 ? Count : (int)(((long)cumulative * Count + weight / 2) / weight);
                var pool = s.Biome == null ? all : Species[s.Biome];
                while (filled < end)
                {
                    int min = Math.Max(1, s.Grade - 1);
                    int max = Math.Min(5, s.Grade + 1);
                    result[filled++] = new Catch { Prefab = pool[random.Next(pool.Length)], Quality = random.Next(min,max+1) };
                }
            }
            for (int i = Count-1; i > 0; i--)
            {
                int j = random.Next(i+1);
                var temp = result[i]; result[i] = result[j]; result[j] = temp;
            }
            return result;
        }
    }
}
