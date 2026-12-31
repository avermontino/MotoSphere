using MotoSphere.Core.Models;
using MotoSphere.Core.Providers;
using MotoSphere.Core.Storage;
using Xunit;

namespace MotoSphere.Core.Tests;

public sealed class BatteryCalculationsTests
{
    [Theory]
    [InlineData(60000, 59650, 99.42, 0.58)]
    [InlineData(60000, 48000, 80.0, 20.0)]
    [InlineData(50000, 51000, 102.0, 0.0)] // Wear clamps at 0 if full > design
    public void CalculateHealth_ComputesAccuratePercentages(int design, int full, double expectedHealth, double expectedWear)
    {
        var (health, wear) = WindowsBatteryProvider.CalculateHealth(design, full);
        Assert.Equal(expectedHealth, health);
        Assert.Equal(expectedWear, wear);
    }

    [Theory]
    [InlineData(null, 50000)]
    [InlineData(60000, null)]
    [InlineData(0, 50000)]
    public void CalculateHealth_ReturnsNullForInvalidInputs(int? design, int? full)
    {
        var (health, wear) = WindowsBatteryProvider.CalculateHealth(design, full);
        Assert.Null(health);
        Assert.Null(wear);
    }

    [Fact]
    public void AppSettings_DefaultMinimizeToTrayIsFalse()
    {
        Assert.False(AppSettings.Default.MinimizeToTray);
        Assert.False(AppSettings.Default.StartWithWindows);
        Assert.False(AppSettings.Default.LaunchMinimized);
    }

    [Fact]
    public void ResolvePowerRate_ChargingPositiveHardwareRate()
    {
        var r = WindowsBatteryProvider.ResolvePowerRate(true, 15000, true, false, true, 30000, DateTimeOffset.Now);
        Assert.Equal(15000, r.RateMw);
        Assert.Equal(15.0, r.RateWatts);
        Assert.False(r.IsEstimated);
        Assert.Equal("Hardware Rate", r.SourceLabel);
        Assert.Equal("+ 15.00 W", r.DisplayText);
    }

    [Fact]
    public void ResolvePowerRate_DischargingPreservesNegativeSign()
    {
        var r = WindowsBatteryProvider.ResolvePowerRate(true, -8000, false, true, false, 30000, DateTimeOffset.Now);
        Assert.Equal(-8000, r.RateMw);
        Assert.Equal(-8.0, r.RateWatts);
        Assert.False(r.IsEstimated);
        Assert.Equal("- 8.00 W", r.DisplayText);
    }

    [Fact]
    public void ResolvePowerRate_DischargingNormalizesPositiveAcpiMagnitude()
    {
        var r = WindowsBatteryProvider.ResolvePowerRate(true, 8500, false, true, false, 30000, DateTimeOffset.Now);
        Assert.Equal(-8500, r.RateMw);
        Assert.Equal(-8.5, r.RateWatts);
        Assert.Equal("- 8.50 W", r.DisplayText);
    }

    [Fact]
    public void ResolvePowerRate_AcIdleReportsZeroHonestIdle()
    {
        var r = WindowsBatteryProvider.ResolvePowerRate(true, 0, false, false, true, 45170, DateTimeOffset.Now);
        Assert.Equal(0, r.RateMw);
        Assert.Equal(0.0, r.RateWatts);
        Assert.False(r.IsEstimated);
        Assert.Equal("Idle (Holding on AC)", r.SourceLabel);
        Assert.Equal("0.00 W", r.DisplayText);
    }

    [Fact]
    public void ResolvePowerRate_UnknownOrZeroActiveRateWithoutBaselineIsUnavailable()
    {
        int unknown = unchecked((int)0x80000000);
        var r1 = WindowsBatteryProvider.ResolvePowerRate(true, unknown, false, true, false, 40000, DateTimeOffset.Now);
        Assert.Null(r1.RateMw);
        Assert.Null(r1.RateWatts);
        Assert.Equal("Rate Unavailable", r1.DisplayText);

        var r2 = WindowsBatteryProvider.ResolvePowerRate(true, 0, true, false, true, 40000, DateTimeOffset.Now);
        Assert.Null(r2.RateMw);
        Assert.Null(r2.RateWatts);
        Assert.Equal("Rate Unavailable", r2.DisplayText);

        var r3 = WindowsBatteryProvider.ResolvePowerRate(false, 0, false, false, false, null, DateTimeOffset.Now);
        Assert.Null(r3.RateWatts);
        Assert.Equal("Rate Unavailable", r3.DisplayText);
    }

    [Fact]
    public void ResolvePowerRate_FallbackEstimatesFromSuccessiveCapacitySamples()
    {
        var t0 = DateTimeOffset.Now;
        var t1 = t0.AddSeconds(60); // 1 minute = 1/60 hour

        // Charging: +250 mWh in 1 min => +15000 mW = +15.00 W estimated
        var prevChg = new WindowsBatteryProvider.CapacitySample(t0, 30000, true, false);
        var rChg = WindowsBatteryProvider.ResolvePowerRate(true, 0, true, false, true, 30250, t1, prevChg);
        Assert.True(rChg.IsEstimated);
        Assert.Equal(15.0, rChg.RateWatts);
        Assert.Equal("Estimated Charging Rate", rChg.SourceLabel);
        Assert.Equal("+ 15.00 W", rChg.DisplayText);

        // Discharging: -150 mWh in 1 min => -9000 mW = -9.00 W estimated
        var prevDis = new WindowsBatteryProvider.CapacitySample(t0, 30000, false, true);
        var rDis = WindowsBatteryProvider.ResolvePowerRate(true, unchecked((int)0x80000000), false, true, false, 29850, t1, prevDis);
        Assert.True(rDis.IsEstimated);
        Assert.Equal(-9.0, rDis.RateWatts);
        Assert.Equal("Estimated Discharging Rate", rDis.SourceLabel);
        Assert.Equal("- 9.00 W", rDis.DisplayText);
    }

