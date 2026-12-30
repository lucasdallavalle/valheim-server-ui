using System;
class SceneClockTests
{
    static int passed;
    static void Check(bool x) { if(!x)throw new Exception("Failed #" + (passed+1)); passed++; }
    static void Main()
    {
        var c=new SceneClock24();
        Check(!c.Advance("unknown",0));
        Check(!c.Advance("dance",0));
        Check(c.Advance("depart",0)&&!c.Locked(0));
        Check(c.Advance("ritual",4)&&c.Locked(4));
        Check(!c.Advance("ritual",5)&&c.Started==4);
        Check(c.Advance("dance",17)&&c.Locked(18));
        Check(c.Advance("quake",29)&&c.Locked(30));
        Check(c.Advance("kneel",32)&&c.Locked(36));
        Check(!c.Locked(49));
        Check(c.Advance("choice",47)&&!c.Locked(47));
        Check(c.Advance("pardon",65)&&!c.Locked(66));
        Check(c.Advance("return",75)&&!c.Locked(75));
        c.Clear();
        Check(!c.Locked(75)&&!c.Advance("kneel",76));
        Check(c.Advance("ritual",80)&&!c.Locked(106));
        Check(c.Advance("medic",108)&&c.Until==124&&c.Caption(6).Contains("habilidade"));
        Check(c.Advance("vaccine",124)&&c.Until==142&&c.Caption(9).Contains("Cláudio"));
        Check(c.Advance("visions",150)&&c.Until==174&&c.Caption(19).Contains("sempre"));
        foreach(string scene in new[]{"visions","vaccine","afterlife","medic"}) {
            c.Clear();
            Check(c.Advance(scene,0));
            int quiet=0;
            for(int t=0;t<c.Until;t++) {
                string line=c.Caption(t);
                if(line!=null) Check(line.Contains(" · "));
                quiet=line==null?quiet+1:0;
                Check(quiet<=4);
            }
        }
        Check(c.Advance("afterlife",300)&&c.Until==307&&c.Caption(4)!=null);
        var q=new Dialogue25();
        Check(!q.Add("line||")&&!q.Add("line|speaker|")&&!q.Add("other"));
        Check(q.Add("line|Dalinha|Uma")&&q.Add("line|Odin|Duas"));
        Check(q.Tick(1)=="Dalinha"&&q.Text=="Dalinha · Uma");
        Check(q.Tick(2)==null&&q.Text=="Dalinha · Uma");
        Check(q.Tick(4)=="Odin"&&q.Text=="Odin · Duas");
        q.Clear();
        Check(q.Text==null&&q.Tick(10)==null);
        foreach(var cue in new[]{"medic","visions","afterlife","vaccine","injection","Fenrir","Dalinha","Pintinhos","Juiz Troll","Cervo","Foca","Lebre","Encapuzado","Bigodudos","Fiscal de Midgard","Odin","Thor","Observador","Bjorn","quake","choice","reject","pardon","return","depart","dance","kneel","ritual"}) {
            float[] samples=SceneSound25.Render(cue);
            double energy=0;
            foreach(float x in samples) {
                if(float.IsNaN(x) || Math.Abs(x)>1) throw new Exception(cue);
                energy+=x*x;
            }
            Check(samples.Length>=16000 && energy/samples.Length>.0005);
        }
        Console.WriteLine("OK scene checks: "+passed);
    }
}
