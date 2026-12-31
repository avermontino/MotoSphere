import { useCallback, useEffect, useMemo, useState } from 'react';
import {
  BatteryCharging,
  BatteryFull,
  BatteryLow,
  CheckCircle2,
  HeartPulse,
  Info,
  PlugZap,
  RefreshCw,
  ShieldCheck,
} from 'lucide-react';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { motoApi } from '../services/bridge';
import type {
  BatteryHistoryPoint,
  BatteryTelemetry,
  ChargeLimitState,
  SystemPowerPlanInfo,
} from '../types/api';
import { formatMwhToWh, formatSignedWatts } from '../utils/format';
import {
  CapabilityBadge,
  InfoRow,
  ProgressBar,
  SectionHeader,
  StatusBadge,
} from '../components/UiPrimitives';

interface Props {
  pollingSeconds: number;
  notify: (type: 'ok' | 'error' | 'info', message: string) => void;
}

export function BatteryPowerPage({ pollingSeconds, notify }: Props) {
  const [battery, setBattery] = useState<BatteryTelemetry | null>(null);
  const [planInfo, setPlanInfo] = useState<SystemPowerPlanInfo | null>(null);
  const [chargeLimit, setChargeLimit] = useState<ChargeLimitState | null>(null);
  const [history, setHistory] = useState<BatteryHistoryPoint[]>([]);
  const [loading, setLoading] = useState(true);
  const [switchingChargeMode, setSwitchingChargeMode] = useState(false);

  const loadAll = useCallback(async () => {
    try {
      const [bat, plan, lim, hist] = await Promise.all([
        motoApi.getBatteryTelemetry(),
        motoApi.getPowerPlanInfo(),
        motoApi.getChargeLimit(),
        motoApi.getBatteryHistory(),
      ]);
      setBattery(bat);
      setPlanInfo(plan);
      setChargeLimit(lim);
      setHistory(hist);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed loading battery telemetry.');
    } finally {
      setLoading(false);
    }
  }, [notify]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  useEffect(() => {
    const id = setInterval(async () => {
      try {
        const [bat, plan, lim, hist] = await Promise.all([
          motoApi.getBatteryTelemetry(),
          motoApi.getPowerPlanInfo(),
          motoApi.getChargeLimit(),
          motoApi.getBatteryHistory(),
        ]);
        setBattery(bat);
        setPlanInfo(plan);
        setChargeLimit(lim);
        setHistory(hist);
      } catch {
        // Keep last valid telemetry during background poll.
      }
    }, Math.max(2, pollingSeconds) * 1000);
    return () => clearInterval(id);
  }, [pollingSeconds]);

  const handleSetConservation = async (enabled: boolean) => {
    if (!chargeLimit?.supported) return;
    if (chargeLimit.conservationEnabled === enabled) {
      notify('info', enabled ? 'Conservation Mode (~80%) is already active.' : 'No Limit mode is already active.');
      return;
    }
    setSwitchingChargeMode(true);
    try {
      const res = await motoApi.setConservationMode(enabled);
      if (res.data) setChargeLimit(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
      setTimeout(() => {
        void motoApi.getBatteryTelemetry().then(setBattery).catch(() => {});
      }, 600);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed changing charging mode.');
    } finally {
      setSwitchingChargeMode(false);
    }
  };

  const chartData = useMemo(
    () =>
      history.slice(-60).map((pt) => ({
        time: new Date(pt.timestamp).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }),
        percent: pt.percent,
        rateWatts: pt.rateWatts,
        temp: pt.temperatureCelsius,
      })),
    [history]
  );

  const hasTempData = useMemo(() => chartData.some((d) => d.temp !== null && d.temp !== undefined), [chartData]);

  if (loading) {
    return (
      <div className="space-y-4">
        <div className="h-8 w-56 animate-pulse rounded-lg bg-zinc-200 dark:bg-zinc-800" />
        <div className="h-44 animate-pulse rounded-xl bg-zinc-200 dark:bg-zinc-800" />
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
          <div className="h-56 animate-pulse rounded-xl bg-zinc-200 dark:bg-zinc-800" />
          <div className="h-56 animate-pulse rounded-xl bg-zinc-200 dark:bg-zinc-800" />
        </div>
      </div>
    );
  }

  const BatteryIcon = !battery?.present
    ? BatteryLow
    : battery.isCharging
    ? BatteryCharging
    : battery.chargePercent >= 95
    ? BatteryFull
    : BatteryLow;

  const rateColor =
    battery?.rateWatts === null || battery?.rateWatts === undefined
      ? 'text-zinc-500'
      : battery.rateWatts > 0
      ? 'text-emerald-600 dark:text-emerald-400'
      : battery.rateWatts < 0
      ? 'text-amber-600 dark:text-amber-400'
      : 'text-zinc-700 dark:text-zinc-200';

  return (
    <div className="space-y-6 pb-8">
      <SectionHeader
        title="Battery & Power"
        subtitle="Real Win32 & EnergyDrv telemetry, Conservation Mode (~80%), and Windows power info"
        action={
          <button className="mp-btn-secondary" onClick={() => void loadAll()}>
            <RefreshCw className="h-4 w-4" /> Refresh
          </button>
        }
      />

      {/* Battery Overview Hero */}
      <div className="mp-card p-6">
        {battery?.present ? (
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1.1fr_1.4fr]">
            <div className="flex flex-col justify-between">
              <div className="flex items-start justify-between">
                <div>
                  <div className="flex items-center gap-2 text-xs font-medium text-zinc-500 dark:text-zinc-400">
                    <BatteryIcon className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
                    <span>{battery.deviceId} · {battery.chemistry}</span>
                  </div>
                  <div className="mt-2 font-display text-5xl font-semibold tracking-tight">
                    {battery.chargePercent.toFixed(0)}
                    <span className="ml-1 text-2xl font-normal text-zinc-400">%</span>
                  </div>
                </div>
                <div className="flex flex-col items-end gap-2">
                  <StatusBadge
                    tone={
                      battery.isCritical
                        ? 'danger'
                        : battery.isCharging
                        ? 'ok'
                        : battery.isAcOnline
                        ? 'info'
                        : 'warn'
                    }
                  >
                    {battery.chargingState}
                  </StatusBadge>
                  <StatusBadge tone={battery.isAcOnline ? 'ok' : 'muted'}>
                    <PlugZap className="h-3.5 w-3.5" />
                    {battery.isAcOnline ? 'AC Connected' : 'On Battery'}
                  </StatusBadge>
                </div>
              </div>
              <div className="mt-5">
                <ProgressBar
                  percent={battery.chargePercent}
                  tone={battery.chargePercent < 20 ? 'danger' : battery.isCharging ? 'ok' : 'accent'}
                />
                <div className="mt-2 flex items-center justify-between text-xs text-zinc-500 dark:text-zinc-400">
                  <span>Source: {battery.dataSource}</span>
                  <span>Est. Time: {battery.estimatedTimeLabel}</span>
                </div>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
              <div
                className="mp-subtle p-3.5"
                title={
                  battery.rateIsEstimated
                    ? 'Estimated from successive capacity readings because hardware rate was unavailable or 0.'
                    : 'Signed rate reported by Windows IOCTL_BATTERY_QUERY_STATUS (+ charging / − discharging).'
                }
              >
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Power Rate</div>
                <div className={`mt-1 font-mono text-lg font-semibold ${rateColor}`}>
                  {battery.rateDisplayText || formatSignedWatts(battery.rateWatts)}
                </div>
                <div
                  className={`mt-0.5 text-[10px] ${
                    battery.rateIsEstimated
                      ? 'font-medium text-amber-600 dark:text-amber-400'
                      : 'text-zinc-400'
                  }`}
                >
                  {battery.rateSourceLabel || '+ charging / − discharging'}
                </div>
              </div>
              <div className="mp-subtle p-3.5">
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Voltage</div>
                <div className="mt-1 font-mono text-lg font-semibold">
                  {battery.voltageMv !== null ? `${(battery.voltageMv / 1000).toFixed(2)} V` : 'Unavailable'}
                </div>
                <div className="mt-0.5 text-[10px] text-zinc-400">
                  {battery.voltageMv !== null ? `${battery.voltageMv} mV` : 'Not reported'}
                </div>
              </div>
              <div className="mp-subtle p-3.5">
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Current (Derived)</div>
                <div className="mt-1 font-mono text-lg font-semibold">
                  {battery.derivedCurrentAmps !== null ? `${battery.derivedCurrentAmps.toFixed(2)} A` : 'Not Reported'}
                </div>
                <div className="mt-0.5 text-[10px] text-zinc-400">Computed from P ÷ V</div>
              </div>
              <div className="mp-subtle p-3.5">
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Remaining</div>
                <div className="mt-1 font-mono text-base font-semibold">{formatMwhToWh(battery.remainingCapacityMwh)}</div>
                <div className="mt-0.5 text-[10px] text-zinc-400">
                  {battery.remainingCapacityMwh !== null ? `${battery.remainingCapacityMwh} mWh` : '—'}
                </div>
              </div>
              <div className="mp-subtle p-3.5">
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Cycle Count</div>
                <div className="mt-1 font-mono text-base font-semibold">
                  {battery.cycleCount !== null ? `${battery.cycleCount}` : 'Not Reported'}
                </div>
                <div className="mt-0.5 text-[10px] text-zinc-400">Firmware reported</div>
              </div>
              <div
                className="mp-subtle p-3.5"
                title="Moto Book 60 firmware returns ERROR_INVALID_FUNCTION on Windows BatteryTemperature. Check System Thermal Zone (ACPI) on the System tab for chassis temperature."
              >
                <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Battery Cell Temp</div>
                <div className="mt-1 text-xs font-semibold leading-snug">
                  {battery.temperatureCelsius.available && battery.temperatureCelsius.value !== null
                    ? `${battery.temperatureCelsius.value.toFixed(1)} °C`
                    : battery.temperatureCelsius.statusLabel}
                </div>
                <div className="mt-0.5 text-[10px] text-zinc-400">See ACPI zone in System</div>
              </div>
            </div>
          </div>
        ) : (
          <div className="py-6 text-center">
            <p className="text-sm font-medium text-zinc-700 dark:text-zinc-300">{battery?.statusLabel || 'Battery Not Detected'}</p>
            <p className="mt-1 text-xs text-zinc-500">MotoSphere displays real Windows battery telemetry only.</p>
          </div>
        )}
      </div>

      {/* Health & Battery Charging Mode (Conservation ~80% / No Limit) */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="mp-card p-5">
          <div className="mb-3 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <HeartPulse className="h-4 w-4 text-emerald-600 dark:text-emerald-400" />
              <h3 className="text-sm font-semibold">Battery Health</h3>
            </div>
            {battery?.healthPercent !== null && battery?.healthPercent !== undefined && (
              <StatusBadge tone={battery.healthPercent >= 85 ? 'ok' : battery.healthPercent >= 70 ? 'warn' : 'danger'}>
                {battery.healthPercent.toFixed(1)}% Health
              </StatusBadge>
            )}
          </div>
          {battery && (
            <>
              <InfoRow
                label="Design Capacity"
                value={
                  battery.designCapacityMwh !== null
                    ? `${battery.designCapacityMwh.toLocaleString()} mWh (${formatMwhToWh(battery.designCapacityMwh)})`
                    : 'Not Reported'
                }
                mono
              />
              <InfoRow
                label="Full Charge Capacity"
                value={
                  battery.fullChargeCapacityMwh !== null
                    ? `${battery.fullChargeCapacityMwh.toLocaleString()} mWh (${formatMwhToWh(battery.fullChargeCapacityMwh)})`
                    : 'Not Reported'
                }
                mono
              />
              <InfoRow
                label="Current Remaining Capacity"
                value={
                  battery.remainingCapacityMwh !== null
                    ? `${battery.remainingCapacityMwh.toLocaleString()} mWh (${formatMwhToWh(battery.remainingCapacityMwh)})`
                    : 'Not Reported'
                }
                mono
              />
              <InfoRow
                label="Battery Wear"
                value={battery.wearPercent !== null ? `${battery.wearPercent.toFixed(2)}%` : 'Not Available'}
              />
              <InfoRow label="Manufacturer" value={`${battery.manufacturer} · Serial ${battery.serialNumber}`} />
              <p className="mt-2 text-[11px] text-zinc-500 dark:text-zinc-400">
                Health % = (Full Charge ÷ Design) × 100 · Wear % = 100 − Health %
              </p>
            </>
          )}
        </div>

        <div className="mp-card flex flex-col justify-between p-5">
          <div>
            <div className="mb-3 flex items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <ShieldCheck className="h-4 w-4 text-emerald-600 dark:text-emerald-400" />
                <h3 className="text-sm font-semibold">Battery Charging Mode</h3>
              </div>
              {chargeLimit && <CapabilityBadge status={chargeLimit.capability} />}
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <button
                disabled={!chargeLimit?.supported || switchingChargeMode}
                onClick={() => void handleSetConservation(true)}
                className={`rounded-xl border p-4 text-left transition-all disabled:cursor-not-allowed disabled:opacity-50 ${
                  chargeLimit?.supported && chargeLimit.conservationEnabled
                    ? 'border-[#0067C0] bg-blue-50/70 dark:border-[#4CC2FF] dark:bg-sky-950/30'
                    : 'border-zinc-200 bg-zinc-50/70 hover:border-zinc-300 dark:border-zinc-800 dark:bg-zinc-900/50 dark:hover:border-zinc-700'
                }`}
              >
                <div className="flex items-center justify-between">
                  <span className="text-sm font-semibold">Conservation (~80%)</span>
                  {chargeLimit?.supported && chargeLimit.conservationEnabled && (
                    <CheckCircle2 className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
                  )}
                </div>
                <p className="mt-1 text-xs text-zinc-500 dark:text-zinc-400">
                  Limits charging around 80% to reduce long-term battery wear when plugged in.
                </p>
              </button>

              <button
                disabled={!chargeLimit?.supported || switchingChargeMode}
                onClick={() => void handleSetConservation(false)}
                className={`rounded-xl border p-4 text-left transition-all disabled:cursor-not-allowed disabled:opacity-50 ${
                  chargeLimit?.supported && !chargeLimit.conservationEnabled
                    ? 'border-[#0067C0] bg-blue-50/70 dark:border-[#4CC2FF] dark:bg-sky-950/30'
                    : 'border-zinc-200 bg-zinc-50/70 hover:border-zinc-300 dark:border-zinc-800 dark:bg-zinc-900/50 dark:hover:border-zinc-700'
                }`}
              >
                <div className="flex items-center justify-between">
                  <span className="text-sm font-semibold">No Limit (100%)</span>
                  {chargeLimit?.supported && !chargeLimit.conservationEnabled && (
                    <CheckCircle2 className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
                  )}
                </div>
                <p className="mt-1 text-xs text-zinc-500 dark:text-zinc-400">
                  Charges battery all the way to 100% for maximum unplugged runtime.
                </p>
              </button>
            </div>
          </div>

          <div className="mp-subtle mt-4 space-y-1 p-3.5 text-xs leading-relaxed text-zinc-600 dark:text-zinc-400">
            <div className="flex items-center justify-between">
              <span className="font-semibold text-zinc-800 dark:text-zinc-200">
                {chargeLimit?.statusLabel ?? 'Unavailable'}
              </span>
              {chargeLimit?.supported && (
                <span className="font-mono text-[11px] text-zinc-400">{chargeLimit.rawStatusHex}</span>
              )}
            </div>
            <p>{chargeLimit?.reason}</p>
          </div>
        </div>
      </div>

      {/* Read-only Windows Power Plan Info */}
      {planInfo && (
        <div className="mp-card p-5">
          <div className="mb-2 flex items-center gap-2">
            <Info className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
            <h3 className="text-sm font-semibold">Windows Power Plan</h3>
          </div>
          <InfoRow label="Active Power Plan" value={planInfo.activePowerPlanName} />
          <InfoRow label="Supported Sleep States" value={planInfo.sleepStateSummary} />
        </div>
      )}

      {/* Real-Time Battery History Graphs */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="mp-card p-5">
          <h3 className="mb-1 text-sm font-semibold">Battery Percentage History</h3>
          <p className="mb-4 text-xs text-zinc-500 dark:text-zinc-400">
            Real samples logged locally ({history.length} point{history.length === 1 ? '' : 's'})
          </p>
          {chartData.length >= 2 ? (
            <div className="h-52 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartData}>
                  <CartesianGrid strokeDasharray="3 3" strokeOpacity={0.18} />
                  <XAxis dataKey="time" tick={{ fontSize: 11 }} />
                  <YAxis domain={[0, 100]} tick={{ fontSize: 11 }} unit="%" />
                  <Tooltip />
                  <Area type="monotone" dataKey="percent" stroke="#0067C0" fill="#0067C0" fillOpacity={0.15} strokeWidth={2} />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          ) : (
            <div className="mp-subtle flex h-52 items-center justify-center p-4 text-center text-xs text-zinc-500">
              Collecting real battery samples every 30 seconds. Keep MotoSphere running to build the chart.
            </div>
          )}
        </div>

        <div className="mp-card p-5">
          <h3 className="mb-1 text-sm font-semibold">Charge / Discharge Rate (W)</h3>
          <p className="mb-4 text-xs text-zinc-500 dark:text-zinc-400">Positive = charging · Negative = discharging</p>
          {chartData.length >= 2 ? (
            <div className="h-52 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartData}>
                  <CartesianGrid strokeDasharray="3 3" strokeOpacity={0.18} />
                  <XAxis dataKey="time" tick={{ fontSize: 11 }} />
                  <YAxis tick={{ fontSize: 11 }} unit="W" />
                  <Tooltip />
                  <Area type="monotone" dataKey="rateWatts" stroke="#10B981" fill="#10B981" fillOpacity={0.15} strokeWidth={2} />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          ) : (
            <div className="mp-subtle flex h-52 items-center justify-center p-4 text-center text-xs text-zinc-500">
              Waiting for at least 2 real power-rate samples.
            </div>
          )}
        </div>

        {hasTempData && (
          <div className="mp-card p-5 lg:col-span-2">
            <h3 className="mb-1 text-sm font-semibold">Battery Temperature History (°C)</h3>
            <div className="h-48 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartData}>
                  <CartesianGrid strokeDasharray="3 3" strokeOpacity={0.18} />
                  <XAxis dataKey="time" tick={{ fontSize: 11 }} />
                  <YAxis tick={{ fontSize: 11 }} unit="°C" />
                  <Tooltip />
                  <Area type="monotone" dataKey="temp" stroke="#F59E0B" fill="#F59E0B" fillOpacity={0.15} strokeWidth={2} />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
