// Simulate only the game boundary, with the production orchestrator and journal.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BepInEx
{
    public static class Paths { public static string ConfigPath = System.IO.Directory.CreateTempSubdirectory().FullName; }
}
namespace UnityEngine
{
    public static class Time { public static float realtimeSinceStartup; }
    public record struct Vector3(float x, float y, float z)
    {
        public float sqrMagnitude => x*x + y*y + z*z;
        public static Vector3 zero => default;
        public static Vector3 up => new(0,1,0);
        public static Vector3 forward => new(0,0,1);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float b) => new(a.x*b,a.y*b,a.z*b);
    }
    public record struct Quaternion(Vector3 eulerAngles)
    {
        public static Quaternion Euler(float x,float y,float z) => new(new(x,y,z));
        public static Vector3 operator *(Quaternion q, Vector3 v) => v;
    }
}
public record struct ZDOID(int Id) { public static ZDOID None => default; }
public class ZNetPeer
{
    public ZDOID m_characterID = new(9);
    public string m_playerName = "Aurora";
    public long m_uid = 7;
    public bool IsReady() => true;
    public ZNetPeer m_socket => this;
    public ZNetPeer m_rpc => this;
    public List<string> Cues = new();
    public List<string> Sounds = new();
    public void Invoke(string verb, params object[] args)
    {
        if (verb != "EDS.Scene24" || args.Length != 1) throw new Exception("Unknown cinematic RPC");
        var cue = (string)args[0];
        if (cue.StartsWith("line|")) {
            var parts = cue.Split('|', 3);
            if (parts.Length != 3 || parts[1].Length == 0) throw new Exception("Missing speaker");
            ZRoutedRpc.instance.Messages.Add(parts[2]);
        } else if (cue.StartsWith("fx|")) Sounds.Add(cue); else Cues.Add(cue);
    }
    public bool IsConnected() => true;
    public string GetHostName() => "steam" + m_uid;
}
public class ZNet
{
    public static ZNet instance = new();
    public bool IsServer() => true;
    public long GetWorldUID() => 5;
    public List<ZNetPeer> peers = new() { new() };
    public List<ZNetPeer> GetPeers() => peers;
}
public class ZoneSystem
{
    public static ZoneSystem instance = new();
    public static int GetZone(Vector3 p) => 0;
    public bool GetLocationIcon(string icon, out Vector3 location) { location = new(0,33,0); return icon == "StartTemple"; }
}
public class MessageHud { public enum MessageType { Center } }
public class ZDOExtraData { public enum ConnectionType { SyncTransform } }
public enum ZDOVars { s_creator, s_playerID, s_health, s_maxHealth, s_baseValue, s_dead, s_alert, s_aggravated, s_pvp, s_tamed, s_inBed, s_velHash }
public class ZDO
{
    public int Id;
    public float Health = 25f, MaxHealth = 100f;
    public long Owner = 7;
    public long GetOwner() => Owner;
    public int GetPrefab() => Id;
    public Vector3 Velocity;
    public Vector3 Pos = new(500,35,90);
    public bool Dead, Attached, Alert, Bed;
    public long GetLong(ZDOVars k,long fallback) => Id;
    public bool GetBool(ZDOVars k) => (k==ZDOVars.s_inBed && Bed) || (k==ZDOVars.s_dead && Dead) || (k==ZDOVars.s_alert && Alert);
    public int BaseValue = 0;
    public int GetInt(ZDOVars k,int fallback) => k == ZDOVars.s_baseValue ? BaseValue : fallback;
    public float GetFloat(ZDOVars k,float fallback) => k == ZDOVars.s_health ? Health : k == ZDOVars.s_maxHealth ? MaxHealth : fallback;
    public Vector3 GetPosition() => Pos;
    public Quaternion GetRotation() => Quaternion.Euler(0,40,0);
    public Vector3 GetVec3(ZDOVars k,Vector3 fallback) => k == ZDOVars.s_velHash ? Velocity : fallback;
    public ZDOID GetConnectionZDOID(ZDOExtraData.ConnectionType k) => Attached ? new(1) : default;
}
public struct SimulationDistance { public SimulationDistance(int a,int b,bool c) {} }
public class ZDOMan
{
    public static ZDOMan instance = new();
    public readonly Dictionary<int,ZDO> data = new();
    public ZDO GetZDO(ZDOID id) => data[id.Id];
    public void FindSectorObjects(int zone, SimulationDistance distance,List<ZDO> result, object far) => result.AddRange(data.Values);
}
public class AnimalAI {}
public class Character { public enum Faction { Enemy, Dverger } public Faction m_faction; }
public class ZNetScene
{
    public static ZNetScene instance = new();
    public ZNetScene GetPrefab(int id) => this;
    public T GetComponent<T>() where T : new() => typeof(T)==typeof(AnimalAI) ? default : new T();
}
public class HitData
{
    public struct DamageTypes { public float m_damage; }
    public DamageTypes m_damage;
    public Vector3 m_point;
}
public class ZRoutedRpc
{
    public static ZRoutedRpc instance = new();
    public List<string> Messages = new();
    public List<HitData> Hits = new();
    public List<float> Heals = new();
    public List<string> Emotes = new();
    public void InvokeRoutedRPC(long uid, ZDOID character, string verb, params object[] args)
    {
        if (verb == "RPC_Heal" && uid == 7 && character == new ZDOID(9) && args.Length == 2 && (bool)args[1])
        {
            Heals.Add((float)args[0]);
            return;
        }
        if (verb == "RPC_Damage" && uid == 7 && character == new ZDOID(9) && args.Length == 1)
        {
            Hits.Add((HitData)args[0]);
            return;
        }
        if (uid != 7 || character != new ZDOID(9) || verb != "SetTrigger" || args.Length != 1)
            throw new Exception("Wrong emote destination");
        Emotes.Add((string)args[0]);
    }
    public int Moves;
    public bool Drop;
    public void InvokeRoutedRPC(long uid,string verb,params object[] args)
    {
        if (uid != 7) throw new Exception("Wrong player");
        if (verb == "ShowMessage") Messages.Add((string)args[1]);
        else if (verb == "RPC_TeleportPlayer")
        {
            Moves++;
            if (!Drop) ZDOMan.instance.data[9].Pos = (Vector3)args[0];
        }
        else throw new Exception("Unexpected RPC");
    }
}
namespace ValheimUI.Agent
{
    internal sealed class AgentPlugin { public static AgentPlugin Log => new(); public void LogInfo(string s) {} public void LogWarning(string s) => throw new Exception(s); }
    internal sealed class StateSnapshot
    {
        public bool Ready = true;
        public long WorldUID = 5;
        public string DalinhaJson;
        public List<PlayerSnapshot> Players = new();
    }
    internal class PlayerSnapshot { public long Uid; public string CharacterId, DalinhaToken; public bool AfterlifeArmed = false; }
    internal class CommandResult { public bool Ok; public string Message; }
    internal class DalinhaWeather : IDisposable
    {
        public static int Live;
        public static int Bolts;
        public void Fireworks(Vector3 center) {}
        public bool Strike(Vector3 pos) { Bolts++; return true; }
        public DalinhaWeather() { Live++; }
        public void Transit(Vector3 p) {}
        public void Render(float t, Vector3 p, int intensity = 3) {}
        public void Dispose() => Live--;
    }
    internal class DalinhaStage : IDisposable
    {
        public static int Live;
        public static long Petter;
        public static bool Attack;
        public static int Rejections, Celebrations;
        public bool Hit => Attack;
        public bool IsReplica(ZDO z) => false;
        public bool PettedBy(long uid,Vector3 point) => Petter == uid;
        public void Reject(Vector3 pos) { Rejections++; }
        public DalinhaStage(Vector3 center,Vector3 forward) { Live++; Petter=0; Attack=false; }
        public void Render(float t) { if(t>=78 && t<84) Celebrations++; }
        public void Dispose() => Live--;
    }
}