    [Fact]
    public void BatteryCalculations_HealthClampWorks()
    {
        var (health, wear) = WindowsBatteryProvider.CalculateHealth(60000, 59650);
        Assert.Equal(99.42, health);
        Assert.Equal(0.58, wear);
    }

    [Theory]
    [InlineData(true, true, false, 50, "Charging")]
    [InlineData(false, false, true, 50, "Discharging")]
    [InlineData(true, false, false, 100, "Full")]
    [InlineData(true, false, false, 76, "Not Charging")]
    public void ResolveChargingState_HandlesAllStates(bool ac, bool chg, bool dis, double pct, string expected)
    {
        Assert.Equal(expected, WindowsBatteryProvider.ResolveChargingState(ac, chg, dis, pct));
    }
}

public sealed class LocalAppStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly LocalAppStore _store;

    public LocalAppStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"motosphere-test-{Guid.NewGuid():N}");
        _store = new LocalAppStore(_tempDir);
    }

    [Fact]
    public void Settings_PersistAndClampPollingInterval()
    {
        var saved = AppSettings.Default with
        {
            Theme = ThemeMode.Dark,
            PollingIntervalSeconds = 1, // should clamp to 2
            MinimizeToTray = true
        };
        _store.SaveSettings(saved);

        var loaded = _store.LoadSettings();
        Assert.Equal(ThemeMode.Dark, loaded.Theme);
        Assert.Equal(2, loaded.PollingIntervalSeconds);
        Assert.True(loaded.MinimizeToTray);
        Assert.False(loaded.StartWithWindows);
    }

    [Fact]
    public void ResetSettings_RestoresDefaults()
    {
        _store.SaveSettings(AppSettings.Default with { Theme = ThemeMode.Light, NotificationsEnabled = false });
        var reset = _store.ResetSettings();
        Assert.Equal(ThemeMode.System, reset.Theme);
        Assert.True(reset.NotificationsEnabled);
    }

    [Fact]
    public void History_AppendLoadAndClearWorkProperly()
    {
        Assert.Empty(_store.LoadHistory());
        _store.AppendHistoryPoint(new BatteryHistoryPoint(DateTimeOffset.Now, 76.2, -5.4, null, false, "Discharging"));
        var list = _store.LoadHistory();
        Assert.Single(list);
        Assert.Equal(76.2, list[0].Percent);
        Assert.Null(list[0].TemperatureCelsius); // Never fabricated!

        _store.ClearHistory();
        Assert.Empty(_store.LoadHistory());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
    }
}

public sealed class OperationSafetyTests
{
    [Fact]
    public void OperationResult_FailureNeverReportsOk()
    {
        var fail = OperationResult<string>.Fail(OperationStatus.Unsupported, "Not supported by firmware.");
        Assert.False(fail.Ok);
        Assert.Equal(OperationStatus.Unsupported, fail.Status);
    }

    [Fact]
    public void ChargeLimitModel_UnsupportedStateRemainsDisabled()
    {
        var state = new ChargeLimitState(
            Supported: false,
            Capability: CapabilityStatus.Unsupported,
            StatusLabel: "Not Supported",
            Reason: "EnergyDrv not detected.",
            ConservationEnabled: false,
            RapidChargeSupported: false,
            ActiveMode: "Unknown",
            RawStatusHex: "Unavailable"
        );
        Assert.False(state.Supported);
        Assert.Equal("Unknown", state.ActiveMode);
    }

    [Theory]
    [InlineData(0x00860022u, true, true)]
    [InlineData(0x00860000u, false, true)]
    [InlineData(0x00000000u, false, false)]
    public void EnergyDrv_DecodeBatteryMode_MatchesVerifiedGbmdBits(uint raw, bool expectedConservation, bool expectedRapidSupported)
    {
        var decoded = LenovoEnergyDrvClient.DecodeBatteryMode(raw);
        Assert.Equal(expectedConservation, decoded.ConservationEnabled);
        Assert.Equal(expectedRapidSupported, decoded.RapidChargeSupported);
    }

    [Theory]
    [InlineData(0x00004AC0u, true, false)]
    [InlineData(0x00004EC0u, true, true)]
    [InlineData(0x00000000u, false, false)]
    public void EnergyDrv_DecodeFnLock_MatchesVerifiedHalsBits(uint raw, bool expectedSupported, bool expectedEnabled)
    {
        var decoded = LenovoEnergyDrvClient.DecodeFnLock(raw);
        Assert.Equal(expectedSupported, decoded.Supported);
        Assert.Equal(expectedEnabled, decoded.Enabled);
    }
}
