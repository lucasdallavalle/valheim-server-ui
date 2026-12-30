using System;

namespace MundoNetwork {
    public class Settings {
        public int revision;
        public bool creatureQueue, aging, congestion, owners, ashBatch;
        public bool observe, cadence, pace, adaptive, priority, cleanup, smartSave, profile, balance, preGenerate;
        public int zoneX,zoneY,request;
    }

    public static class Policy {
        public static bool HoldSave(bool enabled,bool busy,float elapsed){
            return enabled && busy && elapsed>=0 && elapsed<45;
        }
        public static bool Reassign(bool enabled,int source,int dest,float meters){
            return enabled && source-dest>=5 && meters<25;
        }
        // Preserve native send opportunities even if the queue has almost filled the budget.
        public static int Cap(int previous, bool congested) {
            return congested ? Math.Max(6144,previous-1024) : Math.Min(14336,previous+512);
        }
        public static int Lane(int index,int urgent,int old,int normal) {
            if(old>0 && index%4==0)return 1;
            if(normal>0 && index%4==3)return 2;
            return urgent>0?0:old>0?1:2;
        }
        public static bool HoldCleanup(bool enabled,int peers,float age,long mb,bool busy) {
            return enabled && peers>0 && mb>0 && mb<8192 && (mb<6144 || busy || age<180);
        }
        public const int Native = 10240;
        public static bool LinkPressure(bool sampled, double? delay, int? pending, double? quality, double? remote) {
            return sampled && (delay>35 || pending>8192 || quality<95 || remote<95);
        }
        public static bool AllowExtraWork(bool overloaded, bool linkPressure, int queued) {
            return !overloaded && !linkPressure && queued>=0 && queued<=Native-2048;
        }
        // Never grant more than the measured in-flight bytes. Pending traffic still counts.
        public static int Budget(bool enabled, int pending, int flight, long queueUs, float quality) {
            if (!enabled || pending < 0 || flight <= 0 || queueUs < 0 ||
                queueUs > 15000 || pending > 2048 || !(quality >= .98f)) return Native;
            return Native + Math.Min(flight,4096);
        }
        public static bool Pace(bool enabled, int peers, int index, float timer, float dt, bool pressure) {
            return enabled && !pressure && peers >= 2 && index == -1 && dt > 0 && dt < .045f && timer + dt > .05f;
        }
        public static bool Defer(bool enabled, int peers, float elapsed, long workingMB) {
            return enabled && peers > 0 && elapsed >= 0 && elapsed < 300 && workingMB > 0 && workingMB < 8192;
        }
        public static bool Promote(bool active, bool newerOwner, float age, float distanceSq) {
            return age >= 0 && age < .75f && (newerOwner || (active && distanceSq <= 32*32));
        }
    }
}
