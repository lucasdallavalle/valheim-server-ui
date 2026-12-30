using System;
using UnityEngine;
using HarmonyLib;

public sealed partial class MundoCraftSync
{
    const string SceneRpc = "EDS.Scene24";
    readonly SceneClock24 timeline = new SceneClock24();
    static MundoCraftSync cinema;
    ZRpc source;
    Actors24 cast;
    AudioSource sound;
    AudioClip effect;
    float nextPeerCheck, mutedUntil, tryEmote;
    bool emoteStarted, wasDead;
    readonly Dialogue25 dialogue=new Dialogue25();
    string lastCaption;
    static int cameraBlockers;
    string pendingEmote;
    Player performer;
    GUIStyle caption;
    static readonly System.Reflection.MethodInfo stopEmote=AccessTools.DeclaredMethod(typeof(Player),"StopEmote");

    void StartCinema()
    {
        if (Application.isBatchMode) return;
        cameraBlockers=LayerMask.GetMask("terrain","piece","static_solid","Default");
        InstallCameraHooks();
        cinema=this;
    }

    static void InstallCameraHooks()
    {
        var h=new Harmony(Id+".scenes");
        h.Patch(AccessTools.Method(typeof(GameCamera),"LateUpdate"),postfix:new HarmonyMethod(typeof(MundoCraftSync),"Frame"));
        h.Patch(AccessTools.Method(typeof(Player),"SetControls"),prefix:new HarmonyMethod(typeof(MundoCraftSync),"Controls"));
    }

    void OnDestroy()
    {
        if (cinema != this) return;
        cinema=null;
        DisconnectCinema();
    }

    void DisconnectCinema()
    {
        var old=source;
        source=null;
        dialogue.Clear();
        mutedUntil=0;
        EndScene();
        if (old!=null) old.Unregister(SceneRpc);
    }

    void UpdateCinema(float now)
    {
        if (cinema!=this) return;
        try
        {
            if (now>=nextPeerCheck)
            {
                nextPeerCheck=now+.4f;
                var peer=ZNet.instance && !ZNet.instance.IsServer()?ZNet.instance.GetServerRPC():null;
                if (peer!=null && !peer.IsConnected()) peer=null;
                if (peer!=source)
                {
                    DisconnectCinema();
                    if (peer!=null) { peer.Register<string>(SceneRpc,Receive); source=peer; }
                }
            }
            string speaker=dialogue.Tick(now);
            if (speaker!=null && now>=mutedUntil) PlayEffect(speaker);
            if (timeline.Cue==null && dialogue.Text==null)
            {
                if(sound && !sound.isPlaying) StopEffect();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                dialogue.Clear();
                mutedUntil=now+(timeline.Ritual?110f:1f);
                EndScene();
                return;
            }
            var p=Player.m_localPlayer;
            if(timeline.Cue==null) return;
            bool dead=!p || p.IsDead();
            if (timeline.Cue=="afterlife") {
                wasDead |= dead;
                if (!dead && (wasDead || now-timeline.Phase>1.6f)) {EndScene();return;}
            }
            else if (dead || p!=performer) {EndScene();return;}
            if (now>=timeline.Until || !ZNet.instance || source==null || !source.IsConnected())
            { EndScene(); return; }
            if (pendingEmote!=null && now<=tryEmote && p && !p.IsTeleporting() && p.StartEmote(pendingEmote,false))
            {
                emoteStarted=true;
                pendingEmote=null;
            }
            string line=timeline.Caption(now-timeline.Phase);
            if (line!=lastCaption && line!=null && lastCaption!=null)
                PlayEffect(timeline.Cue=="vaccine" ? "injection" : timeline.Cue);
            lastCaption=line ?? lastCaption;
            if (sound && timeline.Cue=="vaccine") sound.panStereo=.8f*Mathf.Sin((now-timeline.Phase)*2.4f);
        }
        catch(Exception e){ FailScene(e); }
    }

