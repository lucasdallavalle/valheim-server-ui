using System;
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Bootstrap;

namespace ValheimUI.Agent
{
    // Stopwatch ticks measure elapsed time on the Unity thread, not CPU time.
    // Each window ends at the start of Update; its last work belongs to the
    // preceding frame. The HTTP worker only sees completed, immutable JSON.
    internal sealed class AgentPerformance
    {
        private readonly List<ZDO> nearby = new List<ZDO>();
        private readonly Dictionary<ZDOID, int> counts = new Dictionary<ZDOID, int>();
        private long start = -1, last, nextScan, peak;
        private int frames, hitches, cursor;
        private string plugins;
        internal string Json { get; private set; }
        internal long AgentTicks, MapTicks, EventTicks;

        private static double Ms(long ticks) => 1000.0 * ticks / Stopwatch.Frequency;

        internal void Frame(long tick)
        {
            if (start < 0)
            {
                start = last = tick;
                AgentTicks = MapTicks = EventTicks = 0;
            }
            else
            {
                long gap = tick - last;
                last = tick;
                frames++;
                if (gap > peak) peak = gap;
                if (gap * 10 >= Stopwatch.Frequency) hitches++;
            }
            if (tick - start >= 5 * Stopwatch.Frequency)
            {
                try { Json = Report(tick - start); }
                finally
                {
                    start = tick;
                    peak = AgentTicks = MapTicks = EventTicks = 0;
                    frames = hitches = 0;
                    counts.Clear();
                }
            }
            if (tick < nextScan) return;
            nextScan = tick + Stopwatch.Frequency / 4;
            var peers = ZNet.instance?.GetPeers();
            if (peers == null || peers.Count == 0 || ZDOMan.instance == null || ZoneSystem.instance == null) return;
            // One localized query at most per tick, once per character per window.
            for (int i = 0; i < peers.Count; i++)
            {
                if (cursor >= peers.Count) cursor = 0;
                var peer = peers[cursor++];
                if (peer == null || !peer.IsReady() || peer.m_characterID == ZDOID.None || counts.ContainsKey(peer.m_characterID)) continue;
                var player = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (player == null) continue;
                var pos = player.GetPosition();
                int count = 0;
                try
                {
                    ZDOMan.instance.FindSectorObjects(ZoneSystem.GetZone(pos), new SimulationDistance(1, 0, true), nearby, null);
                    foreach (var z in nearby)
                        if (z != null && (z.GetPosition() - pos).sqrMagnitude <= 900f) count++;
                    counts[peer.m_characterID] = count;
                }
                finally { nearby.Clear(); }
                break;
            }
        }

        private string Report(long elapsed)
        {
            if (ZNet.instance == null || ZDOMan.instance == null) return null;
            var w = new JsonWriter().BeginObject();
            w.Prop("sampled_at", DateTime.UtcNow.ToString("o"));
            w.Prop("window_s", Ms(elapsed) / 1000);
            w.Prop("frame_ms", Math.Round(Ms(elapsed) / frames, 3));
            w.Prop("peak_ms", Math.Round(Ms(peak), 3));
            w.Prop("hitches", hitches);
            w.Prop("agent_ms", Math.Round(Ms(AgentTicks), 3));
            w.Prop("events_ms", Math.Round(Ms(EventTicks), 3));
            w.Prop("map_ms", Math.Round(Ms(MapTicks), 3));
            w.Prop("objects", ZDOMan.instance.NrOfObjects());
            w.Name("players").BeginArray();
            foreach (var peer in ZNet.instance.GetPeers())
            {
                if (peer == null || !peer.IsReady()) continue;
                w.BeginObject().Prop("name", peer.m_playerName ?? "");
                if (counts.TryGetValue(peer.m_characterID, out int n)) w.Prop("nearby", n);
                try
                {
                    if (peer.m_socket != null)
                    {
                        peer.m_socket.GetConnectionQuality(out _, out _, out int ping, out float sent, out float received);
                        if (ping > 0) w.Prop("latency_ms", ping);
                        if (ping > 0 || sent > 0 || received > 0)
                        {
                            if (sent >= 0 && !float.IsInfinity(sent)) w.Prop("send_bps", Math.Round(sent));
                            if (received >= 0 && !float.IsInfinity(received)) w.Prop("recv_bps", Math.Round(received));
                        }
                    }
                }
                catch (Exception) { /* Some transports do not have network stats. */ }
                w.EndObject();
            }
            w.EndArray();
            w.Name("mods").Raw(plugins ?? (plugins = LoadedPlugins()));
            return w.EndObject().ToString();
        }

        private static string LoadedPlugins()
        {
            var names = new List<string>();
            foreach (var plugin in Chainloader.PluginInfos.Values)
                if (plugin.Metadata != null && plugin.Instance != null)
                    names.Add(plugin.Metadata.Name + " " + plugin.Metadata.Version);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            var w = new JsonWriter().BeginArray();
            foreach (var name in names) w.Value(name);
            return w.EndArray().ToString();
        }
    }
}
