using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ValheimUI.Agent
{
    // Unity thread only. Walk the native sector index in slices rather than
    // holding an enumerator across changes to the world's object dictionary.
    internal sealed class DropCleanup
    {
        private static readonly string[] Common = { "Wood", "Stone", "Resin", "BoneFragments" };
        private static readonly string[] Labels = { "Madeira", "Pedra", "Resina", "Fragmentos de ossos" };
        private const int Limit = 100;
        private sealed class Stack
        {
            internal ZDOID Id;
            internal string Key;
            internal int Kind, Units;
            internal long Since;
        }

        private readonly List<ZDO> buffer = new List<ZDO>(), nearby = new List<ZDO>();
        private readonly List<Stack> candidates = new List<Stack>(), pending = new List<Stack>();
        private readonly List<string> history = new List<string>();
        private Dictionary<string, long> ages;
        private readonly Dictionary<string, Stack> found = new Dictionary<string, Stack>();
        private readonly HashSet<string> ambiguous = new HashSet<string>();
        private Stack[] batch = Array.Empty<Stack>();
        private string token, path, source;
        private long world, autoAt;
        private DateTime expires;
        private int kind, sector, observed, attempted, cursor;
        private Stack[] queue;
        private IEnumerator<Stack> filter;
        private float scanAt, verifyAt, retryAt;
        private bool enabled, ready, scanning, autoDue;

        private static void Write(string path, IEnumerable<string> lines)
        {
            var tmp = path + ".tmp";
            File.WriteAllLines(tmp, lines);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        private void Init(long id)
        {
            var dir = Path.Combine(BepInEx.Paths.ConfigPath, "valheimui-agent", "cleanup-" + id.ToString("x16"));
            Directory.CreateDirectory(dir);
            path = dir + Path.DirectorySeparatorChar;
            ages = new Dictionary<string, long>();
            if (File.Exists(path + "seen.tsv"))
                foreach (var line in File.ReadLines(path + "seen.tsv"))
                {
                    var fields = line.Split('\t');
                    if (fields.Length == 2 && long.TryParse(fields[0],out long since) && since > 0 && since <= DateTime.UtcNow.Ticks)
                        ages[fields[1]] = since;
                }
            history.Clear();
            if (File.Exists(path + "history.tsv"))
                foreach (var line in File.ReadLines(path + "history.tsv").Take(30))
                    if (ValidHistory(line)) history.Add(line);
            enabled = File.Exists(path + "auto") && long.TryParse(File.ReadAllText(path + "auto").Trim(),out autoAt)
                && autoAt > 0 && autoAt < DateTime.MaxValue.Ticks;
            ready = scanning = autoDue = false;
            scanAt = 0;
            pending.Clear();
            queue=null;
            filter=null;
            token = null;
            observed = 0;
            world = id;
        }

        private static bool ValidHistory(string line)
        {
            var f = line.Split('\t');
            return f.Length == 5 && (f[1]=="manual" || f[1]=="auto") &&
                long.TryParse(f[0],out long when) && when > 0 && when <= DateTime.MaxValue.Ticks &&
                f.Skip(2).All(x=>int.TryParse(x,out int n) && n>=0);
        }

        // A runtime ID alone cannot survive a world reload. Store exact single
        // precision coordinates, world spawn ticks and the serialized item.
        private static Stack Read(ZDO z, int k)
        {
            if (z == null || !z.IsValid() || !z.Persistent || z.GetPrefab()!=Common[k].GetStableHashCode()
                || z.GetBool(ZDOVars.s_piece) || z.GetLong(ZDOVars.s_creator,0)!=0) return null;
            long spawn = z.GetLong(ZDOVars.s_spawnTime,0);
            var raw = z.GetByteArray(ZDOVars.s_itemData);
            if (spawn<=0 || raw==null || raw.Length<3 || raw.Length>512 || raw[0]!=110) return null;
            var prefab = ZNetScene.instance.GetPrefab(z.GetPrefab());
            if (!prefab || prefab.name!=Common[k]) return null;
            var drop = prefab.GetComponent<ItemDrop>();
            if (!drop || !drop.m_autoDestroy || prefab.GetComponent<Piece>() || prefab.GetComponent<Character>()
                || prefab.GetComponent<Container>() || prefab.GetComponent<Fish>()) return null;
            var data = drop.m_itemData.Clone();
            ItemDrop.LoadFromZDO(data,z);
            if (data.m_stack<1 || data.m_stack>data.m_shared.m_maxStackSize || data.m_quality!=1 ||
                data.m_customData.Count!=0 || data.m_cheated || data.m_pickedUp) return null;
            var pos = z.GetPosition();
            if (!(pos.sqrMagnitude < 15000f*15000f) || pos.y > 3000f) return null;
            var key = FormattableString.Invariant($"{k}:{spawn}:{pos.x:R}:{pos.y:R}:{pos.z:R}:") + Convert.ToBase64String(raw);
            return new Stack { Id=z.m_uid, Key=key, Kind=k, Units=data.m_stack };
        }

        private bool Safe(ZDO z)
        {
            if (z.HasOwner() && !z.IsOwner()) return false;
            var pos=z.GetPosition();
            foreach (var peer in ZNet.instance.GetPeers())
            {
                if (!peer.IsReady() || peer.m_characterID==ZDOID.None) return false;
                var player=ZDOMan.instance.GetZDO(peer.m_characterID);
                if (player==null || (player.GetPosition()-pos).sqrMagnitude<=10000) return false;
            }
            nearby.Clear();
            ZDOMan.instance.FindSectorObjects(ZoneSystem.GetZone(pos),new SimulationDistance(1,0,true),nearby,null);
            foreach (var other in nearby)
            {
                if (other==null || other==z || (other.GetPosition()-pos).sqrMagnitude>2500) continue;
                if (other.GetLong(ZDOVars.s_creator,0)!=0 || other.GetLong(ZDOVars.s_playerID,0)!=0) return false;
                var model=ZNetScene.instance.GetPrefab(other.GetPrefab());
                if (!model || model.GetComponent<Piece>() || model.GetComponent<CraftingStation>() ||
                    model.GetComponent<Container>() || model.GetComponent<TombStone>()) return false;
            }
            return true;
        }

        internal void Tick(float now)
        {
            if (now<retryAt || !ZNet.instance || !ZNet.instance.IsServer() || ZDOMan.instance==null || !ZNetScene.instance) return;
            try
            {
                var id=ZNet.instance.GetWorldUID();
                if (id==0) return;
                if (world!=id) Init(id);
                if (queue!=null)
                {
                    if (source=="auto" && (!enabled || ZNet.instance.GetPeers().Count!=0)) cursor=queue.Length;
                    if (cursor<queue.Length)
                    {
                        var entry=queue[cursor++];
                        if (Check(entry,out var z))
                        {
                            if (!z.HasOwner()) z.SetOwner(ZDOMan.GetSessionID());
                            if (z.IsOwner())
                            {
                                ZDOMan.instance.DestroyZDO(z);
                                pending.Add(entry);
                            }
                        }
                        return;
                    }
                    queue=null;
                    verifyAt=now+3;
                    if (pending.Count==0) Finish();
                    return;
                }
                if (pending.Count>0)
                {
                    if (now>=verifyAt) Finish();
                    return;
                }
                if (filter!=null)
                {
                    long began=Stopwatch.GetTimestamp();
                    while (candidates.Count<Limit && filter.MoveNext())
                    {
                        var entry=filter.Current;
                        if (Check(entry,out _)) candidates.Add(entry);
                        if (Stopwatch.GetTimestamp()-began>=Stopwatch.Frequency/1000) return;
                    }
                    filter.Dispose();
                    filter=null;
                    scanning=false;
                    scanAt=now+900;
                    ready=true;
                    if (enabled && autoDue && ZNet.instance.GetPeers().Count==0)
                    {
                        SetAuto(true);
                        token=null;
                        Run(SelectBatch(),"auto");
                    }
                    return;
                }
                if (!scanning && now>=scanAt)
                {
                    autoDue=enabled && DateTime.UtcNow.Ticks>=autoAt && ZNet.instance.GetPeers().Count==0;
                    kind=sector=0;
                    found.Clear();
                    ambiguous.Clear();
                    candidates.Clear();
                    scanning=true;
                }
                if (!scanning) return;
                long start=Stopwatch.GetTimestamp();
                do
                {
                    buffer.Clear();
                    bool last=ZDOMan.instance.GetAllZDOsWithPrefabIterative(Common[kind],buffer,ref sector);
                    foreach (var z in buffer)
                    {
                        var entry=Read(z,kind);
                        if (entry==null) continue;
                        if (found.TryGetValue(entry.Key,out var other))
                        {
                            if (other.Id!=entry.Id) ambiguous.Add(entry.Key);
                            continue;
                        }
                        long current=DateTime.UtcNow.Ticks;
                        entry.Since=ages.TryGetValue(entry.Key,out var seen) && seen<=current ? seen : current;
                        found.Add(entry.Key,entry);
                    }
                    if (last) { kind++; sector=0; }
                    if (kind==Common.Length) { CompleteScan(); break; }
                } while (Stopwatch.GetTimestamp()-start < Stopwatch.Frequency/1000);
            }
            catch (Exception e)
            {
                retryAt=now+60;
                filter=null;
                if (queue!=null) cursor=queue.Length;
                scanning=false;
                ready=false;
                token=null;
                AgentPlugin.Log?.LogWarning("Limpeza suspensa: "+e.Message);
            }
        }

        private void CompleteScan()
        {
            foreach (var key in ambiguous) found.Remove(key);
            var next=found.ToDictionary(x=>x.Key,x=>x.Value.Since);
            if (next.Count!=ages.Count || next.Any(x=>!ages.TryGetValue(x.Key,out var t)||t!=x.Value))
                Write(path+"seen.tsv",next.Select(x=>x.Value.ToString(CultureInfo.InvariantCulture)+"\t"+x.Key));
            ages=next;
            observed=ages.Count;
            long cutoff=DateTime.UtcNow.AddHours(-24).Ticks;
            filter=found.Values.Where(s=>s.Since<cutoff).GetEnumerator();
        }

        private bool Check(Stack stack,out ZDO z)
        {
            z=ZDOMan.instance.GetZDO(stack.Id);
            if (Read(z,stack.Kind)?.Key!=stack.Key || !ages.TryGetValue(stack.Key,out long since) ||
                since!=stack.Since || since>=DateTime.UtcNow.AddHours(-24).Ticks) return false;
            return Safe(z);
        }

        private Stack[] SelectBatch() => candidates.Where(s=>Check(s,out _)).Take(Limit).ToArray();

        private void SetAuto(bool value)
        {
            var due=value ? DateTime.UtcNow.AddHours(6).Ticks : 0;
            Write(path+"auto",new[]{due.ToString(CultureInfo.InvariantCulture)});
            enabled=value;
            autoAt=due;
        }

        private void Run(Stack[] selected,string mode)
        {
            source=mode;
            attempted=selected.Length;
            queue=selected;
            cursor=0;
        }

        private void Finish()
        {
            var removed=pending.Where(s=>ZDOMan.instance.GetZDO(s.Id)==null).ToArray();
            var record=string.Join("\t",DateTime.UtcNow.Ticks,source,removed.Length,removed.Sum(s=>s.Units),attempted-removed.Length);
            Write(path+"history.tsv",new[]{record}.Concat(history).Take(30));
            history.Insert(0,record);
            if (history.Count>30) history.RemoveAt(30);
            pending.Clear();
            AgentPlugin.Log?.LogInfo("Limpeza "+source+": "+removed.Length+" pilhas removidas, "+(attempted-removed.Length)+" ignoradas.");
        }

        internal CommandResult Execute(string command,string target)
        {
            if (world==0 || world!=ZNet.instance.GetWorldUID()) return Fail("Aguarde o carregamento do mundo.");
            string message;
            if (command=="cleanup_disable")
            {
                SetAuto(false);
                token=null;
                message="Limpeza automática desligada.";
            }
            else if (!ready || scanning || queue!=null || pending.Count!=0)
                return Fail("Conferência de itens em andamento. Atualize a prévia em instantes.");
            else if (command=="cleanup_preview")
            {
                batch=SelectBatch();
                token=Guid.NewGuid().ToString("N");
                expires=DateTime.UtcNow.AddMinutes(5);
                message="Prévia gerada. Nenhum item foi removido.";
            }
            else
            {
                if (token==null || token!=target || expires<=DateTime.UtcNow) return Fail("Prévia vencida ou substituída. Atualize antes de continuar.");
                token=null;
                if (command=="cleanup_enable")
                {
                    SetAuto(true);
                    message="Rotina ativada. A primeira execução será em pelo menos seis horas.";
                }
                else if (command=="cleanup_run" && batch.Length>0)
                {
                    Run(batch,"manual");
                    message="Lote enviado para conferência. Atualize o histórico em alguns segundos.";
                }
                else return Fail("Não há lote válido para remover.");
            }
            var j=new JsonWriter().BeginObject().Prop("world", ZNet.instance.GetWorldName()).Prop("enabled",enabled)
                .Prop("observed",observed).Prop("eligible",token==null ? 0 : batch.Length);
            if (token!=null) j.Prop("token",token).Prop("expires_at",expires.ToString("o"));
            j.Name("items").BeginArray();
            if (token!=null)
                foreach (var group in batch.GroupBy(s=>s.Kind))
                    j.BeginObject().Prop("name",Labels[group.Key]).Prop("stacks",group.Count()).Prop("units",group.Sum(s=>s.Units)).EndObject();
            j.EndArray().Name("history").BeginArray();
            foreach (var row in history)
            {
                var f=row.Split('\t');
                j.BeginObject().Prop("at",new DateTime(long.Parse(f[0]),DateTimeKind.Utc).ToString("o")).Prop("source",f[1])
                    .Prop("removed",int.Parse(f[2])).Prop("units",int.Parse(f[3])).Prop("skipped",int.Parse(f[4])).EndObject();
            }
            return new CommandResult { Ok=true,Message=message,DataJson=j.EndArray().EndObject().ToString() };
        }
        private static CommandResult Fail(string msg) => new CommandResult { Message=msg };
    }
}
