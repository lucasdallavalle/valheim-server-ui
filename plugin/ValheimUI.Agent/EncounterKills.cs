using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        [HarmonyPatch(typeof(Game), "UpdateSleeping")]
        private static class SleepCycle
        {
            [HarmonyPrefix]
            private static void Prefix(bool ___m_sleeping, out bool __state) => __state = ___m_sleeping;

            [HarmonyPostfix]
            private static void Postfix(bool ___m_sleeping, bool __state)
            {
                if (__state && !___m_sleeping && ZNet.instance && ZNet.instance.IsServer())
                    AgentPlugin.Instance?.Dalinha.WakeWinners();
            }
        }

        private static readonly int UpgradeSuccess = "fx_UpgradeStation_Success".GetStableHashCode();
        private static readonly int ForgeStation = "UpgradeStation".GetStableHashCode();

        private void ObserveUpgrade(ZDO effect)
        {
            if (!settings.Enabled("fish") || settings.ForgeChance == 0) return;
            var point = effect.GetPosition();
            foreach (var s in sessions)
            {
                if (s.Peer.m_uid != effect.GetOwner() || s.Data == null || !Near(point, s.Data.GetPosition(), 10)) continue;
                ScanNearby(point);
                foreach (var station in nearby)
                {
                    if (station.GetPrefab() != ForgeStation || !Near(point, station.GetPosition(), 10)) continue;
                    QueueUpgrade(s.Peer.m_uid);
                    return;
                }
            }
        }

        // Prefer an unambiguous replicated attacker to guessing from proximity.
        [HarmonyPatch(typeof(ZDOMan), "HandleDestroyedZDO")]
        private static class CreatureDeath
        {
            [HarmonyPrefix]
            private static void Prefix(ZDOMan __instance, ZDOID uid)
            {
                try
                {
                    var server = AgentPlugin.Instance?.Dalinha;
                    if (server?.settings?.Auto != true || !ZNet.instance || !ZNet.instance.IsServer()) return;
                    var z = __instance.GetZDO(uid);
                    if (z == null) return;
                    if (z.GetPrefab() == UpgradeSuccess) { server.ObserveUpgrade(z); return; }
                    if (z.GetInt(ZDOVars.s_attackers) < 1 || z.GetBool(ZDOVars.s_tamed) ||
                        z.GetLong(ZDOVars.s_playerID, 0) != 0 || !Dead(z)) return;
                    var prefab = ZNetScene.instance.GetPrefab(z.GetPrefab());
                    if (!prefab) return;
                    var character = prefab.GetComponent<Character>();
                    if (!character) return;
                    if (character.m_boss)
                    {
                        var winners = new List<long>();
                        foreach (var s in server.sessions)
                            if (z.GetBool(ZDOVars.s_attackers + s.Peer.m_playerName) && s.Player != 0)
                                winners.Add(s.Player);
                        server.QueueVictory(uid, prefab.name, winners);
                    }
                    if (z.GetInt(ZDOVars.s_attackers) != 1) return;
                    Session credited = null;
                    foreach (var s in server.sessions)
                    {
                        if (!z.GetBool(ZDOVars.s_attackers + s.Peer.m_playerName)) continue;
                        if (credited != null) return;
                        credited = s;
                    }
                    if (credited == null || !server.history.TryGetValue(credited, out var h)) return;
                    h.KillUntil = Time.realtimeSinceStartup + 360;
                    if (prefab.name == "Deer" || prefab.name == "Deer_White") h.DeerUntil = h.KillUntil;
                }
                catch (Exception e) { AgentPlugin.Log?.LogWarning("Encontro após abate: " + e.Message); }
            }
        }

    }
}
