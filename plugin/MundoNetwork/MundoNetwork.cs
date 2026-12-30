using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using System.Threading;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using Steamworks;
using UnityEngine;
using Peer = ZDOMan.ZDOPeer;

namespace MundoNetwork {
[BepInPlugin("local.mundonetwork.server","MundoNetwork","1.2.0")]
public sealed partial class Network : BaseUnityPlugin {
    const string Build="2bfd70a8-21e9-4fd5-899c-1519ab82ec2f";
    const string Root="/var/lib/valheim/instances/lab-vanilla/network/";
    [ThreadStatic] static Stats sampling;
    [ThreadStatic] static bool flushing;
    static readonly Dictionary<ZNetPeer,Stats> stats=new Dictionary<ZNetPeer,Stats>();
    static Settings cfg=new Settings();
    static bool active,pressure;
    static int paced, promoted, cleanups;
    static float deferred=-1, watchUntil, cleanPeak;
    static long lastClean;
    static string fault="";
    static int busy,lastRevision;
    Harmony harmony;
    float start,peak,next;
    static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
    sealed class Stats {
        internal float counted=-5;
        internal readonly Scheduler scheduler=new Scheduler();
        internal int before,planned;
        public int animals,areaObjects;
        public string sector;
        public int attempts,batches,blocked,candidates,ownedNearby,backlog,queue,budget=Policy.Native;
        public int? ping,pending,flight,rate,send,receive;
        public double? delay,quality,remote,jitter;
        public float gap;
        internal float previous,lastSample=-1;
        internal int? lastPing;
        internal float cooldown;
        internal int allowance=Policy.Native;
        internal bool valid,restricted;
        internal int queuePeak;
        internal string source="waiting";
        internal void Record(SteamNetConnectionRealTimeStatus_t status) {
            valid=true;
            source="Steam";
            ping=status.m_nPing>=0?(int?)status.m_nPing:null;
            if(ping.HasValue && lastPing.HasValue)
                jitter=(jitter??0)*.8+Math.Abs(ping.Value-lastPing.Value)*.2;
            lastPing=ping;
            pending=status.m_cbPendingReliable+status.m_cbPendingUnreliable;
            flight=status.m_cbSentUnackedReliable;
            long us=status.m_usecQueueTime.m_SteamNetworkingMicroseconds;
            delay=us>=0?(double?)(us/1000.0):null;
            rate=status.m_nSendRateBytesPerSecond;
            send=(int)status.m_flOutBytesPerSec;
            receive=(int)status.m_flInBytesPerSec;
            quality=status.m_flConnectionQualityLocal>=0?(double?)(status.m_flConnectionQualityLocal*100):null;
            remote=status.m_flConnectionQualityRemote>=0?(double?)(status.m_flConnectionQualityRemote*100):null;
            allowance=Policy.Budget(cfg.adaptive,pending.Value,flight.Value,us,Math.Min(status.m_flConnectionQualityLocal,status.m_flConnectionQualityRemote));
        }
    }
    void Awake(){
        if(typeof(ZDOMan).Module.ModuleVersionId.ToString()!=Build){Logger.LogError("Unsupported game assembly");return;}
        harmony=new Harmony("local.mundonetwork.server");
        try {
            harmony.Patch(AccessTools.Method(typeof(ZSteamSocket),"GetSendQueueSize"),transpiler:Method("TapStatus"));
            Hook("SendZDOToPeers2","Schedule",null,null);
            Hook("SendZDOs","Before","After","Limits");
            Hook("CreateSyncList",null,"Prioritize",null);
            harmony.Patch(AccessTools.Method(typeof(Game),"CollectResourcesCheckPeriodic"),prefix:Method("Periodic"));
            harmony.Patch(AccessTools.Method(typeof(Game),"CollectResources"),postfix:Method("Collected"));
            Install18();
            Logger.LogInfo("v18 Hooks ready for dedicated 1.0.32");
        } catch(Exception e){harmony.UnpatchSelf();harmony=null;Logger.LogError(e);}
    }
    static HarmonyMethod Method(string name){return name==null?null:new HarmonyMethod(typeof(Network),name);}
    void Hook(string target,string pre,string post,string transpile){
        harmony.Patch(AccessTools.Method(typeof(ZDOMan),target),Method(pre),Method(post),Method(transpile));
    }
    void OnDestroy(){active=false;if(harmony!=null)harmony.UnpatchSelf();}
    static void Fail(Exception e){fault=e.GetType().Name+": "+e.Message;active=false;cfg=new Settings();}
    static void Schedule(float dt,ref int ___m_nextSendPeer,ref float ___m_sendTimer,List<Peer> ___m_peers){
        if(active && Policy.Pace(cfg.pace,___m_peers.Count,___m_nextSendPeer,___m_sendTimer,dt,pressure)){
            // The native loop sends exactly one peer and advances its cursor.
            ___m_nextSendPeer=0; ___m_sendTimer=-dt; paced++;
        }
    }
    static Stats Entry(ZNetPeer p){
        Stats s;
        if(!stats.TryGetValue(p,out s)) stats[p]=s=new Stats();
        return s;
    }
    // Observe the Steam read made by the game itself, even under an ISocket decorator.
    static IEnumerable<CodeInstruction> TapStatus(IEnumerable<CodeInstruction> code){
        int found=0;
        foreach(var op in code){
            if(op.Calls(AccessTools.Method(typeof(SteamGameServerNetworkingSockets),"GetConnectionRealTimeStatus"))){
                found++;
                op.operand=AccessTools.Method(typeof(Network),"ReadStatus");
            }
            yield return op;
        }
        if(found!=1)throw new InvalidOperationException("Unknown Steam queue reader");
    }
    public static EResult ReadStatus(HSteamNetConnection h,ref SteamNetConnectionRealTimeStatus_t status,int lanes,ref SteamNetConnectionRealTimeLaneStatus_t lane){
        var result=SteamGameServerNetworkingSockets.GetConnectionRealTimeStatus(h,ref status,lanes,ref lane);
        var target=sampling;
        if(target!=null){
            try {
                if(result==EResult.k_EResultOK)target.Record(status);
                else target.source=result.ToString();
            }catch(Exception){target.valid=false;target.source="sample-error";target.allowance=Policy.Native;}
        }
        return result;
    }
    public static int Queue(ISocket socket,Peer peer,bool flush){
        if(!active || flush)return socket.GetSendQueueSize();
        var s=Entry(peer.m_peer);
        float now=Time.realtimeSinceStartup;
        if(now-s.lastSample>=.25f){
            s.lastSample=now;
            s.valid=false;
            s.allowance=Policy.Native;
            s.source=socket.GetType().Name;
            sampling=s;
        }
        try {s.queue=socket.GetSendQueueSize();}
        finally {sampling=null;}
        s.queuePeak=Math.Max(s.queuePeak,s.queue);
        s.restricted=Policy.LinkPressure(s.valid,s.delay,s.pending,s.quality,s.remote);
        if(s.restricted)s.cooldown=now+1;
        s.budget=cfg.adaptive && !pressure && now>=s.cooldown && s.valid?s.allowance:Policy.Native;
        if(cfg.congestion && s.valid && !pressure){
            var q=s.scheduler;
            if(q.sample!=s.lastSample){
                q.sample=s.lastSample;
                q.cap=Policy.Cap(q.cap,s.pending>2048 || s.delay>35);
            }
            s.budget=Math.Min(s.budget,Math.Max(q.cap,s.queue+2048));
            if(s.budget<Policy.Native)q.limited++;
        }
        if(s.queue>s.budget-2048)s.blocked++;
        return s.queue;
    }
    static void Before(Peer peer,bool flush,int ___m_zdosSent){
        flushing=flush;
        if(!active || flush)return;
        try {
            var p=peer.m_peer;
            var s=Entry(p);
            float now=Time.realtimeSinceStartup;
            s.before=___m_zdosSent;s.planned=0;s.scheduler.used=0;
            if(cfg.cadence){
                s.attempts++;
                if(s.previous>0)s.gap=Math.Max(s.gap,(now-s.previous)*1000);
                s.previous=now;
            }
        }catch(Exception e){Fail(e);}
    }
    static void After(Peer peer,bool flush,bool __result,int ___m_zdosSent){
        flushing=false;
        if(!active || flush || !__result)return;
        Stats s;
        if(stats.TryGetValue(peer.m_peer,out s)){
            s.batches++;s.scheduler.Sent(___m_zdosSent-s.before);
            s.backlog=Math.Max(s.backlog,s.planned-(___m_zdosSent-s.before));
        }
    }
    public static int Limit(Peer peer,bool flush){
        Stats s;
        return active && (cfg.adaptive || cfg.congestion) && !flush && stats.TryGetValue(peer.m_peer,out s)?s.budget:Policy.Native;
    }
    static IEnumerable<CodeInstruction> Limits(IEnumerable<CodeInstruction> instructions){
        int count=0,reads=0;
        foreach(var op in instructions){
            if(op.Calls(AccessTools.Method(typeof(ISocket),"GetSendQueueSize"))){
                reads++;
                op.opcode=OpCodes.Ldarg_1;op.operand=null;
                yield return op;
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Network),"Queue"));
                continue;
            }
            if(op.opcode==OpCodes.Ldc_I4 && (int)op.operand==Policy.Native){
                count++;
                op.opcode=OpCodes.Ldarg_1;op.operand=null;
                yield return op;
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Network),"Limit"));
            }else yield return op;
        }
        if(count!=2 || reads!=1)throw new InvalidOperationException("Unexpected ZDO send budget");
    }
    static void Prioritize(Peer peer,List<ZDO> toSync,List<ZDO> ___m_tempSectorObjects){
        if(!active || flushing)return;
        try {
            var s=Entry(peer.m_peer);
            s.planned=toSync.Count;
            s.candidates=Math.Max(s.candidates,toSync.Count);
            if(Time.realtimeSinceStartup-s.counted>=5){
                int count=0;
                int animals=0;
                ZDO candidate=null;
                foreach(var obj in ___m_tempSectorObjects){
                    if(obj.GetOwner()!=peer.m_peer.m_uid)continue;
                    count++;
                    if(Creature(obj)){animals++;if(cfg.owners)Track(obj,peer.m_peer);if(cfg.balance && Eligible(obj))candidate=obj;}
                }
                s.animals=animals;s.areaObjects=___m_tempSectorObjects.Count;
                var sector=ZoneSystem.GetZone(peer.m_peer.GetRefPos());
                s.sector=sector.x+","+sector.y;
                if(candidate!=null)ConsiderTransfer(candidate,peer.m_peer,animals);
                s.ownedNearby=count;
                s.counted=Time.realtimeSinceStartup;
            }
            if(pressure)return;
            if(cfg.priority && Policy.AllowExtraWork(false,s.restricted,s.queue) && toSync.Count>=2)
                Context(peer,toSync);
            if(cfg.creatureQueue || cfg.aging)s.scheduler.Sort(peer,toSync);
        }catch(Exception e){Fail(e);}
    }
    static void Context(Peer peer,List<ZDO> toSync){
            // Bounded promotion, no crossing native priority classes, forced sends or stale objects.
            var pos=peer.m_peer.GetRefPos();
            int end=Math.Min(96,toSync.Count);
            for(int i=1;i<end;i++){
                var a=toSync[i-1];var b=toSync[i];
                if(a.Type!=b.Type || a.Type==ZDO.ObjectType.Terrain || a.Type==ZDO.ObjectType.Solid ||
                   peer.m_forceSend.Contains(a.m_uid) || peer.m_forceSend.Contains(b.m_uid))continue;
                Peer.PeerZDOInfo x,y;
                if(!peer.m_zdos.TryGetValue(a.m_uid,out x) || !peer.m_zdos.TryGetValue(b.m_uid,out y))continue;
                if(Time.time-x.m_syncTime>=.75f || a.OwnerRevision>x.m_ownerRevision)continue;
                bool near=a.Type==ZDO.ObjectType.Prioritized && (a.GetPosition()-pos).sqrMagnitude>1024;
                if(hits.ContainsKey(a.m_uid) || a.GetPrefab()==playerHash || b.GetPrefab()==playerHash)continue;
                if(!hits.ContainsKey(b.m_uid) && !Policy.Promote(near,b.OwnerRevision>y.m_ownerRevision,Time.time-y.m_syncTime,(b.GetPosition()-pos).sqrMagnitude))continue;
                toSync[i-1]=b;toSync[i]=a;promoted++;i++;
            }
    }
    static long Memory(){
        using(var p=System.Diagnostics.Process.GetCurrentProcess())return p.WorkingSet64/1048576;
    }
    static bool Periodic(DateTime ___m_lastCollectResources){
        if(!active || !cfg.cleanup || (DateTime.Now-___m_lastCollectResources).TotalSeconds<=3599)return true;
        try{
            float age=deferred<0?0:Time.realtimeSinceStartup-deferred;
            if(!Policy.HoldCleanup(true,ZNet.instance.GetPeers().Count,age,Memory(),CleanupBusy()))return true;

            if(deferred<0)deferred=Time.realtimeSinceStartup;
            return false;
        }catch(Exception e){Fail(e);return true;}
    }
    static void Collected(){
        deferred=-1;
        if(active){lastClean=Now;cleanups++;watchUntil=Time.realtimeSinceStartup+15;cleanPeak=0;}
    }
    void Update(){
        if(harmony==null)return;
        float now=Time.realtimeSinceStartup;
        float ms=Time.unscaledDeltaTime*1000;
        peak=Math.Max(peak,ms);
        if(now<watchUntil)cleanPeak=Math.Max(cleanPeak,ms);
        if(hits.Count>0){try{SampleDamage(now);}catch(Exception){hits.Clear();}}
        if(now<next)return;
        next=now+2;
        var net=ZNet.instance;
        if(net==null || Game.instance==null || ZNet.World==null || !net.IsServer() || !net.IsDedicated() ||
           net.GetWorldUID()!=World.Id || net.GetWorldName()!=World.Name){active=false;stats.Clear();return;}
        try {
            var desired=JsonConvert.DeserializeObject<Settings>(File.ReadAllText(Root+"settings.json"));
            if(desired==null)throw new InvalidDataException();
            if(desired.revision!=cfg.revision && (fault=="" || desired.revision>lastRevision)){
                stats.Clear();tracked.Clear();fault="";cfg=desired;lastRevision=desired.revision;
            }
            active=fault=="" && cfg.observe;
            var peers=net.GetPeers();
            backup=Directory.Exists("/sys/fs/cgroup/system.slice/infra-vps-valheim-native-backup.service");
            if(active && cfg.profile)Profile();
            if(active && cfg.preGenerate)PreGenerate();
            long memory=Memory();
            if(deferred>=0 && !Policy.HoldCleanup(active && cfg.cleanup,peers.Count,now-deferred,memory,CleanupBusy()))
                Game.instance.CollectResourcesCheckPeriodic();
            foreach(var p in stats.Keys.ToArray())if(!peers.Contains(p))stats.Remove(p);
            var rows=new List<object>();
            pressure=peak>100;
            if(active)foreach(var p in peers){
                if(p==null || !p.IsReady() || p.m_socket==null)continue;
                var s=Entry(p);
                if(now-s.lastSample>2){s.valid=false;s.source="stale";s.allowance=Policy.Native;}
                rows.Add(new {name=p.m_playerName,delivery=s.scheduler.Report(),steam=s.valid?new{s.ping,s.pending,s.flight,s.delay,s.quality,s.remote,s.send,s.receive,s.rate,s.jitter}:null,
                    s.animals,s.areaObjects,s.sector,s.source,s.restricted,s.ownedNearby,s.backlog,s.queue,s.queuePeak,s.budget,s.blocked,s.candidates,s.batches,s.attempts,s.gap});
                s.queuePeak=s.backlog=s.attempts=s.batches=s.blocked=s.candidates=0;s.gap=0;
            }
            else stats.Clear();
            var snapshot=new {v19=Report19(now),v18=Report18(now),at=Now,settings=cfg,active,fault,pressure,window=now-start,peak,memory,rows,
                paced,promoted,cleanups,lastClean,cleanPeak,deferred=deferred<0?-1:now-deferred};
            if(Interlocked.CompareExchange(ref busy,1,0)==0){
                ThreadPool.QueueUserWorkItem(delegate {
                    try{File.WriteAllText(Root+"live.tmp",JsonConvert.SerializeObject(snapshot));
                        if(File.Exists(Root+"live.json")) File.Replace(Root+"live.tmp",Root+"live.json",null);
                        else File.Move(Root+"live.tmp",Root+"live.json");}
                    catch(Exception e){Logger.LogError(e.Message);}
                    finally{Interlocked.Exchange(ref busy,0);}
                });
            }
            peak=0;start=now;
        }catch(Exception e){if(fault=="")Logger.LogError(e);Fail(e);}
    }
}
}
