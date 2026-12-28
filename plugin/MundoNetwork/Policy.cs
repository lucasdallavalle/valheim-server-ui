using System;

namespace MundoNetwork {
    public class Settings {
        public int revision;
        public bool observe, cadence, pace, adaptive, priority, cleanup;
    }

    public static class Policy {
        public const int Native = 10240;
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
