using System;
using UnityEngine;
using static ValheimUI.Dalinha.Protocol;

namespace ValheimUI.Agent
{
    internal sealed partial class DalinhaServer
    {
        private EncounterSettings settings;
        private string eventId = "dalinha";
        private EncounterScene scene;
        private ThorFish fish;
        private float nextFrame;
        private bool sceneDone, trialArrived;

        internal CommandResult Configure(string csv)
        {
            var next = EncounterSettings.Parse(csv);
            if (next == null || world == 0 || ZNet.instance.GetWorldUID() != world)
                return Error("Configuração de eventos inválida.");
            try { next.Save(world); }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning(e.Message);
                return Error("Não foi possível salvar os eventos.");
            }
            settings = next;
            return new CommandResult { Ok = true, Message = "Eventos salvos." };
        }

        private void StartScene(ZDO z, float now)
        {
            center = z.GetPosition();
            since = nextFrame = now;
            phase = Ritual;
            sceneDone = false;
            detail = null;
            if (eventId == "fish")
            {
                rainDuration = settings.Duration;
                fish = new ThorFish(center, settings.FishCount, rainDuration - Math.Min(10, rainDuration / 4));
                weather = new DalinhaWeather();
                rainAnnounced = false;
            }
            else
            {
                if (eventId == "watcher") weather = new DalinhaWeather();
                scene = new EncounterScene(eventId, center, z.GetRotation() * Vector3.forward, Say);
            }
            AnimateEncounter(now);
        }

        private void AdvanceEncounter(ZDO z, float now)
        {
            if (Attached(z) || z.GetPosition().y > 3000 || !AreaClear(z, 30) ||
                (eventId == "trial" && phase == Ritual && !Near(z.GetPosition(), center, 24)))
            {
                BeginReturn(Aborted, now, "Encontro interrompido por segurança.");
                return;
            }
            if (phase == Preparing)
            {
                if (eventId == "trial")
                {
                    Say(name + ", o tribunal está reunido.");
                    Depart(z, now);
                }
                else StartScene(z, now);
                return;
            }
            if (sceneDone) BeginReturn(Completed, now, eventId == "trial" ? null : "Encontro concluído.");
            else if (now - since > 310) BeginReturn(Aborted, now, "Tempo do encontro esgotado.");
        }

        internal void AnimateEncounter(float now)
        {
            if (phase != Ritual || eventId == "dalinha" || sceneDone || now < nextFrame) return;
            nextFrame = now + .1f;
            try
            {
                var z = target?.Data;
                if (z == null || Dead(z)) return;
                float t = now - since;
                if (fish != null)
                {
                    if (t >= rainDuration)
                    {
                        ClearScene();
                        weather?.Dispose();
                        weather = null;
                        sceneDone = true;
                        return;
                    }
                    weather.Render(5f + 70f * t / rainDuration, center);
                    float delay = Math.Min(10, rainDuration / 4);
                    if (!rainAnnounced && t >= delay * .8f)
                    {
                        Say("Thor recompensa seu sacrifício.");
                        rainAnnounced = true;
                    }
                    if (t >= delay) fish.Render(t - delay);
                }
                else if (scene != null)
                {
                    if (eventId == "watcher") weather.Render(Math.Min(t * .15f, 4f), z.GetPosition());
                    sceneDone = scene.Render(t, z);
                }
            }
            catch (Exception e)
            {
                AgentPlugin.Log?.LogWarning("Encontro " + eventId + ": " + e);
                BeginReturn(Failed, now, "Falha ao exibir o encontro.");
            }
        }

        private int rainDuration;
        private bool rainAnnounced;
        private void ClearScene()
        {
            var oldScene = scene;
            var oldFish = fish;
            scene = null;
            fish = null;
            try { oldScene?.Dispose(); }
            finally { oldFish?.Dispose(); }
        }
    }
}
