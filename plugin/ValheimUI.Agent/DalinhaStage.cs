using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace ValheimUI.Agent
{
    /// <summary>
    /// Server-owned, transient replicas. In l-1.0.32 ZDO.Created is a *local*
    /// scene flag, not part of ZDO.Serialize. Clients render the stock prefab,
    /// but no AI, procreation, hit processing or loot runs on the owning host.
    /// Nonpersistent ZDOs are skipped by ZDOMan.ReleaseNearbyZDOS.
    /// </summary>
    internal sealed class DalinhaStage : IDisposable
    {
        private const int Count = 20;
        private const float HenRadius = 3f, DancerRadius = 6f;
        private const float HenDegreesPerSecond = 30f;
        private readonly Vector3 center, forward;
        private readonly GameObject hen, flame, heart, dancer;
        private readonly List<ZDOID> flock = new List<ZDOID>(), troupe = new List<ZDOID>();
        private readonly ZDOID[] flames = new ZDOID[Count];
        private readonly GameObject[] rockets;
        private int launched, beat = -1;
        private float movedAt = -1f;
        private const int Dancers = 12;
        private readonly List<ZDOID> owned = new List<ZDOID>();

        private readonly float scale;
        private readonly int queenLevel = 1;
        private ZDOID queen;
        private readonly List<ZDO> localEffects = new List<ZDO>();
        private static readonly int PetHash = "fx_chicken_pet".GetStableHashCode();
        private float lastRefusal = -10f;
        internal bool Hit { get; private set; }
        private readonly DalinhaAttacks attacks = new DalinhaAttacks();

        private void RegisterWeapon(ItemDrop item)
        {
            if (!item || item.m_itemData?.m_shared == null || !item.m_itemData.IsWeapon()) return;
            attacks.Add(item.m_itemData.m_shared.m_attack);
            attacks.Add(item.m_itemData.m_shared.m_secondaryAttack);
        }

        internal void RecordTrigger(ZDOID actor, ZDOID selected, string trigger)
        {
            if (!disposed && actor == selected && queen != ZDOID.None &&
                attacks.Matches(trigger) && Live(queen) != null) Hit = true;
        }

        internal bool IsReplica(ZDO z) => troupe.Contains(z.m_uid) || flock.Contains(z.m_uid) || owned.Contains(z.m_uid);

        internal bool PettedBy(long peer, Vector3 player)
        {
            var bird = Live(queen);
            if (bird == null) return false;
            Vector3 point = bird.GetPosition();
            if ((player - point).sqrMagnitude > 25f) return false;
            // Vanilla Hen is not commandable. Petting creates a networked
            // effect at the bird, with an ID issued by the interacting client.
            localEffects.Clear();
            ZDOMan.instance.FindSectorObjects(ZoneSystem.GetZone(point),
                new SimulationDistance(1, 0, true), localEffects, null);
            foreach (var z in localEffects)
                if (z.GetPrefab() == PetHash && z.m_uid.UserID == peer && z.GetOwner() == peer &&
                    (z.GetPosition() - point).sqrMagnitude <= 0.36f) return true;
            return false;
        }

        internal void RecordHit(ZDOID victim, ZDOID attacker, ZDOID selected)
        {
            if (!disposed && queen != ZDOID.None && victim == queen && attacker == selected && Live(queen) != null)
                Hit = true;
        }

        internal void Reject(Vector3 player)
        {
            bool gesture = Time.realtimeSinceStartup - lastRefusal >= 2f;
            if (gesture) { lastRefusal = Time.realtimeSinceStartup; beat++; }
            foreach (var id in troupe)
            {
                var v = Live(id);
                if (v == null) continue;
                var direction = player - v.GetPosition();
                direction.y = 0;
                if (direction.sqrMagnitude > 0.01f) v.SetRotation(Quaternion.LookRotation(direction));
                if (!gesture) continue;
                v.Set(ZDOVars.s_emote, "nonono");
                v.Set(ZDOVars.s_emoteID, 500 + beat);
            }
        }

        private int lit, pulses;
        private float last = -1f;
        private bool disposed;

        public DalinhaStage(Vector3 center, Vector3 forward)
        {
            this.center = center;
            forward.y = 0;
            this.forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            hen = ZNetScene.instance.GetPrefab("Hen");
            flame = ZNetScene.instance.GetPrefab("vfx_Burning");
            if (!hen || !hen.GetComponent<ZNetView>() || !flame || !flame.GetComponent<ZNetView>())
                throw new InvalidOperationException("O servidor não tem os modelos de galinha e chama visual.");
            heart = Visual("fx_chicken_pet") ?? Visual("fx_hen_love") ?? Visual("vfx_boar_love");
            dancer = Visual("Player");
            if (!dancer || !dancer.GetComponent<Player>()) throw new InvalidOperationException("Modelo de dançarino indisponível.");
            RegisterWeapon(dancer.GetComponent<Player>().m_unarmedWeapon);
            if (ObjectDB.instance)
                foreach (var item in ObjectDB.instance.m_items)
                    if (item) RegisterWeapon(item.GetComponent<ItemDrop>());
            rockets = Array.ConvertAll(new[] { "Red", "Yellow", "Green", "Cyan", "Blue", "Purple", "White" },
                color => DalinhaWeather.Effect("vfx_Firework_Rocket_" + color, "vfx_Firework_Rocket_Yellow"));
            var sync = hen.GetComponent<ZSyncTransform>();
            scale = hen.GetComponent<ZNetView>().m_syncInitialScale || (sync && sync.m_syncScale) ? 8f : 1f;
            if (scale == 1f)
            {
                // Vanilla clients may ignore explicit scale, but they apply
                // the visual setup of a creature's native level on creation.
                var levels = hen.GetComponentInChildren<LevelEffects>(true)?.m_levelSetups;
                for (int i = 0; levels != null && i < levels.Count; ++i)
                {
                    if (levels[i] == null || levels[i].m_scale <= scale) continue;
                    scale = levels[i].m_scale;
                    queenLevel = i + 2;
                }
                AgentPlugin.Log?.LogWarning("Dalinha: escala nativa de Hen " + scale + "x.");
            }
            if (!heart) AgentPlugin.Log?.LogWarning("No networked hen pet effect. Using the bow animation only.");
        }

        private static GameObject Visual(string name)
        {
            var prefab = ZNetScene.instance.GetPrefab(name);
            return prefab && prefab.GetComponent<ZNetView>() ? prefab : null;
        }

        internal static ZDO Spawn(GameObject prefab, Vector3 position, Quaternion rotation, List<ZDOID> owned)
        {
            var view = prefab.GetComponent<ZNetView>();
            if (!view || !ZNet.instance.IsServer() || ZNetScene.instance.GetPrefab(prefab.name) != prefab)
                throw new InvalidOperationException("Modelo de rede indisponível.");
            int hash = ZNetScene.instance.GetPrefabHash(prefab);
            var z = ZDOMan.instance.CreateNewZDO(position, hash);
            owned.Add(z.m_uid);
            z.Created = true;
            z.Persistent = false;
            z.SetType(view.m_type);
            z.SetPrefab(hash);
            z.SetRotation(rotation);
            return z;
        }

        internal static void Clear(List<ZDOID> owned)
        {
            // Look up by ID, never by reference (ZDOPool can recycle objects).
            if (ZDOMan.instance != null)
            {
                foreach (var id in owned)
                {
                    var z = ZDOMan.instance.GetZDO(id);
                    if (z == null || !z.IsValid()) continue;
                    if (!z.IsOwner()) z.SetOwner(ZNet.GetUID());
                    ZDOMan.instance.DestroyZDO(z);
                }
            }
            owned.Clear();
        }

        private Vector3 Ground(Vector3 p)
        {
            if (ZoneSystem.instance.GetGroundHeight(p, out float y) && Mathf.Abs(y - center.y) < 2f)
                p.y = y;
            return p;
        }

        private ZDO Bird(Vector3 p, Vector3 direction)
        {
            var z = Spawn(hen, p, Quaternion.LookRotation(direction), owned);
            z.Set(ZDOVars.s_tamed, true);
            return z;
        }

        internal static ZDO Live(ZDOID id)
        {
            if (id == ZDOID.None) return null;
            var z = ZDOMan.instance.GetZDO(id);
            return z != null && z.IsValid() && z.IsOwner() ? z : null;
        }

        // No connection, identity, inventory or persistent character. Only the
        // vanilla remote player's appearance and animation state are replicated.
        private void Viking(Vector3 pos, Quaternion rotation)
        {
            DressDancer(Spawn(dancer, pos, rotation, troupe));
        }

        internal static void DressDancer(ZDO z)
        {
            z.Set(ZDOVars.s_modelIndex, 0);
            z.Set(ZDOVars.s_noHair, true);
            z.Set(ZDOVars.s_beardItem, "Beard26".GetStableHashCode());
            z.Set(ZDOVars.s_hairColor, new Vector3(0.15f, 0.07f, 0.035f));
            z.Set(ZDOVars.s_skinColor, new Vector3(1f, 0.86f, 0.76f));
            z.Set(ZDOVars.s_rightItem, "Sparkler".GetStableHashCode());
            z.Set(ZDOVars.s_rightItemQuality, 1);
            z.Set(ZDOVars.s_emoteOneshot, true);
        }

        public void Animate(float t)
        {
            if (disposed || t < 25f || t >= 84f || t - movedAt < 0.099f) return;
            movedAt = t;
            float elapsed = t - 25f;
            if (t < 50f)
            {
                for (int i = 0; i < Count; i++)
                {
                    var radial = Quaternion.Euler(0, i * 360f / Count + elapsed * HenDegreesPerSecond, 0) * forward;
                    var pos = Ground(center + HenRadius * radial);
                    var facing = Quaternion.LookRotation(Vector3.Cross(Vector3.up, radial));
                    if (flock.Count == i)
                    {
                        var bird = Spawn(hen, pos, facing, flock);
                        bird.Set(ZDOVars.s_tamed, true);
                        // ZSyncAnimation's replicated float key on l-1.0.32.
                        bird.Set(unchecked(438569 + ZSyncAnimation.GetHash("forward_speed")), HenRadius * HenDegreesPerSecond * Mathf.Deg2Rad);
                    }
                    var b = Live(flock[i]);
                    if (b == null) continue;
                    b.SetPosition(pos);
                    b.SetRotation(facing);
                    var fire = Live(flames[i]);
                    fire?.SetPosition(pos + Vector3.up * 0.15f);
                }
            }

            // Freeze the angle during the audience with Dalinha. Resume at
            // that exact angle without a discontinuity after the pardon.
            float moving = Mathf.Min(elapsed, 25f) + Mathf.Max(t - 76f, 0f);
            bool kneeling = t >= 50f && t < 76f;
            int next = kneeling ? 100 + (int)((t - 50f) / 5f) :
                t >= 76f ? 200 + (int)((t - 76f) / 5f) : (int)(elapsed / 5f);
            for (int i = 0; i < Dancers; i++)
            {
                var radial = Quaternion.Euler(0, i * 360f / Dancers - moving * 12f, 0) * forward;
                var pos = Ground(center + DancerRadius * radial);
                var facing = Quaternion.LookRotation(-radial);
                if (troupe.Count == i) Viking(pos, facing);
                var v = Live(troupe[i]);
                if (v == null) continue;
                v.SetPosition(pos);
                v.SetRotation(facing);
                if (beat == next) continue;
                v.Set(ZDOVars.s_emote, kneeling ? "kneel" : "dance");
                v.Set(ZDOVars.s_emoteID, next + 1);
            }
            beat = next;
        }

        public void Render(float seconds)
        {
            if (disposed || seconds <= last) return;
            Animate(seconds);
            if (seconds >= 42f && seconds < 50f)
            {
                while (lit < Count && seconds >= 42f + lit * 0.35f)
                {
                    var b = Live(flock[lit]);
                    if (b != null) flames[lit] = Spawn(flame, b.GetPosition() + Vector3.up * 0.15f,
                        Quaternion.identity, owned).m_uid;
                    lit++;
                }
            }
            if (last < 50f && seconds >= 50f) { Clear(flock); Clear(owned); }
            if (seconds >= 53f && seconds < 84f)
            {
                float approach = Mathf.SmoothStep(0f, 1f, (seconds - 60f) / 8f);
                var position = Ground(center + forward * Mathf.Lerp(4.5f, 1.8f, approach));
                if (last < 53f)
                {
                    var z = Bird(position, -forward);
                    queen = z.m_uid;
                    z.Set(ZDOVars.s_tamedName, "Dalinha");
                    z.Set("eds_queen24".GetStableHashCode(), 1);
                    if (queenLevel > 1) z.Set(ZDOVars.s_level, queenLevel);
                    else if (scale > 1f) z.Set(ZDOVars.s_scaleHash, hen.transform.localScale * scale);
                }
                var bird = ZDOMan.instance.GetZDO(queen);
                if (bird != null && bird.IsOwner())
                {
                    bird.SetPosition(position);
                    float bow = Mathf.Sin(Mathf.Clamp01((seconds - 68f) / 4f) * Mathf.PI);
                    bird.SetRotation(Quaternion.LookRotation(-forward) * Quaternion.Euler(18f * bow, 0f, 0f));
                    if (heart && seconds >= 68f + pulses && seconds < 73f)
                    {
                        Spawn(heart, position + Vector3.up * (0.55f * scale + 0.25f), Quaternion.identity, owned);
                        ++pulses;
                    }
                }
            }
            while (launched < rockets.Length && seconds >= 78f + launched * 0.8f && seconds < 84f)
            {
                int i = launched++;
                if (!rockets[i] || seconds > 79f + i * 0.8f) continue;
                var direction = Quaternion.Euler(0, i * 360f / rockets.Length, 0) * forward;
                Spawn(rockets[i], Ground(center + direction * 7.5f) + Vector3.up * 1.5f, Quaternion.identity, owned);
            }
            if (last < 84f && seconds >= 84f) Clear(troupe);
            last = seconds;
        }

        public void Dispose()
        {
            disposed = true;
            Clear(flock);
            Clear(troupe);
            Clear(owned);
        }
    }

    internal sealed partial class DalinhaServer
    {
        // Observe attacks and hits before vanilla routing looks for a local
        // GameObject (the temporary hen only has a server-owned ZDO).
        [HarmonyPatch(typeof(ZRoutedRpc), "RPC_RoutedRPC")]
        private static class HitObserver
        {
            private static readonly int Trigger = "SetTrigger".GetStableHashCode();
            private static readonly int Damage = "RPC_Damage".GetStableHashCode();
            [HarmonyPrefix]
            private static void Prefix(ZRpc rpc, ZPackage pkg)
            {
                var server = AgentPlugin.Instance?.Dalinha;
                if (server?.stage == null || server.rejectedAt >= 0 || server.target?.Peer.m_rpc != rpc) return;
                int pos = pkg.GetPos();
                try
                {
                    pkg.ReadLong(); // message ID
                    if (pkg.ReadLong() != server.target.Peer.m_uid) return;
                    long destination = pkg.ReadLong();
                    if (destination != ZNet.GetUID() && destination != ZRoutedRpc.Everybody) return;
                    var victim = pkg.ReadZDOID();
                    if (victim == ZDOID.None) return;
                    int method = pkg.ReadInt();
                    if (method == Trigger && victim == server.target.Character)
                    {
                        server.stage.RecordTrigger(victim, server.target.Character, pkg.ReadPackage().ReadString());
                        return;
                    }
                    if (method != Damage) return;
                    var parameters = pkg.ReadPackage();
                    var hit = new HitData();
                    hit.Deserialize(ref parameters);
                    if (hit.GetTotalDamage() > 0)
                        server.stage.RecordHit(victim, hit.m_attacker, server.target.Character);
                }
                catch (Exception) { /* A malformed or unknown packet cannot establish a hit. */ }
                finally { pkg.SetPos(pos); }
            }
        }

        // Move at 10 Hz without increasing the cost of game-state captures.
        internal void Animate(float now)
        {
            if (stage == null || phase != ValheimUI.Dalinha.Protocol.Ritual) return;
            if (rejectedAt >= 0) return;
            try { stage.Animate(forgiven ? now - since : Math.Min(now - since, ApproachEnd - 0.01f)); }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning("Dalinha: " + e.Message);
                BeginReturn(ValheimUI.Dalinha.Protocol.Failed, now);
            }
        }
    }
}