    void FailScene(Exception e)
    {
        Logger.LogWarning("Scene released: "+e.Message);
        EndScene();
    }

    void Receive(ZRpc rpc,string cue)
    {
        if (rpc==null || rpc!=source || !ZNet.instance || ZNet.instance.IsServer() ||
            rpc!=ZNet.instance.GetServerRPC()) return;
        try
        {
            float now=Time.realtimeSinceStartup;
            if (dialogue.Add(cue)) return;
            if (cue!=null && cue.StartsWith("fx|",StringComparison.Ordinal)) {
                if (now>=mutedUntil) PlayEffect(cue.Substring(3));
                return;
            }
            if (cue=="stop") {EndScene();mutedUntil=0;return;}
            if (now<mutedUntil) return;
            bool wasRitual=timeline.Ritual;
            if (!timeline.Advance(cue,now)) return;
            if (!wasRitual || !timeline.Ritual || cue=="depart" || cue=="ritual")
            {
                ReleaseCast();
                cast=new Actors24();
            }
            if(cue!="quake") CancelEmote();
            performer=Player.m_localPlayer;
            wasDead=!performer || performer.IsDead();
            if (cue=="dance" || cue=="kneel" || cue=="pardon")
            {
                pendingEmote=cue=="kneel"?"kneel":"dance";
                tryEmote=now+2;
            }
            lastCaption=timeline.Caption(0);
            PlayEffect(cue);
        }
        catch(Exception e){ FailScene(e); }
    }

    void CancelEmote()
    {
        pendingEmote=null;
        bool stop=emoteStarted;
        emoteStarted=false;
        if (stop && performer && performer==Player.m_localPlayer && !performer.IsDead())
        {
            try {stopEmote.Invoke(performer,null);}
            catch(Exception e){Logger.LogWarning("Emote cleanup: "+e.Message);}
        }
    }

    void ReleaseCast()
    {
        var old=cast;
        cast=null;
        if (old!=null) try { old.Dispose(); } catch(Exception e){Logger.LogWarning("Actor cleanup: "+e.Message);}
    }

    void EndScene()
    {
        timeline.Clear();
        CancelEmote();
        performer=null;
        ReleaseCast();
        StopEffect();
    }

    static void Controls(Player __instance, ref Vector3 __0, ref bool __1, ref bool __2, ref bool __3,
        ref bool __4, ref bool __5, ref bool __6, ref bool __7, ref bool __8, ref bool __9, ref bool __10, ref bool __11)
    {
        if (!cinema || __instance!=Player.m_localPlayer || __instance!=cinema.performer ||
            !cinema.timeline.Locked(Time.realtimeSinceStartup)) return;
        __0=Vector3.zero;
        __1=__2=__3=__4=__5=__6=__7=__8=__9=__10=__11=false;
        __instance.m_autoRun=false;
    }

    static void Frame(Camera ___m_camera)
    {
        if (!cinema || cinema.cast==null || !___m_camera) return;
        try { cinema.RenderFrame(___m_camera); }
        catch(Exception e){ cinema.FailScene(e); }
    }

    void RenderFrame(Camera cam)
    {
        var p=Player.m_localPlayer;
        float now=Time.realtimeSinceStartup,age=now-timeline.Phase;
        if (timeline.Cue!="afterlife" && (!p || p.IsDead() || p!=performer)) return;
        if (timeline.Locked(now) && p && !p.IsTeleporting())
        {
            float elapsed=now-timeline.Started;
            float mix=Mathf.SmoothStep(0,1,elapsed/1.8f)*Mathf.SmoothStep(0,1,(42-elapsed)/4);
            Vector3 center=p.transform.position+Vector3.up*1.34f;
            var offset=Quaternion.Euler(0,elapsed*8.5f,0)*new Vector3(0,2.3f,-5.8f);
            Vector3 target=Vector3.Lerp(cam.transform.position,center+offset,mix);
            RaycastHit hit;
            if (Physics.Linecast(center,target,out hit,cameraBlockers,QueryTriggerInteraction.Ignore))
                target=Vector3.MoveTowards(hit.point,center,.25f);
            if ((target-center).sqrMagnitude>.16f)
            {
                var rotation=Quaternion.Slerp(cam.transform.rotation,Quaternion.LookRotation(center-target),mix);
                cam.transform.SetPositionAndRotation(target,rotation);
            }
        }
        if ((timeline.Cue=="quake" || timeline.Cue=="return") && age<1.5f)
            cam.transform.position+=new Vector3(Mathf.Sin(age*42),Mathf.Cos(age*51),0)*(.08f*(1-age/1.5f));
        cast.Tick(timeline.Cue,age,p,cam);
    }

