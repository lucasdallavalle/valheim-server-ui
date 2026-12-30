using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValheimUI.Agent
{
    // All actors and effects are temporary visual ZDOs. The only real object
    // created by these scenes is the stranger's single gift.
    internal sealed class EncounterScene : IDisposable
    {
        private readonly string id;
        private readonly Vector3 center, forward;
        private readonly Action<string> say;
        private readonly List<ZDOID> actors = new List<ZDOID>();
        private readonly List<ZDOID> effects = new List<ZDOID>();
        private float last = -1f, stepAt, decision = -1f;
        private string slam;
        private int step, danceAtStart;
        private bool success, disposed;
        private Vector3 anchor;
        private static readonly int Speed = unchecked(438569 + ZSyncAnimation.GetHash("forward_speed"));

        public EncounterScene(string id, Vector3 center, Vector3 forward, Action<string> say)
        {
            this.id = id;
            this.center = center;
            forward.y = 0;
            this.forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            this.say = say;
        }

        public bool IsReplica(ZDO z) => z != null && (actors.Contains(z.m_uid) || effects.Contains(z.m_uid));

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            DalinhaStage.Clear(actors);
            DalinhaStage.Clear(effects);
        }

        private static Vector3 Ground(Vector3 p)
        {
            if (ZoneSystem.instance.GetGroundHeight(p, out float y) && Mathf.Abs(y - p.y) < 6f) p.y = y;
            return p;
        }

        private static Quaternion Face(Vector3 dir)
        {
            dir.y = 0;
            return dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
        }

        private Vector3 Radial(float degrees) => Quaternion.Euler(0, degrees, 0) * forward;
        private static bool Near(Vector3 a, Vector3 b, float r) => (a - b).sqrMagnitude <= r * r;
        private static float Ramp(float t, float start, float duration) => Mathf.Clamp01((t - start) / duration);
        private ZDO Actor(int index) => DalinhaStage.Live(actors[index]) ??
            throw new InvalidOperationException("Réplica indisponível.");

        private static GameObject Prefab(string name)
        {
            var model = ZNetScene.instance.GetPrefab(name);
            if (!model || !model.GetComponent<ZNetView>())
                throw new InvalidOperationException("Modelo de rede indisponível: " + name);
            return model;
        }

        private ZDO Spawn(string name, Vector3 point, Vector3 lookAt)
        {
            var z = DalinhaStage.Spawn(Prefab(name), Ground(point), Face(lookAt - point), actors);
            if (name == "Hen" || name == "Chicken") z.Set(ZDOVars.s_tamed, true);
            return z;
        }

        private static void Move(ZDO actor, Vector3 point, Vector3 dir, float speed = 0)
        {
            actor.SetPosition(Ground(point));
            actor.SetRotation(Face(dir));
            actor.Set(Speed, speed);
        }

        private void Follow(ZDO actor, Vector3 goal, Vector3 focus, float speed, float dt)
        {
            var from = actor.GetPosition();
            var diff = goal - from;
            diff.y = 0;
            var next = Vector3.MoveTowards(from, from + diff, speed * dt);
            next.y = goal.y;
            bool walking = diff.sqrMagnitude > 0.04f;
            Move(actor, next, walking ? diff : focus - next, walking ? speed : 0);
        }

        private static void Emote(ZDO z, string name, int beat)
        {
            if (z.GetInt(ZDOVars.s_emoteID) == beat) return;
            z.Set(ZDOVars.s_emoteOneshot, true);
            z.Set(ZDOVars.s_emote, name);
            z.Set(ZDOVars.s_emoteID, beat);
        }

        private void Effect(Vector3 position, params string[] names)
        {
            var prefab = DalinhaWeather.Effect(names);
            if (prefab) DalinhaStage.Spawn(prefab, position, Quaternion.identity, effects);
        }

        private void Thunder(Vector3 point)
        {
            Effect(point, "fx_JotunWitch_LightningBolt_Trigger", "fx_Lightning");
            Effect(point, "sfx_staffthunderblood_thunder", "sfx_staff_lightning_fire");
        }

        private void Hooded(Vector3 pos, Vector3 target)
        {
            var z = Spawn("Player", pos, target);
            z.Set(ZDOVars.s_noHair, true);
            z.Set(ZDOVars.s_noBeard, true);
            z.Set(ZDOVars.s_helmetItem, "HelmetTrollLeather".GetStableHashCode());
            z.Set(ZDOVars.s_chestItem, "ArmorTrollLeatherChest".GetStableHashCode());
            z.Set(ZDOVars.s_legItem, "ArmorTrollLeatherLegs".GetStableHashCode());
            z.Set(ZDOVars.s_shoulderItem, "CapeTrollHide".GetStableHashCode());
        }

        public bool Render(float elapsed, ZDO player)
        {
            if (disposed) return true;
            if (elapsed <= last) return false;
            float previous = last;
            last = elapsed;
            float dt = previous < 0 ? 0 : Mathf.Min(0.5f, elapsed - previous);
            bool first = previous < 0;
            var pos = player.GetPosition();
            switch (id)
            {
                case "revenge": return Revenge(elapsed, dt, pos);
                case "fenrir": return Fenrir(elapsed, first, pos);
                case "trial": return Trial(elapsed, previous, first, pos);
                case "party": return Party(elapsed, first, player);
                case "watcher": return Watcher(elapsed, first, player);
                case "stranger": return Stranger(elapsed, first, dt, pos);
                case "rabbits": return Rabbits(elapsed, first, pos);
                case "deer": return Deer(elapsed, first, pos);
                case "seal":
                    if (first) Spawn("Seal", center + 3f * forward, center);
                    if (previous < 2 && elapsed >= 2) say("Acho que errei o caminho.");
                    return elapsed >= 8;
                case "chicks": return Chicks(elapsed, previous, first, dt, pos);
                case "bear": return Bear(elapsed, previous, first, pos);
                case "inspection": return Inspection(elapsed, previous, first, pos);
                default: throw new InvalidOperationException("Encontro desconhecido.");
            }
        }

        private bool Revenge(float t, float dt, Vector3 pos)
        {
            if (actors.Count == 0) say("Reconhece esse olhar?");
            if (step == 0 && t >= 10) { say("Eu trouxe testemunhas."); step++; }
            int total = Math.Min(15, 1 + (int)(t / 1.4f));
            while (actors.Count < total) Spawn("Hen", pos + 5f * Radial(180 + actors.Count * 137.5f), pos);
            for (int i = 0; i < total; i++)
            {
                var dir = Radial(180 + i * 360f / total);
                Follow(Actor(i), pos + 2.7f * dir, pos, 4f, dt);
            }
            if (t >= 22 && step == 1) { say("Achou mesmo que eu havia esquecido?"); step++; }
            if (t >= 27 && step == 2) { Thunder(pos); step++; }
            return t >= 28;
        }

        private int partyReminder;
        private bool Party(float t, bool first, ZDO player)
        {
            var pos = player.GetPosition();
            if (first)
            {
                say("Hoje é seu aniversário. Mesmo que você discorde.\nUse /dance para comemorar!");
                danceAtStart = player.GetInt(ZDOVars.s_emoteID);
            }
            if (decision < 0)
            {
                success = player.GetInt(ZDOVars.s_emoteID) != danceAtStart &&
                    player.GetString(ZDOVars.s_emote) == "dance";
                if (success || t >= 30)
                {
                    decision = t;
                    if (!success || t >= 4) say(success ? "É disso que eu tô falando!" : "Nem um passinho? Que decepção.");
                }
                else if (t >= 10 && partyReminder == 0) { partyReminder++; say("Digita /dance. A gente espera."); }
                else if (t >= 23 && partyReminder == 1) { partyReminder++; say("Última chance de salvar a festa!"); }
            }
            for (int i = 0; i < 12; i++)
            {
                var dir = Radial(i * 30f + t * 9f);
                var goal = pos + 6f * dir;
                if (first) DalinhaStage.DressDancer(Spawn("Player", goal, pos));
                var actor = Actor(i);
                Move(actor, goal, -dir);
                bool reject = decision >= 0 && !success;
                Emote(actor, reject ? "nonono" : "dance", reject ? 100 : 1 + (int)(t / 5f));
            }
            if (decision < 0) return false;
            if (success && step < 6 && t - decision >= step * 0.65f)
            {
                var color = new[] { "Red", "Yellow", "Green", "Blue", "Purple", "Cyan" }[step];
                Effect(pos + 4f * Radial(60f * step++) + Vector3.up, "vfx_Firework_Rocket_" + color);
            }
            return t - decision >= 6;
        }

        private bool Watcher(float t, bool first, ZDO player)
        {
            var pos = player.GetPosition();
            if (first)
            {
                say("Olhe adiante. Está me vendo?");
                anchor = center + 30f * forward;
                Hooded(anchor, pos);
            }
            if (step == 3) return t - stepAt >= 5f;
            if ((Near(pos, anchor, 6) && t - stepAt >= 3f) || t - stepAt >= 7f)
            {
                DalinhaStage.Clear(actors);
                stepAt = t;
                step++;
                anchor = pos + (step == 1 ? 19f * Radial(115) :
                    step == 2 ? 12f * Radial(-95) : -3f * (player.GetRotation() * Vector3.forward));
                Hooded(anchor, pos);
                say(step == 1 ? "Aqui." : step == 2 ? "Mais perto." : "Eu sei o que você fez.");
            }
            return false;
        }

        private bool Stranger(float t, bool first, float dt, Vector3 pos)
        {
            if (first) { Hooded(center + 14f * forward, center); say("Espere, viajante!"); }
            var actor = Actor(0);
            if (decision < 0)
            {
                Follow(actor, pos + 1.8f * forward, pos, 2.2f, dt);
                if (t >= 3 && Near(pos, actor.GetPosition(), 2.5f))
                {
                    decision = t;
                    say("too dangerous to go alone, take this");
                    Emote(actor, "point", 1);
                }
                else if (step == 0 && t >= 10) { say("Chega mais perto, tenho algo pra ti."); step = -1; }
                if (decision >= 0) step = 0;
                return decision < 0 && t >= 20;
            }
            if (step == 0 && t - decision >= 2f)
            {
                step = 1;
                var prefab = Prefab("MeadHasty");
                var item = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
                item.m_dropPrefab = prefab;
                item.m_customData[FishRain.Reward] = "gift";
                ItemDrop.DropItem(item, 1, actor.GetPosition() - forward + Vector3.up, Quaternion.identity);
                anchor = actor.GetPosition();
            }
            if (step > 0 && t - decision >= 4f)
                Move(actor, anchor + forward * ((t - decision - 4f) * 2.2f), forward, 2.2f);
            return t - decision >= 10f;
        }

        private bool Fenrir(float t, bool first, Vector3 pos)
        {
            if (first)
            {
                say("Chegue perto da fogueira.");
                anchor = Ground(center + forward * 30f);
                // Vanilla Fenring has no sitting trigger. Keep it resting by the fire.
                var wolf = Spawn("Fenring", anchor + 1.6f * forward, center);
                wolf.Set(Speed, 0f);
                wolf.SetRotation(Face(-forward) * Quaternion.Euler(12f, 0f, 0f));
                // Unlit prop and an independent visual fire to avoid the actual burning area.
                var pit = Spawn("fire_pit", anchor, center);
                pit.Set(ZDOVars.s_fuel, 0f);
                DalinhaStage.Spawn(Prefab("vfx_Burning"), anchor + Vector3.up * 0.18f, Quaternion.identity, effects);
            }
            if (decision < 0 && step == 0 && t >= 9 && t < 13 && !Near(pos, anchor, 6f)) { step++; say("Siga a luz na neve."); }
            if (decision < 0 && t >= 3 && (Near(pos, anchor, 6f) || t >= 17))
            {
                decision = t;
                say("Que saudade da minha lobinha");
            }
            return decision >= 0 && t - decision >= 4;
        }

        private bool Trial(float t, float previous, bool first, Vector3 pos)
        {
            if (first)
            {
                var judge = Spawn("Troll", center + 7f * forward, center);
                var log = ObjectDB.instance.GetItemPrefab("troll_log_swing_v");
                var attack = log ? log.GetComponent<ItemDrop>()?.m_itemData?.m_shared?.m_attack : null;
                if (attack == null || string.IsNullOrEmpty(attack.m_attackAnimation))
                    throw new InvalidOperationException("Bastão do troll indisponível.");
                // Only animate the weapon. Do not call Attack.Start or create a damaging hit.
                slam = attack.m_attackAnimation + (attack.m_attackRandomAnimations > 1 || attack.m_attackChainLevels > 1 ? "0" : "");
                judge.Set(ZDOVars.s_rightItem, log.name.GetStableHashCode());
                judge.Set(ZDOVars.s_rightItemQuality, 1);
                for (int i = 0; i < 12; ++i) Spawn("Boar", center + 5f * Radial(42 + i * 25), center);
                say("Você está sendo julgado por seus crimes contra a fauna.");
            }
            if (previous < 6f && t >= 6f)
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, actors[0], "SetTrigger", slam);
            if (previous < 8f && t >= 8f)
            {
                Effect(center + forward * 2, "vfx_gdking_stomp");
                say("Culpado. Por unanimidade.");
            }
            return t >= 14;
        }

        private void Scatter(float elapsed)
        {
            for (int i = 0; i < actors.Count; i++)
            {
                var dir = Radial(i * 137.5f);
                var p = anchor + (Mathf.Sqrt(i) * 0.47f + elapsed * 6f) * dir;
                Move(Actor(i), p, dir, 6f);
            }
        }

        private bool Rabbits(float t, bool first, Vector3 pos)
        {
            if (first) { anchor = Ground(center + forward * 10f); say("Chega mais. Pode contar a gente."); }
            if (decision >= 0)
            {
                Scatter(t - decision);
                return t - decision >= 4f;
            }
            if (step < 5 && (Near(pos, anchor, 6f) || t - stepAt >= 4) && t - stepAt >= 1.2f)
            {
                step++;
                stepAt = t;
            }
            while (actors.Count < (1 << step))
            {
                int i = actors.Count;
                var point = anchor + Mathf.Sqrt(i) * 0.47f * Radial(i * 137.5f);
                Spawn("Hare", point, pos);
            }
            if (step == 5 && t - stepAt >= 2)
            {
                say("Era só um casal.");
                decision = t;
            }
            return false;
        }

        private bool Deer(float t, bool first, Vector3 pos)
        {
            for (int i = 0; i < 15; i++)
            {
                var dir = Radial(i * 24f);
                var point = center + dir * (6f + Mathf.Max(0, t - 8f) * 6f);
                if (first) Spawn("Deer", point, pos);
                Move(Actor(i), point, t < 8 ? pos - point : dir, t < 8 ? 0 : 6);
            }
            if (t >= 3 && step == 0) { step++; say("Ele tinha família."); }
            return t >= 12;
        }

        private bool Chicks(float t, float previous, bool first, float dt, Vector3 pos)
        {
            if (first) say("Parabéns. Você é pai.");
            var goal = pos;
            for (int i = 0; i < 20; i++)
            {
                if (first) Spawn("Chicken", center - (1.4f + 0.7f * i) * forward, center);
                var chick = Actor(i);
                var delta = chick.GetPosition() - goal;
                delta.y = 0;
                var offset = (delta.sqrMagnitude < 0.001f ? -forward : delta.normalized) * (i == 0 ? 1.4f : 0.7f);
                Follow(chick, goal + offset, goal, 5.5f, dt);
                goal = chick.GetPosition();
            }
            if (previous < 8 && t >= 8) say("Pai, espera a gente!");
            if (previous < 16 && t >= 16) say("A guarda será compartilhada.");
            return t >= 20;
        }

        private bool Bear(float t, float previous, bool first, Vector3 pos)
        {
            if (first)
            {
                Spawn("Bjorn", center + forward * 5f, center);
                for (int i = -1; i <= 1; i += 2)
                {
                    var viking = Spawn("Player", center + 3.5f * Radial(i * 38), center);
                    DalinhaStage.DressDancer(viking);
                    Emote(viking, "kneel", 1);
                }
            }
            if (previous < 3 && t >= 3) say("Entre o homem e o urso, ela escolheu o urso.");
            if (previous < 6 && t >= 6)
                for (int i = 1; i <= 2; ++i) Emote(Actor(i), "cry", 2);
            return t >= 11;
        }

        private bool Inspection(float t, float previous, bool first, Vector3 pos)
        {
            if (first) say("Fiscalização de obras de Midgard.");
            for (int i = 0; i < 3; i++)
            {
                var dir = Radial(i * 120 + Mathf.Min(t, 12) * 25);
                var p = center + 4f * dir;
                if (first) Spawn("Dverger", p, pos);
                Move(Actor(i), p, t < 12 ? Vector3.Cross(Vector3.up, dir) : pos - p, t < 12 ? 1.75f : 0);
            }
            if (previous < 6 && t >= 6) say("Essa viga passou na vistoria?");
            if (previous < 12 && t >= 12) say("Construção irregular. Cadê o alvará?");
            if (previous < 16 && t >= 16) Thunder(center);
            return t >= 17;
        }
    }
}
