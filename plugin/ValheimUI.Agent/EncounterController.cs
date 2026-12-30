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
        private FishRain rain;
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
            if (!settings.Enabled("afterlife"))
                foreach (var session in sessions) session.AfterlifeUntil = 0;
            if (Active(phase) && LocalScene(eventId) && !settings.Enabled(eventId))
                BeginReturn(Aborted, Time.realtimeSinceStartup, "Evento desabilitado.");
            return new CommandResult { Ok = true, Message = "Eventos salvos." };
        }

        private void StartScene(ZDO z, float now)
        {
            center = z.GetPosition();
            since = nextFrame = now;
            phase = Ritual;
            sceneDone = false;
            detail = null;
            if (LocalScene(eventId))
            {
                healSent = false;
                Cue(eventId);
                if (!hasCinematic) Finish(Failed, "Cliente indisponível.");
                return;
            }
            if (eventId == "fish")
            {
                rainDuration = rain.Seconds;
                RainLog($"Iniciando chuva de {rain.Count} peixes por {rainDuration} s.");
                fish = new ThorFish(center, rain, rainDuration - Math.Min(10, rainDuration / 4));
                weather = new DalinhaWeather();
                rainAnnounced = false;
                if (rain.Victory) AnnounceFeast("Odin contempla sua vitória!");
                else Say("Olhe para o céu. A rede hoje é por sua conta.");
            }
            else
            {
                if (eventId == "watcher") weather = new DalinhaWeather();
                scene = new EncounterScene(eventId, center, z.GetRotation() * Vector3.forward, Say);
            }
            AnimateEncounter(now);
        }

        private void AnnounceFeast(string message)
        {
            foreach (var s in sessions)
                if (s.Data != null && Near(s.Data.GetPosition(), center, 60))
                    Speak(s, "fish", message);
        }

        private void AdvanceEncounter(ZDO z, float now)
        {
            if ((eventId == "vaccine" && !InPlains(z)) || Attached(z) || z.GetPosition().y > 3000 || !AreaClear(z, 30) ||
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
            if (LocalScene(eventId)) AdvanceLocalScene(z, now);
            else if (sceneDone) BeginReturn(Completed, now, eventId == "trial" ? null : "Encontro concluído.");
            else if (now - since > 310) BeginReturn(Aborted, now, "Tempo do encontro esgotado.");
        }

        internal void AnimateEncounter(float now)
        {
            if (phase != Ritual || eventId == "dalinha" || LocalScene(eventId) || sceneDone || now < nextFrame) return;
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
                    weather.Render(5f + 70f * t / rainDuration, center, rain.Intensity);
                    float delay = Math.Min(10, rainDuration / 4);
                    if (!rainAnnounced && t >= Math.Max(4f, delay * .8f))
                    {
                        if (rain.Victory)
                        {
                            AnnounceFeast(rain.Message);
                            weather.Fireworks(center);
                        }
                        else Say(rain.Message);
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
