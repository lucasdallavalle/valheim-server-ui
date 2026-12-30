using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Peer = ZDOMan.ZDOPeer;

namespace MundoNetwork {
public sealed partial class Network {
    static readonly int playerHash="Player".GetStableHashCode();
    static bool CleanupBusy(){return Busy() || stats.Values.Any(s=>s.restricted || s.queue>2048);}

    // Reuse scratch buffers per connection. Never remove a native candidate or create a new message.
    sealed class Scheduler {
        const int Bound=512;
        readonly int[] slots=new int[Bound];
        readonly ZDOID[] ordered=new ZDOID[Bound];
        readonly List<ZDO>[] lanes={new List<ZDO>(),new List<ZDO>(),new List<ZDO>()};
        Dictionary<ZDOID,float> waiting=new Dictionary<ZDOID,float>(),nextWait=new Dictionary<ZDOID,float>();
        internal int used,limited,cap=Policy.Native;
        internal float sample=-1;
        int moved,aged;
        float waitMs;
        internal void Sort(Peer peer,List<ZDO> list){
            int count=0;
            float now=NowF;
            var pos=peer.m_peer.GetRefPos();
            foreach(var lane in lanes)lane.Clear();
            nextWait.Clear();
            used=Math.Min(Bound,list.Count);
            for(int i=0;i<used;i++){
                var z=list[i];
                var id=z.m_uid;
                ordered[i]=id;
                Peer.PeerZDOInfo info;
                if(peer.m_forceSend.Contains(id) || !peer.m_zdos.TryGetValue(id,out info) ||
                   z.OwnerRevision!=info.m_ownerRevision || z.GetPrefab()==playerHash ||
                   z.Type==ZDO.ObjectType.Terrain || z.Type==ZDO.ObjectType.Solid)continue;
                float since;
                if(!waiting.TryGetValue(id,out since))since=now;
                nextWait[id]=since;
                float age=now-since;
                waitMs=Math.Max(waitMs,age*1000);
                int lane=cfg.aging && age>=.5f ? 1 :
                    cfg.creatureQueue && (hits.ContainsKey(id) ||
                    ((z.GetPosition()-pos).sqrMagnitude<=4096 && Creature(z))) ? 0 : 2;
                slots[count++]=i;
                lanes[lane].Add(z);
            }
            var tmp=waiting;waiting=nextWait;nextWait=tmp;
            int a=0,b=0,c=0;
            for(int j=0;j<count;j++){
                int lane=Policy.Lane(j,lanes[0].Count-a,lanes[1].Count-b,lanes[2].Count-c);
                var z=lanes[lane][lane==0?a++:lane==1?b++:c++];
                int index=slots[j];
                if(list[index]!=z){
                    if(lane==0)moved++;
                    if(lane==1)aged++;
                }
                list[index]=z;
                ordered[index]=z.m_uid;
            }
        }
        internal void Sent(int count){
            for(int i=0;i<Math.Min(used,count);i++)waiting.Remove(ordered[i]);
        }
        internal object Report(){
            var result=new {moved,aged,waitMs,limited};
            moved=aged=limited=0;waitMs=0;
            return result;
        }
    }

    sealed class Sample {internal string name,owner;internal long uid;internal float at,distance;internal int swaps;}
    static readonly Dictionary<ZDOID,Sample> tracked=new Dictionary<ZDOID,Sample>();
    static void Track(ZDO z,ZNetPeer p){
        Sample s;
        if(!tracked.TryGetValue(z.m_uid,out s)){
            if(tracked.Count>=128)return;
            var prefab=ZNetScene.instance.GetPrefab(z.GetPrefab());
            if(!prefab)return;
            tracked[z.m_uid]=s=new Sample{name=prefab.name,uid=p.m_uid};
        }
        if(s.uid!=p.m_uid)s.swaps++;
        s.uid=p.m_uid;s.owner=p.m_playerName;s.at=NowF;
        s.distance=Vector3.Distance(z.GetPosition(),p.GetRefPos());
    }
    static object Report19(float now){
        if(!active || !cfg.owners)tracked.Clear();
        foreach(var id in tracked.Where(x=>now-x.Value.at>7).Select(x=>x.Key).ToArray())tracked.Remove(id);
        return new {version=19,methods=labels.Count,trackedCount=tracked.Count,
            animals=tracked.OrderByDescending(x=>x.Value.swaps).ThenBy(x=>x.Value.distance).Take(32)
            .Select(x=>new {id=x.Key.ToString(),x.Value.name,x.Value.owner,x.Value.swaps,x.Value.distance}).ToArray()};
    }

    static readonly HashSet<int> allowed=new HashSet<int>(new[]{"Neck","Charred_Melee","Charred_Twitcher","Charred_Archer"}.Select(x=>x.GetStableHashCode()));
    static bool Eligible(ZDO z){
        return allowed.Contains(z.GetPrefab()) && !z.GetBool("tamed") && !z.GetBool("alerted") &&
               z.GetFloat("health",-1)==-1 && !hits.ContainsKey(z.m_uid);
    }
}
}