    void OnGUI()
    {
        if (cinema!=this || (timeline.Cue==null && dialogue.Text==null) || Event.current.type!=EventType.Repaint) return;
        var old=GUI.color;
        int depth=GUI.depth;
        try
        {
            GUI.depth=-5000;
            float t=Time.realtimeSinceStartup-timeline.Phase;
            float w=Screen.width,h=Screen.height;
            var rect=new Rect(0,0,w,h);
            float fade=0;
            switch(timeline.Cue)
            {
                case "afterlife":
                    if (cast!=null && cast.DeathFrame) GUI.DrawTexture(rect,cast.DeathFrame,ScaleMode.ScaleToFit);
                    fade=Mathf.Clamp01(Mathf.Max(1-t*2,t-6)); break;
                case "vaccine": fade=1-Mathf.SmoothStep(0,1,Mathf.Abs(t-13f)*1.4f); break;
                case "return": case "depart": fade=Mathf.Clamp01(Mathf.Min(t*1.6f,(3.2f-t)*.8f)); break;
                case "ritual": fade=Mathf.Clamp01(1-t); break;
            }
            if (fade>0) {GUI.color=new Color(0,0,0,fade);GUI.DrawTexture(rect,Texture2D.whiteTexture);}
            string text=dialogue.Text ?? timeline.Caption(t);
            bool hint=timeline.Locked(Time.realtimeSinceStartup);
            if(text==null && !hint)return;
            if(caption==null)caption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=true,richText=false};
            if (hint)
            {
                caption.fontSize=Mathf.Clamp((int)(h*.018f),14,30);
                GUI.color=Color.white;
                GUI.Label(new Rect(w*.07f,h*.84f,w*.86f,h*.055f),"F8  ·  Sair da câmera e liberar controles",caption);
                if(text==null) return;
            }
            caption.fontSize=Mathf.Clamp((int)(h*.032f),14,48);
            var r=new Rect(w*.07f,h*.65f,w*.86f,h*.18f);
            GUI.color=new Color(0,0,0,hint?.52f:.69f);
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=Color.white;
            caption.normal.textColor=new Color(1f,.87f,.58f);
            GUI.Label(r,text,caption);
        }
        finally { GUI.color=old; GUI.depth=depth; }
    }

    void StopEffect()
    {
        if (sound) {sound.Stop();Destroy(sound);}
        if (effect) Destroy(effect);
        effect=null; sound=null;
    }

    // Short, locally synthesized noise bursts. No downloads or audio assets.
    void PlayEffect(string cue)
    {
        StopEffect();
        try {
            float[] samples=SceneSound25.Render(cue);
            effect=AudioClip.Create("EDS_"+cue,samples.Length,1,16000,false);
            if(!effect.SetData(samples,0)) { Logger.LogWarning("EDS audio data rejected: "+cue); return; }
            sound=gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            sound.spatialBlend=0f;
            sound.clip=effect;
            sound.volume=.58f;
            sound.loop=false;
            sound.Play();
        }
        catch(Exception e) { Logger.LogWarning("EDS sound "+cue+": "+e.Message); }
    }
}
