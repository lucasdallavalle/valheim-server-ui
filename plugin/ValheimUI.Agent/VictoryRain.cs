using System;
using System.Collections.Generic;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        private sealed class Winner
        {
            internal bool Awake, Tracking;
            internal Vector3 Start;
            internal float Moved = -1;
        }

        private sealed class Feast
        {
            internal FishRain Rain;
            internal float Until;
            internal readonly Dictionary<long, Winner> Players = new Dictionary<long, Winner>();
        }

        private readonly List<Feast> feasts = new List<Feast>();
        private readonly HashSet<ZDOID> victories = new HashSet<ZDOID>();

        internal void QueueVictory(ZDOID id, string boss, List<long> players)
        {
            if (players.Count == 0 || !settings.Auto || !settings.Enabled("fish") ||
                settings.BossChance == 0 || feasts.Count >= 16 || !victories.Add(id)) return;
            var plan = FishRain.Boss(boss);
            if (plan == null || dice.Next(100) >= settings.BossChance) return;
            var feast = new Feast { Rain = plan, Until = Time.realtimeSinceStartup + 21600 };
            foreach (long player in players) if (player != 0) feast.Players[player] = new Winner();
            feasts.Add(feast);
        }

        internal void WakeWinners()
        {
            foreach (var feast in feasts)
                foreach (var s in sessions)
                    if (feast.Players.TryGetValue(s.Player, out var w) && s.Data.GetBool(ZDOVars.s_inBed))
                    {
                        w.Awake = true;
                        w.Tracking = false;
                        w.Moved = -1;
                    }
        }

        private bool StartFeast(float now)
        {
            if (!settings.Auto || !settings.Enabled("fish") || settings.BossChance == 0) feasts.Clear();
            if (feasts.RemoveAll(f => now >= f.Until) > 0) RainLog("Chuva de vitória expirou sem despertar e movimento em segurança.");
            for (int i = 0; i < feasts.Count; i++)
            {
                var feast = feasts[i];
                foreach (var s in sessions)
                {
                    if (!feast.Players.TryGetValue(s.Player, out var w) || !w.Awake) continue;
                    var z = s.Data;
                    if (z == null || Dead(z) || Attached(z) || z.GetPosition().y > 3000)
                    {
                        w.Tracking = false;
                        w.Moved = -1;
                        continue;
                    }
                    var pos = z.GetPosition();
                    if (!w.Tracking) { w.Start = pos; w.Tracking = true; continue; }
                    if (w.Moved < 0)
                    {
                        var delta = pos - w.Start;
                        if (delta.x*delta.x + delta.z*delta.z < .25f) continue;
                        w.Moved = now;
                    }
                    if (!AreaClear(z, 30)) { w.Moved = now; continue; }
                    if (now - w.Moved < 5 || Active(phase) || s.Token == null) continue;
                    if (!Execute("encounter", s.Token, "fish").Ok) continue;
                    rain = feast.Rain;
                    RainLog("Chuva de vitória aceita.");
                    feasts.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }
    }
}
