using AB9ActiveShifter.Core;

namespace AB9ActiveShifter
{
    public static partial class DefaultProfiles
    {
        /// <summary>
        /// The user's short-throw H tune captured on 2026-10-08: tight slots, a detent
        /// crossover, and its own base resistance. Session and machine facts stay local.
        /// </summary>
        private static ShifterSettings SportShortThrow()
        {
            ShifterSettings s = ShortThrow();
            s.BaseFrictionPct = 35;
            s.DamperCoeff = 3515;
            s.DetentHoldPct = 50;
            s.DetentPullPct = 40;
            s.DetentResistPct = 25;
            s.FloatShiftingEnabled = true;
            s.MouthDepth = 5271;
            s.MouthOpenPct = 81;
            s.PatternWidthPct = 65;
            s.SlotHalfWidth = 468;
            return s;
        }

        /// <summary>
        /// The user's compact five-speed sport tune captured on 2026-11-01. Its wall force
        /// and bite are scaled together to preserve the standard gate's gradient at 40% width;
        /// Presets applies the shared balanced Effects tune.
        /// </summary>
        private static ShifterSettings FiveRSportShortThrow()
        {
            ShifterSettings s = SportShortThrow();
            s.Pattern = GatePattern.H5R;
            // Keep the compact 40% column spacing and the narrow 468-count free corridor.
            // At this spacing geometry caps the wall face at 2590 counts. Scale the pin force
            // to 55% so the wall gradient (55 / 2590) matches the standard 80 / 3816 tune.
            // This also leaves real headroom for velocity damping instead of saturating the
            // combined wall + damping force at the 10,000 DI device limit.
            s.PatternWidthPct = 40;
            s.ColumnPinForcePct = 55;
            // Keep rebound energy low on the compact gate. Its static wall gradient is already
            // matched to the standard tune above; these are the dynamic stability terms.
            s.WallYieldPct = 25;
            s.WallFrictionPct = 12;
            s.ReleaseDepth = 26731;
            return s;
        }

    }
}
