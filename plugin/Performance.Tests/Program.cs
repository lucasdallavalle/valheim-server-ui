using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using ValheimUI.Agent;

int checks = 0;
void Check(bool assertion, string message)
{
    if (!assertion) throw new Exception(message);
    checks++;
}
long Ticks(int milliseconds) => (long)Math.Round(Stopwatch.Frequency * (milliseconds / 1000d));
var meter = new AgentPerformance { AgentTicks = Ticks(999) };
var clock = Ticks(1000);
var peers = ZNet.instance.Peers;
peers.Add(new(1, "A", true));
peers.Add(new(2, "B", false));
peers.Add(new(3, "gone", true));
var world = ZDOMan.instance;
world.Objects.AddRange(new[] { new ZDO(0), new ZDO(30), new ZDO(31), null });
meter.Frame(clock);
Check(world.Scans == 1, "staggered first query");
for (int n = 1; n <= 48; n++)
{
    clock += Ticks(50);
    meter.Frame(clock);
}
Check(world.Scans == 3, "once per player in each window");
Check(meter.Json == null, "no partial sample");
peers.RemoveAt(2);
meter.AgentTicks += Ticks(42);
meter.EventTicks += Ticks(2);
meter.MapTicks += Ticks(7);
clock += Ticks(100);
meter.Frame(clock);
clock += Ticks(2500);
meter.Frame(clock);
using var first = JsonDocument.Parse(meter.Json);
var row = first.RootElement;
Check(row.GetProperty("peak_ms").GetDouble() == 2500, "peak");
Check(row.GetProperty("frame_ms").GetDouble() == 100, "mean");
Check(row.GetProperty("hitches").GetInt32() == 2, "inclusive 100ms threshold");
Check(row.GetProperty("window_s").GetDouble() == 5, "window seconds");
Check(row.GetProperty("agent_ms").GetDouble() == 42, "discarded startup cost");
Check(row.GetProperty("map_ms").GetDouble() == 7 && row.GetProperty("events_ms").GetDouble() == 2,"timing attribution");
Check(row.GetProperty("objects").GetInt32() == 500000,"global count");
Check(row.GetProperty("mods")[0].GetString() == "Example 1.0", "loaded mod");
var players = row.GetProperty("players");
Check(players.GetArrayLength() == 2, "disconnected player omitted");
Check(players[0].GetProperty("nearby").GetInt32() == 2, "30m inclusive");
Check(players[0].GetProperty("latency_ms").GetInt32() == 39, "ping");
Check(players[0].GetProperty("send_bps").GetInt32() == 112 && players[0].GetProperty("recv_bps").GetInt32() == 34,"bytes per second");
Check(!players[1].TryGetProperty("latency_ms", out _), "unsupported socket");
peers.Clear();
for (int n = 1; n <= 100; n++)
{
    clock += Ticks(50);
    meter.Frame(clock);
}
using var second = JsonDocument.Parse(meter.Json);
row = second.RootElement;
Check(row.GetProperty("hitches").GetInt32() == 0 && row.GetProperty("agent_ms").GetDouble() == 0, "new window");
Check(row.GetProperty("players").GetArrayLength()==0 && world.Scans==4, "idle server skips nearby queries");
Console.WriteLine($"{checks} performance checks passed");

// Simulated Unity/game boundaries. The production sampler and writer are linked unchanged.
internal record struct ZDOID(int Id) { public static ZDOID None => default; }
internal class ZNet
{
    public static ZNet instance = new();
    public List<Peer> Peers = new();
    public List<Peer> GetPeers() => Peers;
}
internal class Peer(int id,string name,bool supported)
{
    public ZDOID m_characterID = new(id);
    public string m_playerName = name;
    public Socket m_socket = new(supported);
    public bool IsReady() => true;
}

internal class Socket(bool supported)
{
    public void GetConnectionQuality(out float local, out float remote, out int ping, out float sent, out float recv)
    {
        if (!supported) throw new NotSupportedException();
        local = remote = 1;
        ping = 39;
        sent = 112.2f;
        recv = 34.3f;
    }
}
internal record struct Point(int X)
{
    public int sqrMagnitude => X * X;
    public static Point operator -(Point a,Point b) => new(a.X-b.X);
}
internal record ZDO(int X) { public Point GetPosition() => new(X); }
internal class ZoneSystem
{
    public static ZoneSystem instance = new();
    public static int GetZone(Point p) => 0;
}
internal record struct SimulationDistance(int Near,int Far,bool Classic);
internal class ZDOMan
{
    public static ZDOMan instance = new();
    public int Scans;
    public List<ZDO> Objects = new();
    public int NrOfObjects() => 500000;
    public ZDO GetZDO(ZDOID id) => new(0);
    public void FindSectorObjects(int zone,SimulationDistance dist,List<ZDO> nearby,object far)
    {
        if (dist != new SimulationDistance(1,0,true)) throw new Exception("unexpected scan");
        Scans++;
        nearby.AddRange(Objects);
    }
}
namespace BepInEx.Bootstrap
{
    internal record PluginInfo(object Instance, Metadata Metadata);
    internal record Metadata(string Name, string Version);
    internal static class Chainloader
    {
        public static Dictionary<int,PluginInfo> PluginInfos = new() { [1] = new(new object(), new("Example","1.0")) };
    }
}
