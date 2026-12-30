using System;

static class AchievementTests
{
    static int checks;
    static void Check(bool result)
    {
        if (!result) throw new Exception("Failed achievement check " + (checks+1));
        checks++;
    }

    static void Main()
    {
        var session=new AchievementSession26();
        object serverA=new object(), serverB=new object();
        Check(!session.Applies(serverA,true,true,true,true,true));
        session.Attach(serverA);
        for (int mask=0; mask<32; ++mask)
        {
            bool enabled=(mask&1)!=0, ready=(mask&2)!=0, replica=(mask&4)!=0,
                connected=(mask&8)!=0, playing=(mask&16)!=0;
            Check(session.Applies(serverA,enabled,ready,replica,connected,playing)==(mask==31));
            Check(!session.Applies(serverB,enabled,ready,replica,connected,playing));
        }
        session.Attach(null);
        Check(!session.Applies(serverA,true,true,true,true,true));
        Check(!session.Applies(null,true,true,true,true,true));
        session.Attach(serverB);
        Check(!session.Applies(serverA,true,true,true,true,true));
        Check(session.Applies(serverB,true,true,true,true,true));
        Console.WriteLine("Achievement session checks passed: "+checks);
    }
}
