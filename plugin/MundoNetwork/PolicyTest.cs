using System;
using MundoNetwork;
class Tests {
    static void Check(bool v) { if(!v) throw new Exception("policy failed"); }
    public static void Main() {
        for(int a=0;a<18;a++)for(int b=0;b<18;b++)for(int c=0;c<18;c++){
            int[] left={a,b,c};
            for(int i=0;i<a+b+c;i++){
                int lane=Policy.Lane(i,left[0],left[1],left[2]);
                if(i%4==0 && left[1]>0)Check(lane==1);
                if(i%4==3 && left[2]>0)Check(lane==2);
                Check(--left[lane]>=0);
            }
            Check(left[0]+left[1]+left[2]==0);
        }
        Check(Policy.Cap(6144,true)==6144 && Policy.Cap(6144,false)==6656);
        Check(Policy.Cap(14336,false)==14336);
        Check(Policy.HoldCleanup(true,2,600,3000,true));
        Check(!Policy.HoldCleanup(true,2,600,8192,true));
        Check(Policy.HoldCleanup(true,2,600,3000,false) && !Policy.HoldCleanup(true,2,600,6500,false));
        Check(Policy.HoldSave(true,true,44.9f) && !Policy.HoldSave(true,true,45));
        Check(!Policy.HoldSave(false,true,1) && !Policy.HoldSave(true,false,1));
        Check(!Policy.Reassign(false,12,1,10) && !Policy.Reassign(true,5,4,10));
        Check(Policy.Reassign(true,10,1,10) && !Policy.Reassign(true,10,1,30));
        Check(!Policy.LinkPressure(false,100,8193,0,0));
        Check(!Policy.LinkPressure(false,null,null,null,null));
        Check(Policy.LinkPressure(true,36,0,100,100));
        Check(Policy.LinkPressure(true,1,0,94,100));
        Check(!Policy.LinkPressure(true,1,0,100,100));
        Check(!Policy.AllowExtraWork(false,true,0) && !Policy.AllowExtraWork(true,false,0));
        Check(!Policy.AllowExtraWork(false,false,8193) && Policy.AllowExtraWork(false,false,70));
        Check(Policy.Budget(false,0,6000,100,1)==10240);
        Check(Policy.Budget(true,0,6000,100,1)==14336);
        Check(Policy.Budget(true,2049,6000,0,1)==10240);
        Check(Policy.Budget(true,0,6000,20000,1)==10240);
        Check(Policy.Budget(true,0,6000,100,-1)==10240);
        Check(Policy.Budget(true,0,6000,100,float.NaN)==10240);
        Check(Policy.Promote(true,false,.1f,3));
        Check(!Policy.Promote(true,true,1,3));
        Check(!Policy.Promote(true,false,.2f,1200));
        Check(Policy.Defer(true,3,299,4096));
        Check(!Policy.Defer(true,3,300,4096) && !Policy.Defer(true,0,10,4096) && !Policy.Defer(true,3,0,8192));
        for(int peers=1;peers<=10;peers++){
            int index=-1;float timer=0;int[] sends=new int[peers];
            for(int tick=0;tick<900;tick++){
                float dt=1f/30;
                if(Policy.Pace(true,peers,index,timer,dt,false)){index=0;timer=-dt;}
                timer+=dt;
                if(index<0){if(timer>.05f){timer=0;index=0;} continue;}
                sends[index++]++;
                if(index==peers)index=-1;
            }
            Check(Math.Abs(sends[0]-sends[peers-1])<=1);
            if(peers==3) Check(sends[0]>=299);
        }
        Check(!Policy.Pace(true,3,-1,.1f,.033f,true));
        Console.WriteLine("PASS policy, queue, priority, cleanup and round robin 1..10");
    }
}
