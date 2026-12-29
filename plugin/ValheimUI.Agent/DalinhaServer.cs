using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    // Main thread only. Use stock client messages and observe the replicated
    // character after a move: sending the RPC alone does not confirm arrival.
    internal sealed partial class DalinhaServer : IDisposable
    {
        private sealed class Session
        {
            public ZNetPeer Peer;
            public float RevengeAt = -1;
            public string RevengePath;
            public ZDOID Character;
            public string Token = Guid.NewGuid().ToString("N");
            public string Host => Peer.m_socket.GetHostName();
            public long Player => Data?.GetLong(ZDOVars.s_playerID, 0) ?? 0;
            public ZDO Data => Peer.m_characterID == Character && Peer.IsReady() && Peer.m_rpc.IsConnected()
                ? ZDOMan.instance.GetZDO(Character) : null;
        }

        private readonly List<Session> sessions = new List<Session>();
        private readonly List<ZDO> nearby = new List<ZDO>();
        private long world;
        private string run, name, phase = Idle, detail, result;
        private float since, last, sent, arrived;
        private Vector3 temple, center;
        private DalinhaReturn origin;
        private DalinhaWeather weather;
        private DalinhaStage stage;
        private Session target;
        private bool retry, warned, strikeChecked;
        private const string CombatWait = "Aguardando o fim do combate. Raio de segurança de 25 m.";
        private float movingSince = -1f;
        private string returnReason;
        private bool forgiven, petObserved;
        private float petDeadline, rejectedAt;
        private const float ApproachEnd = 68f;

        private void ScanNearby(Vector3 point)
        {
            nearby.Clear();
            ZDOMan.instance.FindSectorObjects(ZoneSystem.GetZone(point),
                new SimulationDistance(1, 0, true), nearby, null);
        }

        private bool Danger(Vector3 point)
        {
            ScanNearby(point);
            return nearby.Any(z => z.GetBool(ZDOVars.s_alert) && Near(z.GetPosition(), point, 25));
        }

        private static bool Near(Vector3 a, Vector3 b, float radius) => (a-b).sqrMagnitude < radius*radius;
        private static bool Dead(ZDO z) => z.GetBool(ZDOVars.s_dead) || z.GetFloat(ZDOVars.s_health, 1) <= 0;
        private static bool Attached(ZDO z) => z.GetBool(ZDOVars.s_inBed)
            || z.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) != ZDOID.None;
        private static bool Moving(ZDO z) => z.GetVec3(ZDOVars.s_velHash, Vector3.zero).sqrMagnitude > 1f;
        private bool Unsafe(ZDO z) => z == null || Dead(z) || Attached(z) || z.GetPosition().y > 3000
            || Danger(z.GetPosition());

        public CommandResult Execute(string verb, string id, string sceneId = null)
        {
            if (!IsId(id) || world == 0 || ZNet.instance.GetWorldUID() != world)
                return Error("Mundo ou identificador inválido.");
            var now = Time.realtimeSinceStartup;
            if (verb == "dalinha_abort")
            {
                if (id != run || (!Active(phase) && phase != Recovery)) return Error("Julgamento expirado.");
                if (phase == Recovery)
                {
                    if (!Resume(now, true)) return Error("Aguarde o mesmo personagem voltar às pedras em segurança.");
                }
                else if (phase != Returning) BeginReturn(Aborted, now);
                return new CommandResult { Ok = true, Message = "Cancelamento solicitado." };
            }
            string biome = "all";
            if (verb == "encounter" && sceneId != null && sceneId.StartsWith("fish:", StringComparison.Ordinal))
            {
                biome = sceneId.Substring(5);
                if (!FishRain.Known(biome)) return Error("Bioma inválido.");
                sceneId = "fish";
            }
            if (verb == "dalinha") sceneId = "dalinha";
            else if (verb != "encounter" || sceneId == "dalinha") return Error("Evento inválido.");
            if (settings == null || !settings.Enabled(sceneId)) return Error("Evento desabilitado ou desconhecido.");
            if (Active(phase) || phase == Recovery) return Error("Já existe uma convocação pendente.");
            var selected = sessions.FirstOrDefault(s => s.Token == id);
            if (selected == null || !ZNet.instance.GetPeers().Contains(selected.Peer)
                || selected.Player == 0 || string.IsNullOrEmpty(selected.Host)) return Error("Sessão expirada.");
            var player = selected.Data;
            if (player == null || Dead(player) || Attached(player) || player.GetPosition().y > 3000)
                return Error("O jogador precisa estar vivo e em terra firme.");
            bool travel = sceneId == "dalinha" || sceneId == "trial";
            bool clear = AreaClear(player, sceneId == "dalinha" ? 25 : 30);
            if (!clear && sceneId != "dalinha") return Error("Há perigo próximo. Aguarde o fim do combate.");
            if (travel && (!ZoneSystem.instance.GetLocationIcon("StartTemple", out temple) || (clear && Danger(temple))))
                return Error("Pedras iniciais indisponíveis ou em perigo.");
            eventId = sceneId;
            rain = sceneId == "fish" ? FishRain.Manual(biome, settings) : null;
            trialArrived = false;
            weather = clear && sceneId == "dalinha" ? new DalinhaWeather() : null;
            target = selected;
            target.Token = null;
            name = DisplayName(target.Peer.m_playerName);
            run = Guid.NewGuid().ToString("N");
            movingSince = -1f;
            warned = strikeChecked = false;
            returnReason = null;
            forgiven = petObserved = false;
            petDeadline = rejectedAt = -1f;
            phase = Preparing;
            since = now;
            last = -1;
            detail = clear ? null : CombatWait;
            return new CommandResult { Ok = true, Message = detail ?? "Convocação enviada." };
        }

        private static CommandResult Error(string why) => new CommandResult { Message = why };
        private void Say(string message) => ZRoutedRpc.instance.InvokeRoutedRPC(target.Peer.m_uid,
            "ShowMessage", (int)MessageHud.MessageType.Center, message);

        // One-shot client animation only. Never take ownership, block input
        // or let a failed cosmetic RPC interrupt the return trip.
        private void React(string emote)
        {
            try
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(target.Peer.m_uid, target.Character,
                    "SetTrigger", "emote_" + emote);
            }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning("Dalinha emote " + emote + ": " + e.Message);
            }
        }

        private void Move(Vector3 point, float yaw, float now)
        {
            sent = now;
            arrived = -1;
            ZRoutedRpc.instance.InvokeRoutedRPC(target.Peer.m_uid, "RPC_TeleportPlayer",
                point, Quaternion.Euler(0, yaw, 0), true);
        }

        // Alert flags alone miss nearby enemies that haven't noticed the player.
        // Passive wildlife and non-hostile Dvergr do not block the countdown.
        private bool AreaClear(ZDO player, float radius = 25)
        {
            var point = player.GetPosition();
            if (ZNetScene.instance == null) return false;
            ScanNearby(point);
            foreach (var z in nearby)
            {
                if (!Near(z.GetPosition(), point, radius) || Dead(z) || (scene != null && scene.IsReplica(z)) || (stage != null && stage.IsReplica(z))) continue;
                if (z == player)
                {
                    if (z.GetBool(ZDOVars.s_alert)) return false;
                    continue;
                }
                if (z.GetLong(ZDOVars.s_playerID, 0) != 0)
                {
                    if (z.GetBool(ZDOVars.s_pvp) || player.GetBool(ZDOVars.s_pvp)) return false;
                    continue;
                }
                if (z.GetBool(ZDOVars.s_tamed)) continue;
                var model = ZNetScene.instance.GetPrefab(z.GetPrefab());
                if (model == null) return false;
                var character = model.GetComponent<Character>();
                if (character == null || model.GetComponent<AnimalAI>() != null) continue;
                if (character.m_faction == Character.Faction.Dverger && !z.GetBool(ZDOVars.s_aggravated)
                    && !z.GetBool(ZDOVars.s_alert)) continue;
                return false;
            }
            return true;
        }

        private void TryStrike(ZDO z)
        {
            strikeChecked = true; // Never retry an uncertain damage delivery.
            float hp = z.GetFloat(ZDOVars.s_health, 0);
            if (!(hp > 1f) || float.IsInfinity(hp) ||
                target.Data != z || z.GetOwner() != target.Peer.m_uid || !AreaClear(z))
            {
                detail = "Raio dispensado por segurança.";
            }
            else if (!weather.Strike(z.GetPosition()))
            {
                detail = "Raio indisponível.";
            }
            else
            {
                // Visual lightning only. Generic single-target damage avoids wet
                // lightning multipliers, status effects, splash and structure damage.
                var hit = new HitData { m_point = z.GetPosition() };
                // The player owns health. Concurrent damage can make this fatal.
                hit.m_damage.m_damage = hp - 1f;
                ZRoutedRpc.instance.InvokeRoutedRPC(target.Peer.m_uid, target.Character, "RPC_Damage", hit);
                detail = "Raio enviado para deixar 1 HP.";
            }
            AgentPlugin.Log?.LogInfo("Dalinha: " + detail);
        }

        // Movement can trigger a penalty, but never changes the travel deadline.
        private void ObserveMovement(ZDO z, float now)
        {
            if (strikeChecked) return;
            if (!Moving(z))
            {
                movingSince = -1f;
                return;
            }
            if (movingSince < 0f) movingSince = now;
            float duration = now - movingSince;
            if (!warned && duration >= 5f)
            {
                warned = true;
                Say("Você ousa desafiar Odin?");
            }
            else if (warned && duration >= 10f) TryStrike(z);
        }

        private void Depart(ZDO z, float now)
        {
            // Recheck the destination before committing the return point.
            if (Danger(temple)) { Finish(Aborted, "Há perigo nas pedras iniciais."); return; }
            if (target.Player == 0) { Finish(Aborted, "Personagem indisponível para a viagem."); return; }
            if (z.GetPosition().y > 3000) { Finish(Aborted, "Personagem fora da área de viagem."); return; }
            detail = null;
            var record = new DalinhaReturn { Run = run, Host = target.Host, Player = target.Player,
                Point = z.GetPosition(), Yaw = z.GetRotation().eulerAngles.y, Created = DateTime.UtcNow };
            record.Save(world);
            origin = record;
            phase = Travelling;
            AgentPlugin.Log?.LogInfo("Dalinha: origem salva, solicitando teleporte para as pedras.");
            Move(temple + Vector3.up * 2f, origin.Yaw, now);
        }

        private void BeginReturn(string status, float now, string reason = null)
        {
            Dispose();
            if (origin == null) { Finish(status, reason); return; }
            result = status;
            returnReason = reason;
            if (reason != null) AgentPlugin.Log?.LogInfo("Dalinha: " + reason);
            phase = Returning;
            since = now;
            arrived = -1;
            retry = true;
        }

        private void WaitForRecovery(bool automatic)
        {
            Dispose();
            if (origin == null) { Finish(Aborted); return; }
            phase = Recovery;
            retry = automatic;
            detail = "Retorno pendente. Confira o personagem e o local antes de tentar novamente.";
        }

        private bool Resume(float now, bool manual)
        {
            if (origin == null || (!manual && (!retry || !origin.Recent))) return false;
            var matched = sessions.FirstOrDefault(s => s.Player == origin.Player && s.Host == origin.Host);
            if (matched == null || !ZoneSystem.instance.GetLocationIcon("StartTemple", out temple)) return false;
            var z = matched.Data;
            if (z == null || Dead(z)) return false;
            if (Near(z.GetPosition(), origin.Point, 2)) { Finish(Aborted); return true; }
            if (Unsafe(z) || !Near(z.GetPosition(), temple, 24) || Danger(origin.Point)) return false;
            target = matched;
            name = DisplayName(matched.Peer.m_playerName);
            detail = null;
            sent = now;
            BeginReturn(Aborted, now);
            return true;
        }

        private void Finish(string status, string reason = null)
        {
            Dispose();
            origin?.Clear(world);
            origin = null;
            if (target != null) target.Token = Guid.NewGuid().ToString("N");
            target = null;
            phase = status;
            detail = reason ?? (status == Completed ? "Retorno confirmado." :
                status == Failed ? "O julgamento foi interrompido." : "Julgamento cancelado.");
            AgentPlugin.Log?.LogInfo("Dalinha: " + detail);
        }

        private void Reject(ZDO z, float now, bool attack)
        {
            rejectedAt = now;
            MarkCurse();
            stage.Reject(z.GetPosition());
            Say(attack ? "Você atacou! Dalinha amaldiçoa você!" : "Dalinha amaldiçoa você por negar o carinho!");
            TryStrike(z);
            detail = "Maldição. " + detail;
        }

        // Hold the visual clock just before the first scripted hearts. Only
        // the selected character can unlock the remaining choreography.
        private bool AwaitVerdict(ZDO z, float now, ref float t)
        {
            if (rejectedAt >= 0)
            {
                if (now - rejectedAt >= 6f)
                    BeginReturn(Completed, now, "Maldição. Retorno confirmado.");
                else stage.Reject(z.GetPosition());
                return true;
            }
            if (stage.Hit)
            {
                Reject(z, now, true);
                return true;
            }
            if (forgiven || t < 53f) return false;
            petObserved |= stage.PettedBy(target.Peer.m_uid, z.GetPosition());
            if (t < ApproachEnd) return false;
            if (petObserved)
            {
                Pardon();
                forgiven = true;
                since = now - ApproachEnd;
                t = ApproachEnd;
                detail = "Carinho recebido.";
                return false;
            }
            if (petDeadline < 0)
            {
                petDeadline = now + 20f;
                Say("Faça carinho em Dalinha em 20 segundos. Não ataque, nem no ar!");
            }
            if (now >= petDeadline)
            {
                Reject(z, now, false);
                return true;
            }
            detail = "Aguardando carinho em Dalinha (" + (int)Math.Ceiling(petDeadline - now) + " s).";
            t = ApproachEnd - 0.01f;
            return false;
        }

        private void Advance(float now)
        {
            if (phase == Recovery) { Resume(now, false); return; }
            if (!Active(phase)) return;
            var z = target.Data;
            if (!sessions.Contains(target) || z == null) { WaitForRecovery(true); return; }
            if (Dead(z)) { Finish(Failed); return; }
            var pos = z.GetPosition();
            float t = now - since;
            if (phase == Returning)
            {
                if (t > 45) { WaitForRecovery(false); return; }
                if (now - sent < 5) return;
                if (Near(pos, origin.Point, 2))
                {
                    if (arrived < 0) arrived = now;
                    if (now - arrived < 2) return;
                    if (eventId == "dalinha" && rejectedAt >= 0)
                        Say("Odin se envergonha de você,\nDalinha jamais esquecerá");
                    else if (eventId == "dalinha" && result == Completed)
                    {
                        React("shrug");
                        Say("Ninguém vai acreditar em você.");
                    }
                    Finish(result, returnReason);
                }
                else if (retry && (Near(pos, temple, 24) || (eventId == "trial" && trialArrived && Near(pos, center, 32))) && !Attached(z) && !Danger(origin.Point))
                {
                    retry = false;
                    Move(origin.Point, origin.Yaw, now);
                }
                else arrived = -1;
                return;
            }
            if (eventId != "dalinha" && phase != Travelling)
            {
                AdvanceEncounter(z, now);
                return;
            }
            if (phase == Travelling)
            {
                weather?.Transit(pos);
                if (now - sent > 40) { BeginReturn(Failed, now, "O jogo não confirmou a chegada às pedras em 40 s."); return; }
                if (now - sent < 5 || !Near(pos, temple, 8)) { arrived = -1; return; }
                if (arrived < 0) arrived = now;
                if (now - arrived < 2) return;
                if (Danger(pos)) { BeginReturn(Aborted, now, "Há perigo na chegada às pedras."); return; }
                center = pos;
                if (eventId == "trial")
                {
                    trialArrived = true;
                    if (!AreaClear(z, 30)) { BeginReturn(Aborted, now, "Há perigo nas pedras."); return; }
                    StartScene(z, now);
                    return;
                }
                stage = new DalinhaStage(center, z.GetRotation() * Vector3.forward);
                string participant = CursePath(origin.Host, origin.Player);
                if (!roster.ContainsKey(participant)) RecordVerdict(participant, name, "unresolved");
                phase = Ritual;
                since = now - 25;
                t = 25;
                React("nonono");
            }
            if (phase == Preparing)
            {
                if (Attached(z)) { Finish(Aborted, "Jogador vinculado a um objeto ou deitado."); return; }
                if (!AreaClear(z))
                {
                    if (weather != null)
                    {
                        Dispose();
                        // Replay the stop warning, never an already delivered strike.
                        last = Math.Min(last, 17f);
                        movingSince = -1f;
                        warned = false;
                        detail = CombatWait;
                        AgentPlugin.Log?.LogInfo("Dalinha: " + detail);
                    }
                    return;
                }
                if (weather == null)
                {
                    if (Danger(temple)) { Finish(Aborted, "Há perigo nas pedras iniciais."); return; }
                    weather = new DalinhaWeather();
                    t = Math.Max(0f, last);
                    since = now - t;
                    detail = null;
                    AgentPlugin.Log?.LogInfo("Dalinha: área livre, preparação retomada.");
                }
            }
            if (phase == Ritual)
            {
                if (!Near(pos, center, 14)) { BeginReturn(Aborted, now, "Jogador saiu do círculo de 14 m."); return; }
                if (Attached(z)) { BeginReturn(Aborted, now, "Jogador vinculado a um objeto ou deitado."); return; }
                if (Danger(pos)) { BeginReturn(Aborted, now, "Há perigo na área do ritual."); return; }
                if (AwaitVerdict(z, now, ref t)) return;
            }
            // Keep the weather timeline aligned with arrival during a delayed departure.
            weather.Render(phase == Preparing ? Math.Min(t, 20f) : t, pos);
            stage?.Render(t);
            if (last < 5 && t >= 5 && t < 10) React("cower");
            if (last < 10 && t >= 10) Say("Odin está descontente com suas ações.");
            if (last < 15 && t >= 15) Say(name + ", seu julgamento chegou.");
            if (phase == Preparing && last < 18 && t >= 18) Say("Quem se mover mama o Bonemass.");
            if (last < 38 && t >= 38) Say("Você deve dançar para cumprir sua pena.");
            if (last < 42 && t >= 42 && t < 50) React("despair");
            if (last < 50 && t >= 50 && t < 53) Say("Dalinha se aproxima…");
            if (last < 53 && t >= 53 && t < 60) React("kneel");
            if (last < 68 && t >= 68 && t < 72) React("blowkiss");
            if (last < 72 && t >= 72 && t < 76) React("bow");
            if (last < 72 && t >= 72)
            {
                detail = "Dalinha perdoa você.";
                Say(detail);
            }
            last = t;
            if (phase == Preparing && t >= 31f) Depart(z, now);
            else if (phase == Preparing && t >= 20f) ObserveMovement(z, now);
            else if (phase == Ritual && t >= 87) BeginReturn(Completed, now);
        }

        public void Refresh(StateSnapshot snapshot, float now)
        {
            if (!snapshot.Ready || snapshot.WorldUID == 0 || ZNet.instance == null || !ZNet.instance.IsServer()) return;
            if (world != snapshot.WorldUID)
            {
                Dispose();
                sessions.Clear();
                origin = DalinhaReturn.Load(snapshot.WorldUID);
                settings = EncounterSettings.Load(snapshot.WorldUID);
                ResetEncounters();
                world = snapshot.WorldUID;
                LoadRoster();
                rejectedAt = HasCurseForTrip() ? now : -1f;
                run = origin?.Run;
                name = detail = null;
                target = null;
                phase = Idle;
                if (origin != null) WaitForRecovery(true);
            }
            var peers = ZNet.instance.GetPeers();
            sessions.RemoveAll(s => !peers.Contains(s.Peer) || s.Character != s.Peer.m_characterID);
            foreach (var peer in peers)
            {
                if (peer == null || !peer.IsReady() || peer.m_characterID == ZDOID.None) continue;
                var session = sessions.FirstOrDefault(s => s.Peer == peer);
                if (session == null)
                {
                    session = new Session { Peer = peer, Character = peer.m_characterID };
                    sessions.Add(session);
                }
            }
            foreach (var session in sessions) CheckRevenge(session, now);
            try { UpdateEncounters(now); }
            catch (Exception ex) { AgentPlugin.Log?.LogWarning("Eventos: " + ex.Message); }
            try { Advance(now); }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning("Dalinha interrompida: " + e.Message);
                if (phase == Returning || phase == Recovery) WaitForRecovery(false);
                else BeginReturn(Failed, now);
            }
            foreach (var session in sessions)
            {
                var p = snapshot.Players.FirstOrDefault(v => v.Uid == session.Peer.m_uid && v.CharacterId == session.Character.ToString());
                if (p != null && session.Player != 0 && !Dead(session.Data)) p.DalinhaToken = session.Token;
            }
            var w = new JsonWriter();
            w.BeginObject();
            w.Prop("phase", phase);
            w.Prop("event", eventId);
            w.Prop("settings", settings.Csv);
            WriteRoster(w);
            if (run != null) w.Prop("run_id", run);
            if (name != null) w.Prop("target_name", name);
            if (detail != null) w.Prop("detail", detail);
            w.EndObject();
            snapshot.DalinhaJson = w.ToString();
        }

        public void Dispose()
        {
            try { ClearScene(); }
            finally { ClearDalinha(); }
        }

        private void ClearDalinha()
        {
            try { stage?.Dispose(); }
            finally { weather?.Dispose(); }
            stage = null;
            weather = null;
        }
    }
}
