using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ValheimUI.Agent
{
    // EnvMan.SetForceEnvironment changes only the local environment of the
    // process calling it. Project a stock boss environment and transient VFX
    // to clients, without starting or saving a raid on the server.
    internal sealed class DalinhaWeather : IDisposable
    {
        private static readonly HashSet<string> Allowed = new HashSet<string>
        {
            "Transform", "ZNetView", "ZSyncTransform", "ParticleSystem", "ParticleSystemRenderer",
            "Light", "LightFlicker", "LightLod", "ZSFX", "AudioSource", "TimedDestruction", "CamShaker"
        };

        private static readonly float[] Strikes = { 5, 13, 18, 28, 39, 46, 50, 59, 69, 74 };
        private readonly List<ZDOID> fog = new List<ZDOID>();
        private readonly List<ZDOID> clouds = new List<ZDOID>();
        private readonly List<ZDOID> bolt = new List<ZDOID>();
        private readonly List<ZDOID> quake = new List<ZDOID>();
        private readonly GameObject mist = Effect("vfx_swamp_mist", "vfx_darkland_groundfog");
        private readonly GameObject cloud = Effect("vfx_ocean_clouds", "vfx_edge_clouds");
        private readonly GameObject lightning = Effect("fx_JotunWitch_LightningBolt_Trigger", "fx_Lightning");
        private readonly GameObject thunder = Effect("sfx_staffthunderblood_thunder", "sfx_staff_lightning_fire");
        private readonly GameObject tremor = Effect("vfx_seekerbrute_groundslam", "vfx_gdking_stomp", "fx_eikthyr_stomp");
        private readonly GameObject rumble = Effect("sfx_rock_wall_crumble", "sfx_gdking_stomp");
        private Vector3 anchor;
        private float previous = -1f, clearBoltAt;
        private bool disposed;
        private static DalinhaWeather projected;
        private RandomEvent boss;
        private Vector3 eventCenter;
        private float eventTime, updated;
        private bool attempted;

        // Resolve names through the installed boss prefabs. A client's own
        // SpawnSystem reads the active event, so never project a raid with
        // spawners even if no monsters would be spawned by the server.
        private static RandomEvent SelectBoss(RandEventSystem system)
        {
            RandomEvent best = null;
            int score = -1;
            foreach (string prefab in new[] { "Eikthyr", "gd_king", "Bonemass", "Dragon", "GoblinKing", "SeekerQueen", "Fader" })
            {
                var model = ZNetScene.instance.GetPrefab(prefab);
                var creature = model ? model.GetComponent<Character>() : null;
                if (!creature || string.IsNullOrEmpty(creature.m_bossEvent)) continue;
                var entry = system.m_events.Find(e => e != null && e.m_enabled && e.m_name == creature.m_bossEvent);
                if (entry == null || entry.m_random || entry.m_spawn == null || entry.m_spawn.Count != 0
                    || string.IsNullOrEmpty(entry.m_forceEnvironment) || entry.m_eventRange <= 0f
                    || (entry.m_biome & Heightmap.Biome.Meadows) == 0) continue;
                var env = EnvMan.instance.m_environments.Find(e => e.m_name == entry.m_forceEnvironment);
                if (env == null || env.m_isFreezing || env.m_isFreezingAtNight) continue;
                int rank = (env.m_isWet ? 2 : 0) + (env.m_rainCloudAlpha > 0.1f ? 1 : 0);
                if (rank <= score) continue;
                best = entry;
                score = rank;
            }
            AgentPlugin.Log?.LogInfo(best == null ? "Dalinha: no safe boss environment. Using particles only."
                : "Dalinha: " + best.m_name + " / " + best.m_forceEnvironment + ", wet=" + (score >= 2));
            return best;
        }

        private void Project(float seconds, Vector3 position)
        {
            var system = RandEventSystem.instance;
            if (!system || !EnvMan.instance || seconds < 5f || seconds >= 76f || system.GetCurrentRandomEvent() != null)
            {
                Unproject();
                return;
            }
            if (!attempted)
            {
                attempted = true;
                boss = SelectBoss(system);
            }
            if (boss == null || !boss.m_enabled || boss.m_spawn == null || boss.m_spawn.Count != 0)
            {
                Unproject();
                return;
            }
            bool send = projected != this || (position - eventCenter).sqrMagnitude > 12f * 12f;
            updated = Time.realtimeSinceStartup;
            eventTime = seconds - 5f;
            eventCenter = position;
            projected = this;
            if (send) Send();
        }

        private void Send() => ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody,
            "SetEvent", boss.m_name, eventTime, eventCenter);

        private void Unproject()
        {
            if (projected != this) return;
            projected = null;
            if (RandEventSystem.instance && RandEventSystem.instance.GetCurrentRandomEvent() == null
                && ZRoutedRpc.instance != null && ZNet.instance && ZNet.instance.IsServer())
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "SetEvent", "", 0f, Vector3.zero);
        }

        // The dedicated sends an empty event every two seconds. Substitute
        // only that empty sync while our projection is fresh. Never stop a raid.
        [HarmonyPatch(typeof(RandEventSystem), "SendCurrentRandomEvent")]
        private static class SyncBoss
        {
            [HarmonyPrefix]
            private static bool Prefix(RandEventSystem __instance)
            {
                var active = projected;
                if (active == null || !ZNet.instance || !ZNet.instance.IsServer()) return true;
                if (__instance.GetCurrentRandomEvent() != null || Time.realtimeSinceStartup - active.updated > 4f
                    || !active.boss.m_enabled || active.boss.m_spawn == null || active.boss.m_spawn.Count != 0)
                {
                    projected = null;
                    return true;
                }
                try { active.Send(); return false; }
                catch (Exception) { projected = null; return true; }
            }
        }

        // Zone streaming pauses the story clock. Follow the character without
        // replaying the opening thunder or prematurely ending the storm.
        public void Transit(Vector3 position)
        {
            if (disposed) return;
            Project(20f, position);
            if ((position - anchor).sqrMagnitude <= 12f * 12f) return;
            ClearSky();
            anchor = position;
            Cue(mist, anchor, fog);
            Cue(cloud, anchor + Vector3.up * 14f, clouds);
        }

        // Refuse prefabs augmented with gameplay components by mods or a
        // game update. A missing cosmetic cue must never strand the player.
        internal static GameObject Effect(params string[] names)
        {
            foreach (var name in names)
            {
                var prefab = ZNetScene.instance.GetPrefab(name);
                if (!prefab || !prefab.GetComponent<ZNetView>()) continue;
                // Server-owned replicas cannot trigger owner-only camera shakes.
                var shaker = prefab.GetComponent<CamShaker>();
                if (shaker && shaker.m_localOnly) continue;
                if (Array.TrueForAll(prefab.GetComponentsInChildren<Component>(true),
                    c => c && Allowed.Contains(c.GetType().Name))) return prefab;
            }
            AgentPlugin.Log?.LogWarning("Dalinha: efeito visual indisponível: " + names[0]);
            return null;
        }

        private static void Cue(GameObject prefab, Vector3 point, List<ZDOID> ids)
        {
            if (prefab) DalinhaStage.Spawn(prefab, point, Quaternion.identity, ids);
        }

        public void Fireworks(Vector3 center)
        {
            int i = 0;
            foreach (var color in new[] { "Red", "Yellow", "Blue", "Green" })
                Cue(Effect("vfx_Firework_Rocket_" + color, "vfx_Firework_Rocket_Yellow"),
                    center + Quaternion.Euler(0, i++ * 90, 0) * Vector3.forward * 5f + Vector3.up * 2f, quake);
        }

        public bool Strike(Vector3 position)
        {
            if (disposed || !lightning) return false;
            DalinhaStage.Clear(bolt);
            Cue(lightning, position, bolt);
            Cue(thunder, position, bolt);
            // Preparing freezes the weather clock at 20 s.
            clearBoltAt = 23f;
            return true;
        }

        public void Render(float seconds, Vector3 position, int intensity = 3)
        {
            if (disposed || seconds <= previous) return;
            Project(seconds, position);
            // Particle volumes use world space. Re-anchor after the teleport
            // and when a walking player moves out of the initial bank of fog.
            if (previous < 0 || (position - anchor).sqrMagnitude > 12f * 12f)
            {
                ClearSky();
                anchor = position;
            }
            if (intensity >= 2 && seconds < 25f)
            {
                if (fog.Count == 0) Cue(mist, anchor, fog);
                if (fog.Count == 1 && seconds >= 2f) Cue(mist, anchor + Vector3.up * 1.4f, fog);
            }
            else if (fog.Count > 0) DalinhaStage.Clear(fog);

            if (seconds >= 5f && seconds < 76f)
            {
                if (clouds.Count == 0) Cue(cloud, anchor + Vector3.up * 14f, clouds);
                if (seconds >= clearBoltAt && bolt.Count != 0) DalinhaStage.Clear(bolt);
                for (int i = 0; i < Strikes.Length; ++i)
                {
                    if (intensity < 2 && i % (intensity == 0 ? 4 : 2) != 0) continue;
                    float age = seconds - Strikes[i];
                    if (previous >= Strikes[i] || age < 0f || age > 2f) continue;
                    DalinhaStage.Clear(bolt);
                    var offset = Quaternion.Euler(0f, i * 137f, 0f) * Vector3.forward;
                    var point = position + offset * (Strikes[i] == 50f ? 2f : 7f);
                    Cue(lightning, point, bolt);
                    Cue(thunder, point, bolt);
                    clearBoltAt = seconds + 3f;
                }
            }
            else if (seconds >= 76f) ClearSky();

            if (intensity == 3 && seconds >= 50f && seconds < 53f)
            {
                if (previous < 50f)
                {
                    Cue(rumble, position, quake);
                    Cue(tremor, position, quake);
                }
            }
            else if (seconds >= 84f && seconds < 87f)
            {
                if (previous < 84f) Cue(rumble, position, quake);
                if (previous < 84f || previous < 86f && seconds >= 86f)
                    Cue(tremor, position, quake);
            }
            else if (quake.Count > 0) DalinhaStage.Clear(quake);
            previous = seconds;
        }

        private void ClearSky()
        {
            DalinhaStage.Clear(fog);
            DalinhaStage.Clear(clouds);
            DalinhaStage.Clear(bolt);
        }

        public void Dispose()
        {
            if (disposed) return;
            try { Unproject(); }
            finally
            {
                ClearSky();
                DalinhaStage.Clear(quake);
            }
            disposed = true;
        }
    }
}
