using System;
using System.Collections.Generic;

namespace ValheimUI.Agent
{
    internal sealed class DalinhaAttacks
    {
        private readonly HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);

        // Match the exact trigger chosen in Attack.Start, including combo
        // and randomized variants. Generic interaction triggers do not count.
        internal void Add(Attack attack)
        {
            if (attack == null || attack.m_attackType == Attack.AttackType.None ||
                string.IsNullOrEmpty(attack.m_attackAnimation)) return;
            int variants = attack.m_attackChainLevels > 1
                ? attack.m_attackChainLevels : attack.m_attackRandomAnimations;
            if (variants < 2) names.Add(attack.m_attackAnimation);
            else for (int i = 0; i < variants; i++) names.Add(attack.m_attackAnimation + i);
        }

        internal bool Matches(string trigger) => names.Contains(trigger);
    }
}
