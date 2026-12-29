using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using ValheimUI.Agent;
using UnityEngine;

static class Program
{
    static void Assert(bool ok) { if (!ok) throw new Exception("cleanup invariant failed"); }
    static void Step(DropCleanup c, int n=20) { for(int i=0;i<n;i++) c.Tick(i); }
    static JsonElement Preview(DropCleanup c) =>
        JsonDocument.Parse(c.Execute("cleanup_preview","").DataJson).RootElement;
    static void Main()
    {
        var list=ZDOMan.instance.list;
        for(int i=1;i<=110;i++) list.Add(new ZDO(i,"Wood",i*100));
        list.Add(new ZDO(111,"Sword",0));
        list.Add(new ZDO(112,"Wood",100)); // ambiguous
        list.Add(new ZDO(113,"Base",250));
        list[2].owner=2;
        list[3].raw[0]=0;
        var c=new DropCleanup();
        Step(c);
        var first=Preview(c);
        Assert(first.GetProperty("observed").GetInt32()==108);
        Assert(first.GetProperty("eligible").GetInt32()==0 && !first.GetProperty("enabled").GetBoolean());
        string dir=Directory.GetDirectories(Path.Combine(BepInEx.Paths.ConfigPath,"valheimui-agent")).Single();
        string seen=Path.Combine(dir,"seen.tsv");
        File.WriteAllLines(seen,File.ReadAllLines(seen).Select(l=>DateTime.UtcNow.AddHours(-25).Ticks+l.Substring(l.IndexOf('\t'))).ToArray());
        list[4].pos=new Vector3(505,0,0);
        c=new DropCleanup();
        Step(c,150);
        string token=Preview(c).GetProperty("token").GetString();
        var ready=Preview(c);
        Assert(ready.GetProperty("eligible").GetInt32()==100);
        Assert(!c.Execute("cleanup_run",token).Ok);
        token=ready.GetProperty("token").GetString();
        Assert(c.Execute("cleanup_run",token).Ok);
        list.Add(new ZDO(114,"Player",600));
        ZNet.instance.peers.Add(new Peer());
        list[7].raw[2]++;
        Step(c,150);
        Assert(!c.Execute("cleanup_run",token).Ok);
        var record=Preview(c).GetProperty("history")[0];
        Assert(record.GetProperty("removed").GetInt32()==97 && record.GetProperty("skipped").GetInt32()==3);
        Assert(Enumerable.Range(1,8).All(i=>list.Any(z=>z.m_uid.Id==i)));
        Assert(list.Any(z=>z.name=="Sword"));
        Assert(c.Execute("cleanup_enable",Preview(c).GetProperty("token").GetString()).Ok);
        File.WriteAllText(Path.Combine(dir,"auto"),"1");
        c=new DropCleanup();
        Step(c,150);
        Assert(list.Count==17);
        ZNet.instance.peers.Clear();
        c.Tick(2000);
        c.Tick(2001);
        Assert(c.Execute("cleanup_disable","").Ok);
        for(int i=2002;i<2050;i++) c.Tick(i);
        Assert(list.Count==17);
        Directory.Delete(BepInEx.Paths.ConfigPath,true);
        Console.WriteLine("Cleanup tests passed");
    }
}

// Minimal game boundary. All items and the clock fixture live in a temporary world.
namespace BepInEx { static class Paths { public static string ConfigPath=Directory.CreateTempSubdirectory().FullName; } }
namespace UnityEngine {
    record struct Vector3(float x,float y,float z) {
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
    }
}
class CommandResult { public bool Ok; public string Message,DataJson; }
static class AgentPlugin { public static Logger Log=>null; }
class Logger { public void LogWarning(string s)=>throw new Exception(s); public void LogInfo(string s){} }
record struct ZDOID(int Id) { public static ZDOID None=>new(0); }
static class ZDOVars { public const int s_piece=0,s_creator=1,s_spawnTime=2,s_itemData=3,s_playerID=4; }
static class Hash { public static int GetStableHashCode(this string s)=>s.GetHashCode(); }
class ZDO(int id,string type,int x) {
    public string name=type;
    public ZDOID m_uid=new(id);
    public Vector3 pos=new(x,0,0);
    public byte[] raw={110,1,1};
    public int owner;
    public bool HasOwner()=>owner!=0;
    public bool IsOwner()=>owner==1;
    public void SetOwner(int v)=>owner=v;
    public bool Persistent=>true;
    public bool IsValid()=>true;
    public Vector3 GetPosition()=>pos;
    public int GetPrefab()=>name.GetStableHashCode();
    public bool GetBool(int k)=>false;
    public long GetLong(int k,long d)=>k==2?1:d;
    public byte[] GetByteArray(int k)=>raw;
}
class ZDOMan {
    public static ZDOMan instance=new();
    public List<ZDO> list=new();
    public static int GetSessionID()=>1;
    public void DestroyZDO(ZDO z)=>list.Remove(z);
    public ZDO GetZDO(ZDOID id)=>list.Find(z=>z.m_uid==id);
    public bool GetAllZDOsWithPrefabIterative(string k,List<ZDO> b,ref int s){ b.AddRange(list.Where(z=>z.name==k));return true; }
    public void FindSectorObjects(int zone,SimulationDistance d,List<ZDO> b,object o)=>b.AddRange(list);
}
record SimulationDistance(int A,int B,bool C);
static class ZoneSystem { public static int GetZone(Vector3 p)=>0; }
class Model {
    public static implicit operator bool(Model m)=>m!=null;
}
class Peer { public bool IsReady()=>true; public ZDOID m_characterID=new(114); }
class ZNet:Model {
    public static ZNet instance=new();
    public List<Peer> peers=new();
    public List<Peer> GetPeers()=>peers;
    public bool IsServer()=>true;
    public long GetWorldUID()=>1;
    public string GetWorldName()=>"test";
}
class ZNetScene:Model {
    public static ZNetScene instance=new();
    public Prefab GetPrefab(int h)=>new(ZDOMan.instance.list.First(z=>z.GetPrefab()==h).name);
}
class Prefab(string type):Model {
    public string name=type;
    public T GetComponent<T>() where T:Model=>name=="Base"?new Piece() as T:new ItemDrop() as T;
}
class Piece:Model {}
class Character:Model {}
class Container:Model {}
class CraftingStation:Model {}
class TombStone:Model {}
class Fish:Model {}
class ItemDrop:Model {
    public bool m_autoDestroy=>true;
    public ItemDrop m_itemData=>this;
    public ItemDrop Clone()=>this;
    public static void LoadFromZDO(ItemDrop data,ZDO z){}
    public int m_stack=>1;
    public int m_quality=>1;
    public bool m_cheated=>false;
    public bool m_pickedUp=>false;
    public ItemDrop m_shared=>this;
    public int m_maxStackSize=>50;
    public List<string> m_customData=new();
}
