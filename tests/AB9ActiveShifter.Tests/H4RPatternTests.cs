using AB9ActiveShifter.Core;
using Xunit;

namespace AB9ActiveShifter.Tests
{
    public class H4RPatternTests
    {
        private static GateGeometry Geometry(bool mirrorColumns = false, bool mirrorSlots = false)
        {
            return new EngineConfig
            {
                Pattern = GatePattern.H4R,
                MirrorColumns = mirrorColumns,
                MirrorSlots = mirrorSlots
            }.BuildGeometry();
        }

        [Fact]
        public void H4RHasThreeColumnsAndOnlyFourForwardGearsAndReverse()
        {
            GateGeometry g = Geometry();
            Assert.Equal(3, g.ColumnCount);
            Assert.Equal(1, g.GearFor(Column.C1, ShiftDir.Fwd));
            Assert.Equal(2, g.GearFor(Column.C1, ShiftDir.Back));
            Assert.Equal(3, g.GearFor(Column.C2, ShiftDir.Fwd));
            Assert.Equal(4, g.GearFor(Column.C2, ShiftDir.Back));
            Assert.Equal(0, g.GearFor(Column.C3, ShiftDir.Fwd));
            Assert.Equal(8, g.GearFor(Column.C3, ShiftDir.Back));
            Assert.False(g.SlotExists(Column.C3, ShiftDir.Fwd));
        }

        [Fact]
        public void H4RCanMirrorTheReverseSideWithoutChangingGearNumbers()
        {
            GateGeometry g = Geometry(mirrorColumns: true);
            Assert.Equal(8, g.GearFor(Column.C1, ShiftDir.Back));
            Assert.Equal(1, g.GearFor(Column.C3, ShiftDir.Fwd));
            Assert.Equal(2, g.GearFor(Column.C3, ShiftDir.Back));
            Assert.Equal(3, g.GearFor(Column.C2, ShiftDir.Fwd));
            Assert.Equal(4, g.GearFor(Column.C2, ShiftDir.Back));
        }

        [Fact]
        public void H4RUsesOnlyButtonsOneToFourAndEightForReverse()
        {
            for (int button = 0; button < GearOutputConfig.RoleCount; button++)
            {
                bool expected = button == 0 || (button >= 1 && button <= 4) || button == 8;
                Assert.Equal(expected, GearOutputConfig.UsesButton(GatePattern.H4R, button));
            }
        }

        [Fact]
        public void H4RIsAnHPatternAndKeepsItsOwnStoredEnumValue()
        {
            Assert.Equal(7, (int)GatePattern.H4R);
            Assert.True(new ShifterSettings { Pattern = GatePattern.H4R }.IsHPattern);
        }
    }
}
