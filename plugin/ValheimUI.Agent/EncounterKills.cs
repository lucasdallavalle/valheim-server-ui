using System;
using HarmonyLib;
using UnityEngine;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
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
                    if (z == null || z.GetInt(ZDOVars.s_attackers) != 1 || z.GetBool(ZDOVars.s_tamed) ||
                        z.GetLong(ZDOVars.s_playerID, 0) != 0 || !Dead(z)) return;
                    var prefab = ZNetScene.instance.GetPrefab(z.GetPrefab());
                    if (!prefab || !prefab.GetComponent<Character>()) return;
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
