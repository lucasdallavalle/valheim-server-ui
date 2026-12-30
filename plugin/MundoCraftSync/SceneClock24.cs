using System;

// Server cues are a closed vocabulary. Deadlines also apply if the next RPC is lost.
internal sealed class SceneClock24
{
    internal string Cue { get; private set; }
    public bool Ritual { get; private set; }
    internal float Started, Phase, Until;
    internal bool Advance(string next, float now)
    {
        bool chain = Ritual && now < Until;
        float limit;
        bool ritual=false;
        switch(next)
        {
            case "vaccine": limit=18; break;
            case "medic": limit=16; break;
            case "visions": limit=24; break;
            case "afterlife": limit=7; break;
            case "depart": ritual=true; chain=false; limit=18; break;
            case "ritual": ritual=true; chain=false; limit=25; break;
            case "dance": case "quake": case "kneel": case "choice": case "pardon": case "reject":
                if (!chain) return false;
                ritual=true;
                limit=next=="choice"?35:25;
                break;
            case "return": ritual=true; limit=15; break;
            default: return false;
        }
        if (Cue==next && now<Until) return false;
        if (!ritual || !chain) Started=now;
        Cue=next;
        Ritual=ritual;
        Phase=now;
        Until=now+limit;
        return true;
    }
    internal bool Locked(float now)
    {
        return Ritual && now < Until && now-Started < 45 &&
            (Cue=="ritual" || Cue=="dance" || Cue=="quake" || Cue=="kneel");
    }
    internal void Clear() { Cue=null; Ritual=false; Until=0; }
    internal string Caption(float age)
    {
        switch (Cue)
        {
            case "vaccine":
                if(age<5) return "Enfermeiro Cláudio · Sua carteira de vacinação está desatualizada.";
                if(age<10) return "Enfermeiro Cláudio · Pode relaxar o braço.";
                if(age<14) return "Enfermeiro Cláudio · É só uma picadinha.";
                return "Enfermeiro Cláudio · O SUS agradece a sua colaboração.";
            case "medic":
                if(age<4) return "Socorrista · Abre espaço! Deixa eu ver esse viking.";
                if(age<10) return "Socorrista · Paciente apresenta quadro grave de falta de habilidade.";
                return "Socorrista · Atestado de 3 dias concedido.";
            case "visions":
                if(age<5) return "Dalinha · Viu alguma coisa ali?";
                if(age<7) return null;
                if(age<12) return "Dalinha · Olha de novo. Agora são duas.";
                if(age<15) return null;
                if(age<19) return "Dalinha · E teus amigos?";
                return "Dalinha · Eles sempre foram assim.";
            case "afterlife":
                return age<3 ? "Odin · Vim te buscar." : "Odin · Ainda não. Você tem uma dívida com ela.";
        }
        return null;
    }
}

// Kept independent of the camera. The final line can arrive immediately before stop.
internal sealed class Dialogue25
{
    readonly System.Collections.Generic.Queue<string> pending = new System.Collections.Generic.Queue<string>();
    internal string Text;
    internal float Until;
    internal void Clear() { pending.Clear(); Text=null; }
    internal bool Add(string packet)
    {
        if (packet==null || packet.Length>512 || !packet.StartsWith("line|", StringComparison.Ordinal)) return false;
        int cut=packet.IndexOf('|',5);
        if (cut<=5 || cut==packet.Length-1) return false;
        if (pending.Count>=3) pending.Dequeue();
        pending.Enqueue(packet.Substring(5,cut-5)+" · "+packet.Substring(cut+1));
        return true;
    }
    internal string Tick(float now)
    {
        if (Text!=null && now<Until) return null;
        Text=null;
        if (pending.Count==0) return null;
        Text=pending.Dequeue();
        Until=now+Math.Min(5f,Math.Max(3f,Text.Length*.055f));
        return Text.Substring(0,Text.IndexOf(" · ",StringComparison.Ordinal));
    }
}

internal static class SceneSound25
{
    internal static float[] Render(string cue)
    {
        bool buzz=cue=="vaccine", cluck=cue=="visions" || cue=="kneel" || cue=="Dalinha" || cue=="choice";
        bool chirp=cue=="Pintinhos" || cue=="Lebre" || cue=="Foca" || cue=="injection";
        bool pulse=cue=="medic";
        bool howl=cue=="Fenrir" || cue=="Cervo" || cue=="Bjorn";
        bool knock=cue=="Juiz Troll" || cue=="Fiscal de Midgard" || cue=="Bigodudos" || cue=="dance";
        bool wind=cue=="Observador" || cue=="Encapuzado" || cue=="afterlife" || cue=="depart";
        const int rate=16000;
        int seconds=buzz ? 5 : cluck || chirp || knock || pulse ? 2 : 3;
        var samples=new float[rate*seconds];
        var random=new System.Random(574);
        double phase=0,low=0;
        for(int i=0;i<samples.Length;i++)
        {
            double t=i/(double)rate;
            double noise=random.NextDouble()*2-1;
            low=low*.962+noise*.038;
            double value;
            if(buzz)
            {
                phase+=2*Math.PI*(395+45*Math.Sin(5*t)+14*Math.Sin(27*t)+t*7)/rate;
                value=(Math.Sin(phase)+.32*Math.Sin(2*phase)+noise*.08)*(.13+.07*Math.Cos(2.4*t));
            }
            else if(cluck)
            {
                double x=t%.31;
                phase+=2*Math.PI*(780+190*Math.Sin(x*37)-x*1500)/rate;
                value=t<1.1 && x<.17 ? (.37*Math.Sin(phase)+.15*noise)*Math.Sin(Math.PI*x/.17) : 0;
            }
            else if(chirp || pulse)
            {
                double x=t%(pulse ? .76 : .32);
                phase+=2*Math.PI*(pulse ? 920 : 1550+370*Math.Sin(36*x))/rate;
                value=x<.14 ? .33*Math.Sin(phase)*Math.Sin(Math.PI*x/.14) : 0;
            }
            else if(howl || wind)
            {
                phase+=2*Math.PI*((wind ? 310 : cue=="Bjorn" ? 85 : 225)+65*Math.Sin(1.65*t))/rate;
                value=(low*1.8+Math.Sin(phase)*(wind ? .055 : .28)+Math.Sin(phase*2)*.06)*Math.Sin(Math.PI*t/seconds);
            }
            else if(knock)
            {
                double x=t%(cue=="Juiz Troll" ? .85 : .42);
                value=(.55*Math.Sin(2*Math.PI*102*x)+.32*noise)*Math.Exp(-18*x);
            }
            else value=(low*3.8+noise*.22*Math.Exp(-9*t))*Math.Exp(-1.35*t);
            value=Math.Max(-1,Math.Min(1,value));
            samples[i]=(float)(value*Math.Min(1,Math.Min(t*40,(seconds-t)*8)));
        }
        return samples;
    }
}
