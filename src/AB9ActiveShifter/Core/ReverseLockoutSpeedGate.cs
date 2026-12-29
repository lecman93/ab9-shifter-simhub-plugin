using System;

namespace AB9ActiveShifter.Core
{
    /// <summary>
    /// Hysteretic forward-speed interlock for a reverse-slot lockout. It arms only from a
    /// reported forward gear at 20 km/h, stays latched through neutral while the car is still
    /// moving, and releases below 15 km/h or immediately when reverse is reported. It fails
    /// open when telemetry is missing, stale, stopped, or speed is invalid.
    /// </summary>
    public sealed class ReverseLockoutSpeedGate
    {
        public const double EngageSpeedKmh = 20.0;
        public const double ReleaseSpeedKmh = 15.0;
        public const int MaximumTelemetryAgeMs = EffectComposer.StaleAfterMs;

        private bool _active;

        public bool Active { get { return _active; } }

        public bool Update(bool configured, TelemetryState telemetry, int telemetryAgeMs)
        {
            if (!configured || telemetry == null || !telemetry.GameRunning
                || telemetryAgeMs < 0 || telemetryAgeMs > MaximumTelemetryAgeMs
                || double.IsNaN(telemetry.SpeedKmh) || double.IsInfinity(telemetry.SpeedKmh)
                || telemetry.SpeedKmh < 0)
            {
                _active = false;
                return false;
            }

            string gear = (telemetry.Gear ?? string.Empty).Trim();
            if (IsReverseGear(gear))
            {
                _active = false;
                return false;
            }

            double speed = telemetry.SpeedKmh;
            if (_active)
            {
                // Gear telemetry normally passes through N while the lever is being moved
                // toward reverse. Keep the forward-motion latch through that neutral interval;
                // otherwise the guard would disappear before the reverse detent is reached.
                _active = speed >= ReleaseSpeedKmh;
            }
            else if (IsForwardGear(gear))
            {
                _active = speed >= EngageSpeedKmh;
            }

            return _active;
        }

        public void Reset() { _active = false; }

        private static bool IsForwardGear(string gear)
        {
            if (string.IsNullOrWhiteSpace(gear)) return false;
            int value;
            return int.TryParse(gear, out value) && value > 0;
        }

        private static bool IsReverseGear(string gear)
        {
            if (string.IsNullOrWhiteSpace(gear)) return false;
            string normalized = gear.ToUpperInvariant();
            if (normalized == "R" || normalized == "REVERSE" || normalized == "REV") return true;
            int value;
            return int.TryParse(normalized, out value) && value < 0;
        }
    }
}
