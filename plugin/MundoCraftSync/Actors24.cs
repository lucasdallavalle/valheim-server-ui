using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// These are local render rigs, not copies of Characters. Never instantiate a
// prefab or its controller: even vanilla state callbacks can create network FX.
internal sealed class Actors24 : IDisposable
{
    sealed class Rig
    {
        internal readonly Transform Root;
        readonly Dictionary<Transform,Transform> nodes = new Dictionary<Transform,Transform>();
        readonly AnimationClip[] clips;
        readonly GameObject visual;
        string motion;
        AnimationClip clip;
        internal int MeshCount;

        Transform Map(Transform t)
        {
            if (!t) return null;
            Transform result;
            if (nodes.TryGetValue(t, out result)) return result;
            var parent = Map(t.parent);
            if (!parent) return null;
            result = new GameObject(t.name).transform;
            result.SetParent(parent, false);
            result.localPosition = t.localPosition;
            result.localRotation = t.localRotation;
            result.localScale = t.localScale;
            nodes.Add(t, result);
            return result;
        }

        static bool EnabledUnder(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        Renderer Copy(Renderer original, SkinnedMeshRenderer body)
        {
            Transform mapped = Map(original.transform);
            if (!mapped) return null;
            var skinned = original as SkinnedMeshRenderer;
            Renderer target;
            if (skinned && skinned.sharedMesh)
            {
                var skin = mapped.gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = skinned.sharedMesh;
                skin.rootBone = body ? body.rootBone : Map(skinned.rootBone);
                skin.bones = body ? body.bones : Array.ConvertAll(skinned.bones, Map);
                skin.localBounds = skinned.localBounds;
                skin.updateWhenOffscreen = true;
                target = skin;
            }
            else
            {
                var mesh = original.GetComponent<MeshFilter>();
                if (!mesh || !mesh.sharedMesh) return null;
                mapped.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                target = mapped.gameObject.AddComponent<MeshRenderer>();
            }
            target.sharedMaterials = original.sharedMaterials;
            target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MeshCount++;
            return target;
        }

        void Attach(string name, Transform head, SkinnedMeshRenderer body)
        {
            var item = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(name) : null;
            if (!item) return;
            var part = item.transform.Find("attach_skin");
            bool bound = part != null;
            if (!bound) part = item.transform.Find("attach");
            if (!part || (!bound && !head)) return;
            var socket = new GameObject(name).transform;
            socket.SetParent(bound ? body.transform.parent : head, false);
            nodes[part] = socket;
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !EnabledUnder(r.transform, part)) continue;
                var copy = Copy(r, bound ? body : null);
                if (!copy || name != "Beard26") continue;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_Color", new Color(.16f,.08f,.035f));
                copy.SetPropertyBlock(tint);
            }
        }