public class Attack
{
    public enum AttackType { Horizontal, None }
    public AttackType m_attackType;
    public string m_attackAnimation;
    public int m_attackChainLevels, m_attackRandomAnimations;
}

namespace ValheimUI.Agent
{
    internal sealed class ThorOffering : IDisposable
    {
        public static int Offer;
        public void Dispose() {}
        public void Tick(float now, EncounterSettings cfg, Action<long,FishRain> apply)
        {
            if (Offer > 0) { var plan = new FishRain(); plan.Add("forest", 100); apply(7,plan); }
            Offer = 0;
        }
    }
    internal sealed class EncounterScene : IDisposable
    {
        internal static int Live;
        public EncounterScene(string id,Vector3 p,Vector3 f,Action<string> say) { Live++; }
        public bool Render(float t,ZDO z) => t >= 10;
        public bool IsReplica(ZDO z) => false;
        public void Dispose() { Live--; }
    }
    internal sealed class ThorFish : IDisposable
    {
        internal static int Live;
        public ThorFish(Vector3 p,FishRain plan,int seconds) { Live++; Last = plan; }
        public static FishRain Last;
        public void Render(float t) {}
        public void Dispose() { Live--; }
    }
}

public class Piece {}
public class Heightmap { public enum Biome { Mountain, AshLands, Plains } }
public class WorldGenerator
{
    public static WorldGenerator instance = new();
    public Heightmap.Biome Biome = Heightmap.Biome.Mountain;
    public Heightmap.Biome GetBiome(Vector3 p) => Biome;
}
public class EnvMan { public static bool IsNight()=>false; }
public sealed class Dice : Random
{
    public int Roll = 99;
    public override int Next(int max) => Math.Min(max-1,Roll);
}
