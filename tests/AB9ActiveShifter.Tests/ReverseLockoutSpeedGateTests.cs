using AB9ActiveShifter.Core;
using Xunit;

namespace AB9ActiveShifter.Tests
{
    public class ReverseLockoutSpeedGateTests
    {
        private static TelemetryState Telemetry(double speed, string gear = "3")
        {
            return new TelemetryState { GameRunning = true, SpeedKmh = speed, Gear = gear };
        }

        [Fact]
        public void ArmsOnlyAtTwentyAndReleasesBelowFifteen()
        {
            var gate = new ReverseLockoutSpeedGate();
            Assert.False(gate.Update(true, Telemetry(19.9), 10));
            Assert.True(gate.Update(true, Telemetry(20.0), 10));
            Assert.True(gate.Update(true, Telemetry(15.0), 10));
            Assert.False(gate.Update(true, Telemetry(14.9), 10));
            Assert.False(gate.Update(true, Telemetry(19.9), 10));
        }

        [Theory]
        [InlineData("R")]
        [InlineData("N")]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("")]
        public void NeverArmsInReverseNeutralOrUnknownGear(string gear)
        {
            var gate = new ReverseLockoutSpeedGate();
            Assert.False(gate.Update(true, Telemetry(80, gear), 10));
        }

        [Fact]
        public void HoldsTheForwardLatchThroughNeutralButDropsItInReverse()
        {
            var gate = new ReverseLockoutSpeedGate();
            Assert.True(gate.Update(true, Telemetry(30, "3"), 10));
            Assert.True(gate.Update(true, Telemetry(25, "N"), 10));
            Assert.False(gate.Update(true, Telemetry(25, "R"), 10));
            Assert.False(gate.Update(true, Telemetry(25, "N"), 10));
        }

        [Fact]
        public void FailsOpenWhenTelemetryIsMissingStaleOrGameIsStopped()
        {
            var gate = new ReverseLockoutSpeedGate();
            Assert.True(gate.Update(true, Telemetry(30), 10));
            Assert.False(gate.Update(true, Telemetry(30), 501));
            Assert.False(gate.Active);

            var stopped = Telemetry(30);
            stopped.GameRunning = false;
            Assert.False(gate.Update(true, stopped, 10));
            Assert.False(gate.Update(true, null, 10));
        }

        [Fact]
        public void DisabledConfigurationAlwaysResetsTheGate()
        {
            var gate = new ReverseLockoutSpeedGate();
            Assert.True(gate.Update(true, Telemetry(30), 10));
            Assert.False(gate.Update(false, Telemetry(30), 10));
            Assert.False(gate.Active);
        }
    }
}
