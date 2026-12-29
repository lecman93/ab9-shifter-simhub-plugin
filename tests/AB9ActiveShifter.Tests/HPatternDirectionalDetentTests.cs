using AB9ActiveShifter.Core;
using Xunit;

namespace AB9ActiveShifter.Tests
{
    /// <summary>
    /// The compact ACR 5+R / 6+R gates distinguish the effort of engaging a gear from
    /// the effort of pulling it back out. The asymmetry is velocity-keyed and disappears
    /// at rest; the base detent curve remains unchanged for other patterns.
    /// </summary>
    public class HPatternDirectionalDetentTests
    {
        private const int Center = GateGeometry.AxisCenter;

        private static EngineConfig Config(GatePattern pattern)
        {
            return new EngineConfig
            {
                Pattern = pattern,
                OverallGainPct = 100,
                PolarityConfirmed = true,
                DetentResistPct = 25,
                DetentPullPct = 40,
                DetentHoldPct = 50
            };
        }

        private static int AtFraction(EngineConfig cfg, ShiftDir direction, double fraction)
        {
            int span = Center - cfg.EngageDepth;
            int depth = (int)System.Math.Round(span * fraction);
            return direction == ShiftDir.Fwd ? Center - depth : Center + depth;
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void EntryFaceIsFirmerWhenMovingIntoTheSlot(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Fwd, 0.30);

            int staticForce = composer.SlotForceAt(ShiftDir.Fwd, y, false);
            int entryForce = composer.SlotForceAt(ShiftDir.Fwd, y, false, vy: -6000);

            Assert.True(entryForce > staticForce);
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void SeatedHoldRelaxesWhenMovingOutOfTheSlot(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Fwd, 0.95);

            int staticForce = composer.SlotForceAt(ShiftDir.Fwd, y, false);
            int exitForce = composer.SlotForceAt(ShiftDir.Fwd, y, false, vy: 6000);

            Assert.True(staticForce < 0);
            Assert.True(exitForce < 0);
            Assert.True(System.Math.Abs(exitForce) < System.Math.Abs(staticForce));
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void DirectionalFeelIsMirroredForReverseSlots(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Back, 0.30);

            int staticForce = composer.SlotForceAt(ShiftDir.Back, y, false);
            int entryForce = composer.SlotForceAt(ShiftDir.Back, y, false, vy: 6000);

            Assert.True(entryForce < staticForce);
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void ReverseSlotHoldAlsoRelaxesWhenMovingOut(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Back, 0.95);

            int staticForce = composer.SlotForceAt(ShiftDir.Back, y, false);
            int exitForce = composer.SlotForceAt(ShiftDir.Back, y, false, vy: -6000);

            Assert.True(staticForce > 0);
            Assert.True(exitForce > 0);
            Assert.True(System.Math.Abs(exitForce) < System.Math.Abs(staticForce));
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void NoDirectionalChangeAtRestOrBelowIntentDeadband(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Fwd, 0.30);
            int baseline = composer.SlotForceAt(ShiftDir.Fwd, y, false);

            Assert.Equal(baseline, composer.SlotForceAt(ShiftDir.Fwd, y, false, vy: 800));
            Assert.Equal(baseline, composer.SlotForceAt(ShiftDir.Fwd, y, false, vy: 0));
        }

        [Fact]
        public void OtherHPatternsKeepTheirExistingStaticDetentCurve()
        {
            EngineConfig cfg = Config(GatePattern.H7R);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Fwd, 0.30);

            Assert.Equal(
                composer.SlotForceAt(ShiftDir.Fwd, y, false),
                composer.SlotForceAt(ShiftDir.Fwd, y, false, vy: -20000));
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void HardLockoutWallDoesNotReceiveTheDirectionalEntryBoost(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            cfg.LockoutMode = LockoutMode.HotkeyToggle;
            cfg.LockoutPlacement = LockoutPlacement.Slot;
            cfg.LockoutSlotGear = 8;
            cfg.LockoutSlotDirection = LockoutSlotDirection.Entry;
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            GateGeometry geometry = cfg.BuildGeometry();
            ShiftDir direction = geometry.LockoutSlotDir;
            int y = AtFraction(cfg, direction, 0.30);
            int entryVelocity = direction == ShiftDir.Fwd ? -20000 : 20000;

            // With a hard lockout on R, the border force is supplied by the lockout itself.
            // The gear-entry modifier must not silently increase that safety barrier.
            int staticForce = composer.SlotForceAt(direction, y, false, geometry.LockoutSlotColumn);
            int movingForce = composer.SlotForceAt(
                direction, y, false, geometry.LockoutSlotColumn, 1, entryVelocity);
            Assert.Equal(staticForce, movingForce);
        }

        [Theory]
        [InlineData(GatePattern.H5R)]
        [InlineData(GatePattern.H6R)]
        public void MutedGrindDoesNotReceiveTheDirectionalSnick(GatePattern pattern)
        {
            EngineConfig cfg = Config(pattern);
            ForceComposer composer = new ForceComposer(cfg.BuildGeometry(), cfg);
            int y = AtFraction(cfg, ShiftDir.Fwd, 0.30);

            Assert.Equal(
                composer.SlotForceAt(ShiftDir.Fwd, y, true),
                composer.SlotForceAt(ShiftDir.Fwd, y, true, vy: -20000));
        }
    }
}
