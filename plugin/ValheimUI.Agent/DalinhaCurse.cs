using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        // The network object and peer UID change after reconnects and respawns.
        private string CursePath(string host, long player)
        {
            using (var sha = SHA256.Create())
            {
                string key = world.ToString("x16") + player.ToString("x16") + host;
                string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "");
                return Path.Combine(BepInEx.Paths.ConfigPath, "valheimui-agent", "dalinha-" + hash + ".curse");
            }
        }

        private static void CurseError(Exception e) =>
            AgentPlugin.Log?.LogWarning("Dalinha: falha ao processar maldição. " + e.Message);

        private void MarkCurse()
        {
            // The return checkpoint already created the directory before departure.
            try
            {
                string path = CursePath(origin.Host, origin.Player);
                File.WriteAllText(path, run);
                RecordVerdict(path, name, "cursed");
            }
            catch (Exception e) { CurseError(e); }
        }

        private bool HasCurseForTrip()
        {
            if (origin == null) return false;
            try
            {
                string path = CursePath(origin.Host, origin.Player);
                return File.Exists(path) && File.ReadAllText(path) == origin.Run;
            }
            catch (Exception e) { CurseError(e); return false; }
        }

        internal void OnDeath(long deathWorld, ZDOID character, long player)
        {
            if (world != deathWorld || character == ZDOID.None || player == 0) return;
            try
            {
                var session = sessions.FirstOrDefault(s => s.Character == character && s.Player == player);
                if (session == null) return;
                string path = CursePath(session.Host, player);
                if (!File.Exists(path)) return;
                string pending = Path.ChangeExtension(path, "revenge");
                File.Move(path, pending);
                RecordVerdict(path, session.Peer.m_playerName, "avenged");
                session.RevengePath = pending;
                session.RevengeAt = Time.realtimeSinceStartup + 2.5f;
            }
            catch (Exception e) { CurseError(e); }
        }

        // Let the native death message appear first. A pending notification
        // survives disconnects during that delay and is checked once on login.
        private void CheckRevenge(Session session, float now)
        {
            if (session.RevengeAt == 0 || now < session.RevengeAt) return;
            try
            {
                long player = session.Player;
                if (player == 0) return;
                string path = Path.ChangeExtension(CursePath(session.Host, player), "revenge");
                if (session.RevengeAt < 0)
                {
                    session.RevengePath = path;
                    session.RevengeAt = File.Exists(path) ? now + 2.5f : 0;
                    return;
                }
                session.RevengeAt = 0;
                if (session.RevengePath != path || !File.Exists(path)) return;
                ZRoutedRpc.instance.InvokeRoutedRPC(session.Peer.m_uid, "ShowMessage",
                    (int)MessageHud.MessageType.Center, "Dalinha recebe sua vingança");
                File.Delete(path);
            }
            catch (Exception e) { session.RevengeAt = 0; CurseError(e); }
        }
    }
}
