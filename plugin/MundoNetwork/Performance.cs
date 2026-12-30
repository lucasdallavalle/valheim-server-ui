using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using HarmonyLib;
using BepInEx.Bootstrap;
using Watch=System.Diagnostics.Stopwatch;

namespace MundoNetwork {
public sealed partial class Network {
    sealed class Hit { public float time,hp; public long owner; }
    static readonly Dictionary<ZDOID,Hit> hits=new Dictionary<ZDOID,Hit>();
    static readonly List<ZDOID> done=new List<ZDOID>();
    static readonly Dictionary<int,bool> creatures=new Dictionary<int,bool>();
    static readonly int damage="RPC_Damage".GetStableHashCode();
    static float lastFight=-100,hold=-1,lastSave=-100,saveMs,writeMs,routeMs,hpMs,zoneMs,lastBalance=-100;
    static int seen,changes,expired,swaps,overlaps,saves,transfers;
    static string zone="",lab="inativo";
    static bool backup;
    static float NowF {get{return Time.realtimeSinceStartup;}}
    static bool Combat {get{return NowF-lastFight<15;}}
    static long Stamp(){return Watch.GetTimestamp();}
    static float Elapsed(long t){return (float)((Stamp()-t)*1000.0/Watch.Frequency);}
    static bool Creature(ZDO z){
        int id=z.GetPrefab();
        bool yes;
        if(!creatures.TryGetValue(id,out yes)){
            var prefab=ZNetScene.instance.GetPrefab(id);
            if(!prefab)return false;
            yes=prefab.GetComponent<BaseAI>()!=null;
            creatures[id]=yes;
        }
        return yes;
    }
    void Install18(){
        Attach(typeof(ZRoutedRpc),"RPC_RoutedRPC","Incoming","Routed");
        Attach(typeof(Game),"UpdateSaving","AutoSave",null);
        Attach(typeof(ZNet),"SaveWorld","SaveBegin","SaveEnd");
        Attach(typeof(ZNet),"SaveWorldThread","WriteBegin","WriteEnd");
        Attach(typeof(ZoneSystem),"SpawnZone","ZoneBegin","ZoneEnd");
    }
    void Attach(Type type,string name,string before,string after){
        var m=AccessTools.Method(type,name);
        if(m==null)throw new MissingMethodException(type.Name,name);
        harmony.Patch(m,prefix:Method(before),postfix:Method(after));
    }
    static void Incoming(ZPackage pkg,out long __state){
        __state=0;
        if(!active||pkg==null)return;
        int pos=pkg.GetPos();
        try{
            pkg.ReadLong();pkg.ReadLong();pkg.ReadLong();
            var id=pkg.ReadZDOID();
            if(id==ZDOID.None || pkg.ReadInt()!=damage)return;
            var z=ZDOMan.instance.GetZDO(id);
            if(z==null)return;
            lastFight=NowF;
            if(!Creature(z))return;
            seen++;
            if(hits.ContainsKey(id)){overlaps++;hits.Remove(id);return;}
            if(hits.Count>=128){expired++;return;}
            float hp=z.GetFloat("health",-1);
            if(hp<=0) hp=float.PositiveInfinity;
            hits[id]=new Hit{time=NowF,hp=hp,owner=z.GetOwner()};
            __state=Stamp();
        }catch(Exception){expired++;}
        finally{pkg.SetPos(pos);}
    }
    static void Routed(long __state){if(__state!=0)routeMs=Math.Max(routeMs,Elapsed(__state));}
    static void SampleDamage(float now){
        if(!active){hits.Clear();return;}
        if(hits.Count==0)return;
        done.Clear();
        foreach(var pair in hits){
            var h=pair.Value;
            var z=ZDOMan.instance.GetZDO(pair.Key);
            if(z==null||now-h.time>=5)expired++;
            else if(h.owner!=z.GetOwner())swaps++;
            else if(z.GetFloat("health",h.hp)<h.hp){
                changes++;hpMs=Math.Max(hpMs,1000*(now-h.time));
            }else continue;
            done.Add(pair.Key);
        }
        foreach(var id in done)hits.Remove(id);
    }
    static bool AutoSave(Game __instance,float dt, float ___m_saveTimer){
        if(!active||!cfg.smartSave||___m_saveTimer+dt<=Game.m_saveInterval){hold=-1;return true;}
        float now=NowF;
        if(hold<0)hold=now;
        if(Policy.HoldSave(true,Combat||backup||pressure,now-hold))return false;
        hold=-1;return true;
    }
    static void SaveBegin(out long __state){__state=Stamp();lastSave=NowF;hold=-1;}
    static void SaveEnd(long __state){saveMs=Math.Max(saveMs,Elapsed(__state));saves++;lastSave=NowF;}
    static void WriteBegin(out long __state){__state=Stamp();}
    static void WriteEnd(long __state){System.Threading.Interlocked.Exchange(ref writeMs,Elapsed(__state));}
    static void ZoneBegin(out long __state){__state=active?Stamp():0;}
    static void ZoneEnd(long __state,Vector2s zoneID,bool __result){
        if(__state==0||!__result)return;
        float ms=Elapsed(__state);
        if(ms>zoneMs){zoneMs=ms;zone=zoneID.x+","+zoneID.y;}
    }
    static bool Busy(){return Combat||backup||pressure||NowF-lastSave<15||hold>=0;}
    static object Report18(float now){
        var data=new {seen,changes,expired,overlaps,swaps,routeMs,hpMs,combat=Combat,saveMs,saves,
            writeMs=System.Threading.Interlocked.Exchange(ref writeMs,0f),zoneMs,zone,backup,
            held=hold<0?0:now-hold,transfers,lab,mods=modSample,modMs,modPeak};
        seen=changes=expired=overlaps=swaps=saves=0;
        routeMs=hpMs=saveMs=zoneMs=modMs=modPeak=0;zone=modSample="";
        return data;
    }
    static string modSample="";
    static float modMs,modPeak;
    static readonly Dictionary<MethodBase,string> labels=new Dictionary<MethodBase,string>();
    bool profiled;
    void Profile(){
        if(profiled)return;
        profiled=true;
        foreach(var plugin in Chainloader.PluginInfos.Values){
            var obj=plugin.Instance;
            if(!obj||obj==this)continue;
            foreach(string phase in new[]{"Update","FixedUpdate","LateUpdate"}){
            var m=obj.GetType().GetMethod(phase, BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,Type.EmptyTypes,null);
            if(m==null||m.ReturnType!=typeof(void)||labels.ContainsKey(m)||m.GetMethodBody()==null)continue;
            try{labels[m]=plugin.Metadata.Name+" · "+phase;harmony.Patch(m,prefix:Method("ModStart"),postfix:Method("ModEnd"));}
            catch(Exception){labels.Remove(m);}
            }
        }
    }
    static void ModStart(out long __state){__state=active && cfg.profile ? Stamp():0;}
    static void ModEnd(MethodBase __originalMethod,long __state){
        if(__state==0)return;
        float ms=Elapsed(__state);
        modMs+=ms;
        if(ms>modPeak){modPeak=ms;modSample=labels[__originalMethod];}
    }
    static ZDOID idle;
    static Vector3 idlePos;
    static float idleTime;
    static void ConsiderTransfer(ZDO z,ZNetPeer source,int count){
        if(!cfg.balance||Busy()||NowF-lastBalance<30||count<6||!Eligible(z))return;
        if(idle!=z.m_uid || NowF-idleTime>12 || (idlePos-z.GetPosition()).sqrMagnitude>.25f){
            idle=z.m_uid;idlePos=z.GetPosition();idleTime=NowF;return;
        }
        if(NowF-idleTime<5 || ZNet.instance.GetPeers().Any(p=>(p.GetRefPos()-idlePos).sqrMagnitude<144))return;
        foreach(var pair in stats){
            var t=pair.Key;var s=pair.Value;
            if(t==source||!t.IsReady()||!s.valid||s.restricted||NowF-s.counted>6||NowF-s.lastSample>2||s.queue>2048)continue;
            float distance=Vector3.Distance(t.GetRefPos(),z.GetPosition());
            if(!Policy.Reassign(true,count,s.animals,distance))continue;
            if(distance+5>=Vector3.Distance(source.GetRefPos(),z.GetPosition()))continue;
            lastBalance=NowF;z.SetOwner(t.m_uid);transfers++;break;
        }
    }
    int ranRevision=-1,tries,job,cursor,generated;
    void Advance(bool made,string message){
        tries=0;
        if(made)generated++;
        cursor++;
        lab=cfg.ashBatch ? cursor+"/9 · "+generated+" geradas · "+message : message;
        if(cursor>=(cfg.ashBatch?9:1)){
            ranRevision=cfg.request;
            File.WriteAllText(Root+"zone-"+cfg.request+".done",lab);
        }
    }
    void PreGenerate(){
        if(!cfg.preGenerate||cfg.request<=0||File.Exists(Root+"zone-"+cfg.request+".done")||cfg.request==ranRevision||Busy()||ZNet.instance.GetPeers().Count!=0||Memory()>6144)return;
        if(Math.Abs(cfg.zoneX)>150||Math.Abs(cfg.zoneY)>150||cfg.zoneX*cfg.zoneX+cfg.zoneY*cfg.zoneY>22500)return;
        var zs=ZoneSystem.instance;if(!zs)return;
        if(job!=cfg.request){job=cfg.request;cursor=tries=generated=0;}
        int x=cfg.zoneX,y=cfg.zoneY;
        if(cfg.ashBatch){x+=cursor%3-1;y+=cursor/3-1;}
        var id=new Vector2s(x,y);
        if(cfg.ashBatch && (x*x+y*y>22500 || WorldGenerator.instance.GetBiome(ZoneSystem.GetZonePos(id))!=Heightmap.Biome.AshLands)){
            Advance(false,"fora das Ashlands");return;
        }
        if(zs.IsZoneLoaded(id)){Advance(false,"zona carregada");return;}
        if((bool)AccessTools.Method(typeof(ZoneSystem),"IsZoneGenerated").Invoke(zs,new object[]{id})){
            Advance(false,"zona já gerada");return;
        }
        lab="aguardando terreno";
        if((bool)AccessTools.Method(typeof(ZoneSystem),"SpawnZone").Invoke(zs,new object[]{id,ZoneSystem.SpawnMode.Ghost,null})){
            Advance(true,"zona gerada");
        }else if(++tries>=10){Advance(false,"tempo esgotado");}
    }
}
}
