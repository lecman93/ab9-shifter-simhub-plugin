using AB9ActiveShifter.Core;
using Xunit;

namespace AB9ActiveShifter.Tests
{
    public class VehicleProfileTests
    {
        [Fact]
        public void VehicleTuneOverridesFeelButKeepsTheProfileGateAndGeometry()
        {
            var profile = new ShifterSettings
            {
                Pattern = GatePattern.H4R,
                PatternWidthPct = 72,
                OverallGainPct = 28,
                BaseInertiaPct = 12,
                SeqClickPct = 45
            };
            var vehicle = new ShifterSettings
            {
                Pattern = GatePattern.Sequential,
                PatternWidthPct = 35,
                OverallGainPct = 61,
                BaseInertiaPct = 74,
                SeqClickPct = 82
            };

            ShifterSettings effective = SettingsCloner.Clone(profile);
            SettingsCloner.CopyVehicleTuning(vehicle, effective);

            Assert.Equal(GatePattern.H4R, effective.Pattern);
            Assert.Equal(72, effective.PatternWidthPct);
            Assert.Equal(61.0, effective.OverallGainPct);
            Assert.Equal(74.0, effective.BaseInertiaPct);
            Assert.Equal(82.0, effective.SeqClickPct);
        }

        [Fact]
        public void VehicleConfigurationLookupUsesGameCarAndProfileIdentity()
        {
            var saved = new VehicleConfiguration
            {
                Game = "Assetto Corsa Rally",
                CarModel = "ford_escort_mk2",
                ProfileName = "H4R",
                Settings = new ShifterSettings()
            };
            var store = new ProfileStore
            {
                VehicleConfigurations = new System.Collections.Generic.List<VehicleConfiguration> { saved }
            };

            Assert.Same(saved, store.FindVehicleConfiguration("assetto corsa rally", "FORD_ESCORT_MK2", "h4r"));
            Assert.Null(store.FindVehicleConfiguration("Another Game", "FORD_ESCORT_MK2", "h4r"));
            Assert.Null(store.FindVehicleConfiguration("Assetto Corsa Rally", "FORD_ESCORT_MK2", "6+R"));
        }
    }
}
