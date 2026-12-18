using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        private sealed class History
        {
            internal float Joined, ClearSince, NextRoll, RainUntil;
            internal float KillUntil { get; set; }
            internal float DeerUntil { get; set; }
            internal long Player;
            internal string Key;
        }

        private readonly Dictionary<Session, History> history = new Dictionary<Session, History>();
        private readonly Dictionary<string, float> cooldowns = new Dictionary<string, float>();
        private readonly System.Random dice;
        internal DalinhaServer(System.Random random = null) { dice = random ?? new System.Random(); }
        private readonly ThorOffering offerings = new ThorOffering();
        private float rainReady, nextScan;
        internal void Shutdown()
        {
            offerings.Dispose();
            Dispose();
        }

        private void ResetEncounters()
        {
            history.Clear();
            cooldowns.Clear();
            offerings.Dispose();
            nextScan = rainReady = 0;
            eventId = "dalinha";
        }

        private bool Eligible(string id, Session s, History h, ZDO z, float now)
        {
            if (!settings.Enabled(id) || (cooldowns.TryGetValue(h.Key + id, out float until) && now < until)) return false;
            switch (id)
            {
                case "dalinha": case "fish": return false;
                case "revenge": return File.Exists(h.Key);
                case "fenrir": return WorldGenerator.instance.GetBiome(z.GetPosition()) == Heightmap.Biome.Mountain;
                case "seal":
                    var biome = WorldGenerator.instance.GetBiome(z.GetPosition());
                    return biome == Heightmap.Biome.Mountain || biome == Heightmap.Biome.AshLands;
                case "watcher":
                    return EnvMan.IsNight() && !sessions.Any(other => other != s && other.Data != null &&
                        Near(other.Data.GetPosition(), z.GetPosition(), 60));
                case "deer": return h.DeerUntil > now;
                case "stranger": return h.KillUntil > now;
                case "inspection":
                    return nearby.Any(item => item.GetLong(ZDOVars.s_creator, 0) != 0 &&
                        Near(item.GetPosition(), z.GetPosition(), 20) &&
                        ZNetScene.instance.GetPrefab(item.GetPrefab())?.GetComponent<Piece>() != null);
                default: return true;
            }
        }

        private void UpdateEncounters(float now)
        {
            if (now < nextScan) return;
            nextScan = now + 1f;
            foreach (var gone in history.Keys.Where(s => !sessions.Contains(s)).ToArray()) history.Remove(gone);
            foreach (var s in sessions)
            {
                var z = s.Data;
                if (z == null || s.Player == 0) { history.Remove(s); continue; }
                if (!history.TryGetValue(s, out var h) || h.Player != s.Player)
                {
                    h = new History { Player = s.Player, Joined = now, ClearSince = now, NextRoll = now + 900,
                        Key = CursePath(s.Host, s.Player) };
                    history[s] = h;
                    ImportMarker(h.Key, s.Peer.m_playerName);
                }
                if (!settings.Auto || Dead(z) || Attached(z) || z.GetPosition().y > 3000 || !AreaClear(z, 30))
                    h.ClearSince = now;
            }
            offerings.Tick(now, settings, (uid, value) =>
            {
                if (!settings.Auto || !settings.Enabled("fish") || now < rainReady ||
                    dice.Next(10000) >= settings.RainChance(value)) return;
                var s = sessions.FirstOrDefault(x => x.Peer.m_uid == uid);
                if (s != null && history.TryGetValue(s, out var h)) h.RainUntil = now + 120;
            });
            if (!settings.Auto || Active(phase) || phase == Recovery) return;
            foreach (var pair in history)
            {
                var s = pair.Key;
                var h = pair.Value;
                if (now - h.ClearSince < 30 || s.Token == null) continue;
                if (now < h.RainUntil && now >= rainReady && settings.Enabled("fish"))
                {
                    if (!Execute("encounter", s.Token, "fish").Ok) continue;
                    rainReady = now + settings.Cooldown * 60;
                    foreach (var item in history.Values) item.RainUntil = 0;
                    return;
                }
                if (now < h.NextRoll || now - h.Joined < 900) continue;
                h.NextRoll = now + 300;
                if (dice.Next(100) >= 8 || (cooldowns.TryGetValue(h.Key, out float until) && now < until)) continue;
                var z = s.Data;
                if (z == null || !AreaClear(z, 30)) continue;
                var choices = EncounterSettings.Ids.Where(id => Eligible(id, s, h, z, now)).ToArray();
                if (choices.Length == 0) continue;
                string pick = choices[dice.Next(choices.Length)];
                if (!Execute("encounter", s.Token, pick).Ok) continue;
                cooldowns[h.Key] = now + 2700;
                cooldowns[h.Key + pick] = now + 86400;
                return;
            }
        }
    }
}
