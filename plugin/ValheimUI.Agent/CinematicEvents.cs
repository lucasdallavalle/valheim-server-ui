using System;
using System.IO;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        private bool hasCinematic, healSent;

        // Direct server-to-peer RPC only. A failed visual must not interrupt a return trip.
        private static bool SendCue(Session s, string cue)
        {
            if (s == null || s.Peer.m_uid == 0 || s.Character != s.Peer.m_characterID) return false;
            try
            {
                if (!s.Peer.m_rpc.IsConnected()) return false;
                s.Peer.m_rpc.Invoke("EDS.Scene24", cue);
                return true;
            }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning("EDS " + cue + ": " + e.Message);
                return false;
            }
        }

        private void Cue(string cue)
        {
            hasCinematic |= SendCue(target, cue);
        }

        private void EndCinematic()
        {
            if (hasCinematic) SendCue(target, "stop");
            hasCinematic = false;
        }

        private static bool LocalScene(string id) =>
            id == "visions" || id == "medic" || id == "vaccine";

        private static bool Critical(ZDO z)
        {
            float hp = z.GetFloat(ZDOVars.s_health, 0);
            float max = z.GetFloat(ZDOVars.s_maxHealth, 0);
            return hp > 0 && !float.IsInfinity(max) && hp < max * .1f;
        }

        private static bool InPlains(ZDO z) =>
            WorldGenerator.instance.GetBiome(z.GetPosition()) == Heightmap.Biome.Plains;

        private CommandResult ToggleAfterlife(Session session, float now)
        {
            bool arm = session.AfterlifeUntil <= now;
            session.AfterlifeUntil = arm ? now + 1800 : 0;
            session.Token = Guid.NewGuid().ToString("N");
            return new CommandResult { Ok = true, Message = arm ?
                "Visão agendada para a próxima morte nesta sessão, por até 30 minutos." :
                "Visão da próxima morte cancelada." };
        }

        private void Afterlife(Session session)
        {
            if (session.DeathHandled || settings == null || !settings.Enabled("afterlife")) return;
            session.DeathHandled = true;
            bool armed = session.AfterlifeUntil > Time.realtimeSinceStartup;
            session.AfterlifeUntil = 0;
            if (!armed && (!settings.Auto || dice.Next(100) >= 5)) return;
            // Stop the old scene before starting the overlay. Ensure a subsequent
            // death refresh cannot cancel the overlay on this same character.
            if (target == session) EndCinematic();
            SendCue(session, "afterlife");
        }

        private void AdvanceLocalScene(ZDO z, float now)
        {
            float elapsed = now - since;
            float end = eventId == "vaccine" ? 18 : eventId == "medic" ? 16 : 24;
            if (elapsed >= end)
            {
                BeginReturn(Completed, now, "Encontro concluído.");
                return;
            }
            if (eventId == "visions" || healSent || elapsed < (eventId == "medic" ? 10 : 13)) return;
            healSent = true;
            float max = z.GetFloat(ZDOVars.s_maxHealth, 0);
            float hp = z.GetFloat(ZDOVars.s_health, 0);
            if (!(hp > 0 && max > hp) || float.IsInfinity(max) || target.Data != z ||
                target.Peer.m_uid != z.GetOwner()) return;
            float amount = eventId == "vaccine" ? max-hp : Math.Min(max-hp, max*.5f);
            ZRoutedRpc.instance.InvokeRoutedRPC(target.Peer.m_uid, target.Character, "RPC_Heal", amount, true);
        }

        // Only inspect nearby objects when HP is critical. Observe actual combat
        // first, then require five uninterrupted seconds of safety for the draw.
        private void ObserveEmergency(Session s, History h, ZDO z, float now)
        {
            if (!settings.Auto || !settings.Enabled("medic") || Dead(z) || Attached(z) ||
                z.GetPosition().y > 3000 || !Critical(z) || (Active(phase) && target == s) ||
                (cooldowns.TryGetValue(h.Key+"medic", out float until) && now < until))
            {
                h.MedicUntil = 0;
                return;
            }
            if (!AreaClear(z, 30))
            {
                h.MedicSafe = now;
                if (nearby.Exists(n => Near(z.GetPosition(), n.GetPosition(), 30) && n.GetBool(ZDOVars.s_alert)))
                    h.MedicUntil = now + 60;
                return;
            }
            if (now >= h.MedicUntil || now-h.MedicSafe < 5 || Active(phase) || s.Token == null) return;
            h.MedicUntil = 0;
            if (dice.Next(100) >= 30 || !Execute("encounter", s.Token, "medic").Ok) return;
            cooldowns[h.Key+"medic"] = now + 1800;
        }
    }
}