        internal Rig(Transform stage, GameObject prefab, bool hood)
        {
            Root = new GameObject("EDS visual " + prefab.name).transform;
            Root.SetParent(stage, false);
            Transform model = new GameObject(prefab.name).transform;
            model.SetParent(Root, false);
            model.localScale = prefab.transform.localScale;
            nodes[prefab.transform] = model;
            var anim = prefab.GetComponentInChildren<Animator>(true);
            visual = anim ? Map(anim.transform).gameObject : model.gameObject;
            clips = anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips : new AnimationClip[0];
            if (anim)
            {
                var avatar = visual.AddComponent<Animator>();
                if (anim.avatar) avatar.avatar = anim.avatar;
                avatar.fireEvents = false;
                avatar.applyRootMotion = false;
            }
            var equipment = prefab.GetComponent<VisEquipment>();
            if (equipment && equipment.m_isPlayer && equipment.m_bodyModel)
            {
                var skin = (SkinnedMeshRenderer)Copy(equipment.m_bodyModel, null);
                if (!skin) return;
                if (equipment.m_models != null && equipment.m_models.Length > 0)
                {
                    var male = equipment.m_models[0];
                    if (male.m_mesh) skin.sharedMesh = male.m_mesh;
                    if (male.m_baseMaterial) skin.sharedMaterial = male.m_baseMaterial;
                }
                var head = Map(equipment.m_helmet);
                Attach("Beard26",head,skin);
                if (hood)
                    foreach (string name in new [] {"HelmetTrollLeather","ArmorTrollLeatherChest","ArmorTrollLeatherLegs","CapeTrollHide"})
                        Attach(name,head,skin);
            }
            else
            {
                var skip = new HashSet<Renderer>();
                foreach (var lod in prefab.GetComponentsInChildren<LODGroup>(true))
                {
                    var levels = lod.GetLODs();
                    for (int i=1; i<levels.Length; i++) foreach (var renderer in levels[i].renderers) skip.Add(renderer);
                    if (levels.Length>0) foreach (var renderer in levels[0].renderers) skip.Remove(renderer);
                }
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || skip.Contains(r) ||
                        !EnabledUnder(r.transform,prefab.transform)) continue;
                    Copy(r,null);
                }
            }
            if (anim) visual.GetComponent<Animator>().Rebind();
            nodes.Clear();
        }

        AnimationClip Find(string key)
        {
            foreach (var a in clips)
                if (a && a.name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0) return a;
            return null;
        }

        internal void Pose(Vector3 pos, Quaternion face, float scale, string action, float seconds)
        {
            if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
            if (motion != action)
            {
                motion = action;
                clip = Find(action);
                if (action=="run") clip=Find("Run New") ?? clip;
                if (action=="fly") clip=Find("Idle");
                if (action=="cry") clip=Find("Despair") ?? clip;
                if (action=="kneel") clip=Find("Kneel Loop") ?? clip;
                if (action=="nonono") clip=Find("No no no") ?? clip;
                if (!clip) clip=Find("idle");
            }
            if (clip && clip.length>.01f)
            {
                // No runtime controller, animation events or root motion.
                var v = visual.transform;
                Vector3 origin = v.localPosition;
                Quaternion rotation = v.localRotation;
                float time = action=="kneel" ? Mathf.Min(seconds,clip.length*.65f) : Mathf.Repeat(seconds,clip.length);
                clip.SampleAnimation(visual,time);
                v.localPosition=origin;
                v.localRotation=rotation;
            }
            Root.SetPositionAndRotation(pos,face);
            Root.localScale=Vector3.one*scale;
        }
    }

    // Store only renderers hidden by us. Native visibility, colliders, remote
    // player equipment, controls and all network state remain untouched.
    sealed class Mask
    {
        readonly List<Renderer> hidden = new List<Renderer>();
        internal void Hide(Transform target)
        {
            foreach (var r in target.GetComponentsInChildren<Renderer>(true))
                if (r && !r.forceRenderingOff && (r is SkinnedMeshRenderer || r is MeshRenderer))
                {
                    hidden.Add(r);
                    r.forceRenderingOff=true;
                }
        }
        internal void Restore()
        {
            foreach (var r in hidden) if (r) r.forceRenderingOff=false;
            hidden.Clear();
        }
    }

    readonly GameObject stage = new GameObject("EDS local performance");
    readonly Dictionary<int,Rig> rigs = new Dictionary<int,Rig>();
    readonly Dictionary<Player,Mask> players = new Dictionary<Player,Mask>();
    readonly List<Player> nearby = new List<Player>();
    readonly List<Player> expired = new List<Player>();
    readonly Mask queenMask = new Mask();
    Character queen;
    Camera portrait;
    RenderTexture frame;
    public Texture DeathFrame { get { return frame; } }
    bool disposed, anchored;
    float nextSearch;
    Vector3 origin,forward,right;
    readonly bool[] vanished = new bool[3];
    readonly Vector3[] locations = new Vector3[3];
    readonly bool[] placed = new bool[3];

    Rig Get(int id, string name)
    {
        Rig result;
        if (rigs.TryGetValue(id,out result)) return result;
        if (!ZNetScene.instance) return null;
        var prefab = ZNetScene.instance.GetPrefab(name);
        if (name=="odin" && !prefab) prefab=ZNetScene.instance.GetPrefab("Odin");
        if (prefab) result=new Rig(stage.transform,prefab,false);
        if (name=="odin" && (result==null || result.MeshCount==0))
        {
            prefab=ZNetScene.instance.GetPrefab("Player");
            if (prefab) result=new Rig(stage.transform,prefab,true);
        }
        if (result!=null && result.MeshCount==0) result=null;
        rigs[id]=result;
        return result;
    }

    static Quaternion Face(Vector3 d)
    {
        d.y=0;
        return d.sqrMagnitude>.0001f ? Quaternion.LookRotation(d) : Quaternion.identity;
    }

    static Vector3 Ground(Vector3 p)
    {
        float height;
        if (ZoneSystem.instance && ZoneSystem.instance.GetGroundHeight(p,out height) && Mathf.Abs(height-p.y)<1.5f)
            p.y=height;
        return p;
    }

    void Anchor(Player p, Camera cam)
    {
        origin=p.transform.position;
        forward=Face(cam.transform.forward)*Vector3.forward;
        right=Vector3.Cross(Vector3.up,forward);
        anchored=true;
    }

    void Hide(int id)
    {
        Rig r;
        if (rigs.TryGetValue(id,out r) && r!=null) r.Root.gameObject.SetActive(false);
    }

    void Vaccine(float t, Player p)
    {
        if (t<4f) return;
        if (t>=13.1f) { if (stage.activeSelf) stage.SetActive(false); return; }
        var eye=p.transform.position+1.5f*Vector3.up;
        for (int i=0;i<12;i++)
        {
            var bug=Get(i,"Deathsquito");
            if (bug==null) continue;
            var radial=Quaternion.Euler(0,i*30f+15f,0)*forward;
            float rise=Mathf.SmoothStep(0,1,(t-4f)/1.2f);
            var pos=eye+radial*Mathf.Lerp(8f,3.5f,rise)+Vector3.up*(2.2f*(1-rise)+.09f*Mathf.Sin(t*5f+i));
            bug.Pose(pos,Face(-radial),1,"fly",t+i*.17f);
        }
        if (t<8f) return;
        var boss=Get(12,"Deathsquito");
        if (boss==null) return;
        float rush=Mathf.Clamp01((t-11f)/2f);
        float approach=rush*rush*rush;
        var from=eye+forward*5.4f+Vector3.up*(1.7f+.22f*Mathf.Sin(t*4f));
        boss.Pose(Vector3.Lerp(from,eye,approach),Face(-forward)*Quaternion.Euler(14f,0,0),
            Mathf.SmoothStep(.02f,3.8f,(t-8f)/1.4f),"fly",t);
    }

    void Medic(float t, Player player)
    {
        for (int i=0;i<2;i++)
        {
            var v=Get(i,"Player");
            if (v==null) continue;
            var side=(i==0?-1:1)*right;
            var start=origin+forward*8f+side*4f;
            var target=player.transform.position+side*.95f+forward*1.1f;
            bool leaving=t>=12f;
            float distance=leaving ? Mathf.Clamp01((t-12)/4f) : 1-Mathf.Clamp01(t/3f);
            var pos=Ground(Vector3.Lerp(target,start,distance));
            bool running=leaving || t<3f;
            var direction=running ? (leaving ? start-target : target-start) : player.transform.position-pos;
            string action=running ? "run" : i==0 ? "kneel" : "cry";
            float age=running ? t : t-3;
            var emote=running ? Quaternion.identity : Quaternion.Euler(i==0 ? 9f : -4f,0,i==0?0:7*Mathf.Sin(6*age));
            v.Pose(pos,Face(direction)*emote,1,action,age);
        }
    }

    void Vision(int id,float age,Player p,Camera cam)
    {
        if (vanished[id]) return;
        var hen=Get(id,"Hen");
        if (hen==null) return;
        if (!placed[id])
        {
            Anchor(p,cam);
            float side=id==1 ? -1 : 1;
            locations[id]=Ground(origin+forward*2.4f+right*side*(id==0?1.9f:1.5f));
            placed[id]=true;
        }
        var pos=locations[id];
        Vector3 toward=(pos+Vector3.up*.3f-cam.transform.position).normalized;
        if (age>16f || (age>.45f && Vector3.Dot(toward,cam.transform.forward)>.994f))
        {
            vanished[id]=true;
            Hide(id);
            return;
        }
        hen.Pose(pos,Face(p.transform.position-pos),1.15f,"idle",age);
    }

    void Transfigure(float t,Player p)
    {
        const int limit=12;
        if (Time.unscaledTime>=nextSearch)
        {
            nextSearch=Time.unscaledTime+.25f;
            nearby.Clear();
            Player.GetPlayersInRange(p.transform.position,22f,nearby);
            nearby.RemoveAll(other=>!other || other==p || other.IsDead() || other.IsTeleporting());
            if (nearby.Count>limit) nearby.RemoveRange(limit,nearby.Count-limit);
            expired.Clear();
            foreach(var pair in players)
                if (!pair.Key || !nearby.Contains(pair.Key)) expired.Add(pair.Key);
            foreach(var other in expired)
            {
                players[other].Restore();
                players.Remove(other);
            }
            for (int i=0;i<limit;i++)
            {
                if (i>=nearby.Count) { Hide(10+i); continue; }
                if (Get(10+i,"Hen")==null) continue;
                var other=nearby[i];
                Mask mask;
                if (!players.TryGetValue(other,out mask)) players.Add(other,mask=new Mask());
                mask.Hide(other.transform);
            }
        }
        for (int i=0;i<nearby.Count;i++)
        {
            var other=nearby[i];
            if (!other) { Hide(10+i); continue; }
            var bird=Get(10+i,"Hen");
            if (bird!=null) bird.Pose(other.transform.position,other.transform.rotation,1.5f,"idle",t+i);
        }
    }

    void Majesty(float t)
    {
        if (!queen && Time.unscaledTime>=nextSearch)
        {
            nextSearch=Time.unscaledTime+.25f;
            foreach (var character in Character.GetAllCharacters())
            {
                if (!character || !character.name.StartsWith("Hen",StringComparison.Ordinal)) continue;
                var z=ZDOMan.instance!=null ? ZDOMan.instance.GetZDO(character.GetZDOID()) : null;
                if (z==null || z.GetInt("eds_queen24",0)!=1) continue;
                queen=character;
                break;
            }
        }
        if (!queen) { Hide(30); return; }
        var bird=Get(30,"Hen");
        if (bird==null) return;
        var trs=queen.transform;
        bird.Pose(trs.position,trs.rotation,8f,"idle",t);
        if (!maskedQueen) { queenMask.Hide(trs); maskedQueen=true; }
    }
    bool maskedQueen;

    void Afterlife(float t, Camera cam)
    {
        // Draw an isolated tableau above the terrain only during Render().
        // The layer and temporary activation also keep actors out of the main view.
        if (!portrait)
        {
            var lens=new GameObject("EDS portrait");
            lens.transform.SetParent(stage.transform,false);
            portrait=lens.AddComponent<Camera>();
            portrait.enabled=false;
            portrait.clearFlags=CameraClearFlags.SolidColor;
            portrait.backgroundColor=new Color(.03f,.055f,.11f,1);
            portrait.cullingMask=1<<31;
            portrait.fieldOfView=43f;
            portrait.farClipPlane=14;
            portrait.nearClipPlane=.1f;
            portrait.useOcclusionCulling=false;
            int w=Mathf.Clamp(Mathf.RoundToInt(540*cam.aspect),480,1280);
            frame=new RenderTexture(w,540,24);
            frame.Create();
            portrait.targetTexture=frame;
            var light=new GameObject("EDS key").AddComponent<Light>();
            light.transform.SetParent(lens.transform,false);
            light.transform.localPosition=new Vector3(-1.3f,1.2f,1.8f);
            light.type=LightType.Point;
            light.color=new Color(.86f,.91f,1);
            light.intensity=4;
            light.range=9;
            light.cullingMask=1<<31;
            Get(40,"odin");
            Get(41,"Hen");
            foreach(var node in stage.GetComponentsInChildren<Transform>(true)) node.gameObject.layer=31;
        }
        stage.SetActive(true);
        try
        {
            var pos=cam.transform.position+Vector3.up*1200;
            var facing=Face(cam.transform.forward);
            portrait.transform.SetPositionAndRotation(pos,facing);
            var god=Get(40,"odin");
            if (god!=null)
            {
                float no=t>3f?15*Mathf.Sin((t-3f)*9f):0;
                god.Pose(pos+facing*new Vector3(-.6f,-1.25f,4.3f),facing*Quaternion.Euler(0,172+no,0),
                    1.15f,t<3?"idle":"nonono",t<3?t:t-3);
            }
            if (t>=2.2f)
            {
                var bird=Get(41,"Hen");
                if (bird!=null) bird.Pose(pos+facing*new Vector3(1.15f,-1.75f,6.2f),
                    facing*Quaternion.Euler(0,199,0),Mathf.SmoothStep(.02f,5.4f,(t-2.2f)/.75f),"idle",t);
            }
            else Hide(41);
            portrait.Render();
        }
        finally { stage.SetActive(false); }
    }

    public void Tick(string cue,float elapsed,Player player,Camera camera)
    {
        if (disposed || !camera) return;
        if (cue=="afterlife") { Afterlife(elapsed,camera); return; }
        if (!player) return;
        if (!anchored) Anchor(player,camera);
        switch (cue)
        {
            case "vaccine": Vaccine(elapsed,player); break;
            case "medic": Medic(elapsed,player); break;
            case "visions":
                Vision(0,elapsed,player,camera);
                if (elapsed>=7)
                {
                    Vision(1,elapsed-7,player,camera);
                    Vision(2,elapsed-7,player,camera);
                }
                if (elapsed>=15)
                {
                    Hide(1); Hide(2);
                    Transfigure(elapsed,player);
                }
                break;
            case "kneel": case "choice": case "pardon": case "reject":
                Majesty(elapsed);
                break;
            default:
                Hide(30);
                if (maskedQueen) { queenMask.Restore(); maskedQueen=false; }
                break;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        foreach(var mask in players.Values) mask.Restore();
        queenMask.Restore();
        if (portrait) portrait.targetTexture=null;
        if (frame) { frame.Release(); Object.Destroy(frame); }
        if (stage) { stage.SetActive(false); Object.Destroy(stage); }
    }
}
