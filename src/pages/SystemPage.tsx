import { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Activity,
  HardDrive,
  Keyboard,
  Laptop,
  Mic,
  MicOff,
  Monitor,
  RefreshCw,
  ShieldCheck,
  Thermometer,
} from 'lucide-react';
import { motoApi } from '../services/bridge';
import type {
  AudioState,
  DisplayState,
  KeyboardCapabilityState,
  LiveSensorsSnapshot,
  OemProfile,
  SystemOverview,
} from '../types/api';
import { formatBytes, formatUptime } from '../utils/format';
import {
  CapabilityBadge,
  InfoRow,
  ProgressBar,
  SectionHeader,
  StatusBadge,
  ToggleSwitch,
} from '../components/UiPrimitives';

interface Props {
  pollingSeconds: number;
  notify: (type: 'ok' | 'error' | 'info', message: string) => void;
}

export function SystemPage({ pollingSeconds, notify }: Props) {
  const [overview, setOverview] = useState<SystemOverview | null>(null);
  const [sensors, setSensors] = useState<LiveSensorsSnapshot | null>(null);
  const [display, setDisplay] = useState<DisplayState | null>(null);
  const [audio, setAudio] = useState<AudioState | null>(null);
  const [keyboard, setKeyboard] = useState<KeyboardCapabilityState | null>(null);
  const [oem, setOem] = useState<OemProfile | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [selectedRes, setSelectedRes] = useState('');
  const [selectedHz, setSelectedHz] = useState<number>(0);
  const [busyDisplay, setBusyDisplay] = useState(false);
  const [busyFnLock, setBusyFnLock] = useState(false);
  const [pendingConfirm, setPendingConfirm] = useState<{ secondsLeft: number; message: string } | null>(null);

  const loadAll = useCallback(async () => {
    try {
      const [ov, sn, disp, aud, kb, op] = await Promise.all([
        motoApi.getSystemOverview(),
        motoApi.getLiveSensors(),
        motoApi.getDisplayState(),
        motoApi.getAudioState(),
        motoApi.getKeyboardCapabilities(),
        motoApi.getOemProfile(),
      ]);
      setOverview(ov);
      setSensors(sn);
      setDisplay(disp);
      setAudio(aud);
      setKeyboard(kb);
      setOem(op);
      setSelectedRes(`${disp.currentWidth}x${disp.currentHeight}`);
      setSelectedHz(disp.currentRefreshRateHz);
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  useEffect(() => {
    const id = setInterval(async () => {
      try {
        const [sn, aud, kb] = await Promise.all([
          motoApi.getLiveSensors(),
          motoApi.getAudioState(),
          motoApi.getKeyboardCapabilities(),
        ]);
        setSensors(sn);
        setAudio(aud);
        setKeyboard(kb);
      } catch {
        // Keep last valid snapshot and avoid toast spam during background poll.
      }
    }, Math.max(2, pollingSeconds) * 1000);
    return () => clearInterval(id);
  }, [pollingSeconds]);

  // Countdown for 15s display confirm / auto-rollback
  useEffect(() => {
    if (!pendingConfirm) return;
    if (pendingConfirm.secondsLeft <= 0) {
      setPendingConfirm(null);
      void motoApi.getDisplayState().then((d) => {
        setDisplay(d);
        setSelectedRes(`${d.currentWidth}x${d.currentHeight}`);
        setSelectedHz(d.currentRefreshRateHz);
      });
      notify('info', 'Display setting reverted automatically for safety.');
      return;
    }
    const timer = setTimeout(() => {
      setPendingConfirm((p) => (p ? { ...p, secondsLeft: p.secondsLeft - 1 } : null));
    }, 1000);
    return () => clearTimeout(timer);
  }, [pendingConfirm, notify]);

  const resolutions = useMemo(() => {
    if (!display) return [];
    const seen = new Set<string>();
    const list: string[] = [];
    for (const m of display.supportedModes) {
      const k = `${m.width}x${m.height}`;
      if (!seen.has(k)) {
        seen.add(k);
        list.push(k);
      }
    }
    return list;
  }, [display]);

  const refreshRatesForRes = useMemo(() => {
    if (!display || !selectedRes) return [];
    const [w, h] = selectedRes.split('x').map(Number);
    return Array.from(
      new Set(display.supportedModes.filter((m) => m.width === w && m.height === h).map((m) => m.refreshRateHz))
    ).sort((a, b) => b - a);
  }, [display, selectedRes]);

  const handleApplyDisplayMode = async () => {
    if (!display || !selectedRes || !selectedHz) return;
    const [w, h] = selectedRes.split('x').map(Number);
    if (w === display.currentWidth && h === display.currentHeight && selectedHz === display.currentRefreshRateHz) {
      notify('info', 'Selected mode is already active.');
      return;
    }
    setBusyDisplay(true);
    try {
      const res = await motoApi.applyDisplayMode(w, h, selectedHz);
      if (res.data) setDisplay(res.data);
      if (res.ok) {
        setPendingConfirm({ secondsLeft: 15, message: res.message });
      } else {
        notify('error', res.message);
      }
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Display change failed.');
    } finally {
      setBusyDisplay(false);
    }
  };

  const handleConfirmDisplay = async () => {
    const res = await motoApi.confirmDisplayMode();
    setPendingConfirm(null);
    if (res.data) {
      setDisplay(res.data);
      setSelectedRes(`${res.data.currentWidth}x${res.data.currentHeight}`);
      setSelectedHz(res.data.currentRefreshRateHz);
    }
    notify(res.ok ? 'ok' : 'error', res.message);
  };

  const handleRevertDisplay = async () => {
    const res = await motoApi.revertDisplayMode();
    setPendingConfirm(null);
    if (res.data) {
      setDisplay(res.data);
      setSelectedRes(`${res.data.currentWidth}x${res.data.currentHeight}`);
      setSelectedHz(res.data.currentRefreshRateHz);
    }
    notify(res.ok ? 'info' : 'error', res.message);
  };

  const handleHdrToggle = async (next: boolean) => {
    setBusyDisplay(true);
    try {
      const res = await motoApi.setHdrEnabled(next);
      if (res.data) setDisplay(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'HDR change failed.');
    } finally {
      setBusyDisplay(false);
    }
  };

  const handleScaleChange = async (percent: number) => {
    setBusyDisplay(true);
    try {
      const res = await motoApi.setDisplayScale(percent);
      if (res.data) setDisplay(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Scaling change failed.');
    } finally {
      setBusyDisplay(false);
    }
  };

  const handleMicMute = async (id: string, muted: boolean) => {
    try {
      const res = await motoApi.setMicMute(id, muted);
      if (res.data) setAudio(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Microphone toggle failed.');
    }
  };

  const handleMicVolume = async (id: string, vol: number) => {
    try {
      const res = await motoApi.setMicVolume(id, vol);
      if (res.data) setAudio(res.data);
      if (!res.ok) notify('error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Microphone level update failed.');
    }
  };

  const handleFnLockToggle = async (next: boolean) => {
    setBusyFnLock(true);
    try {
      const res = await motoApi.setFnLock(next);
      if (res.data) setKeyboard(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Fn Lock toggle failed.');
    } finally {
      setBusyFnLock(false);
    }
  };

  if (loading) {
    return (
      <div className="space-y-4">
        <div className="h-8 w-56 animate-pulse rounded-lg bg-zinc-200 dark:bg-zinc-800" />
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {[1, 2].map((n) => (
            <div key={n} className="h-28 animate-pulse rounded-xl bg-zinc-200 dark:bg-zinc-800" />
          ))}
        </div>
        <div className="h-64 animate-pulse rounded-xl bg-zinc-200 dark:bg-zinc-800" />
      </div>
    );
  }

  if (error || !overview) {
    return (
      <div className="mp-card p-6">
        <h3 className="text-base font-semibold text-rose-600 dark:text-rose-400">System Data Unavailable</h3>
        <p className="mt-1 text-sm text-zinc-600 dark:text-zinc-400">{error || 'Unable to query Windows system APIs.'}</p>
        <button className="mp-btn-secondary mt-4" onClick={() => void loadAll()}>
          <RefreshCw className="h-4 w-4" /> Retry
        </button>
      </div>
    );
  }

  const ramVal = sensors?.ramUtilizationPercent;
  const acpiTemp = sensors?.acpiThermalZoneCelsius;

  return (
    <div className="space-y-6 pb-8">
      <SectionHeader
        title="System"
        subtitle={`${overview.manufacturer} · ${overview.systemFamily !== 'Unknown' ? overview.systemFamily : overview.model}`}
        action={
          <div className="flex items-center gap-2">
            <StatusBadge tone={overview.isElevated ? 'warn' : 'ok'}>
              <ShieldCheck className="h-3.5 w-3.5" />
              {overview.isElevated ? 'Administrator' : 'Standard User'}
            </StatusBadge>
            <button className="mp-btn-secondary" onClick={() => void loadAll()}>
              <RefreshCw className="h-4 w-4" /> Refresh
            </button>
          </div>
        }
      />

      {/* Live Status Strip (RAM + System ACPI Thermal Zone — no CPU/GPU monitoring) */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <div className="mp-card p-4">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-zinc-500 dark:text-zinc-400">Memory (RAM)</span>
            <Activity className="h-4 w-4 text-emerald-600 dark:text-emerald-400" />
          </div>
          <div className="mt-2 font-display text-2xl font-semibold">
            {ramVal?.available && ramVal.value !== null ? `${ramVal.value.toFixed(1)}%` : 'Unavailable'}
          </div>
          <div className="mt-3">
            <ProgressBar percent={ramVal?.available && ramVal.value !== null ? ramVal.value : 0} tone="ok" />
          </div>
          <p className="mt-2 text-[11px] text-zinc-500 dark:text-zinc-400">
            {sensors ? `${formatBytes(sensors.ramUsedBytes)} / ${formatBytes(sensors.ramTotalBytes)}` : formatBytes(overview.totalRamBytes)}
          </p>
        </div>

        <div className="mp-card p-4">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-zinc-500 dark:text-zinc-400">System Thermal Zone (ACPI)</span>
            <Thermometer className="h-4 w-4 text-amber-500" />
          </div>
          <div className="mt-2 font-display text-2xl font-semibold">
            {acpiTemp?.available && acpiTemp.value !== null ? `${acpiTemp.value.toFixed(1)} °C` : acpiTemp?.statusLabel ?? 'Unavailable'}
          </div>
          <p className="mt-2 text-[11px] text-zinc-500 dark:text-zinc-400">
            {sensors?.acpiThermalZoneName ? `Live Windows zone ${sensors.acpiThermalZoneName}` : 'Platform ACPI thermal sensor'}
          </p>
          <p className="mt-0.5 text-[11px] text-zinc-400 dark:text-zinc-500">
            Chassis/platform reading (no kernel driver required)
          </p>
        </div>
      </div>

      {/* System Overview + Storage */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="mp-card p-5">
          <div className="mb-3 flex items-center gap-2">
            <Laptop className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
            <h3 className="text-sm font-semibold">System Overview</h3>
          </div>
          <InfoRow label="Manufacturer" value={overview.manufacturer} />
          <InfoRow label="Model / Family" value={`${overview.model} (${overview.systemFamily})`} />
          <InfoRow label="Processor" value={overview.cpuName} />
          <InfoRow label="Graphics" value={`${overview.gpuName} · ${overview.gpuDriverVersion}`} />
          <InfoRow
            label="Memory"
            value={`${formatBytes(overview.totalRamBytes, 0)} (${overview.ramModules.length} DIMM${overview.ramModules.length === 1 ? '' : 's'}${overview.ramModules[0]?.configuredSpeedMhz ? ` · ${overview.ramModules[0].configuredSpeedMhz} MT/s` : ''})`}
          />
          <InfoRow label="Windows" value={`${overview.osCaption} (Build ${overview.osBuild})`} />
          <InfoRow label="BIOS" value={`${overview.biosVersion} (${overview.biosReleaseDate})`} mono />
          <InfoRow label="Architecture" value={overview.osArchitecture} />
          <InfoRow label="Uptime" value={formatUptime(overview.uptimeSeconds)} />
        </div>

        <div className="mp-card p-5">
          <div className="mb-3 flex items-center gap-2">
            <HardDrive className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
            <h3 className="text-sm font-semibold">Storage</h3>
          </div>
          <div className="space-y-3">
            {overview.drives.map((d) => (
              <div key={d.name} className="mp-subtle p-3">
                <div className="flex items-center justify-between text-xs font-medium">
                  <span>
                    {d.name} {d.volumeLabel ? `(${d.volumeLabel})` : ''} · {d.format}
                  </span>
                  <span>{d.usedPercent.toFixed(1)}% used</span>
                </div>
                <div className="mt-2">
                  <ProgressBar percent={d.usedPercent} tone={d.usedPercent > 90 ? 'danger' : d.usedPercent > 75 ? 'warn' : 'accent'} />
                </div>
                <p className="mt-1.5 text-[11px] text-zinc-500 dark:text-zinc-400">
                  {formatBytes(d.usedBytes)} used · {formatBytes(d.freeBytes)} free of {formatBytes(d.totalBytes)}
                </p>
              </div>
            ))}
            {overview.physicalDisks.map((disk, idx) => (
              <div key={idx} className="flex items-center justify-between text-xs text-zinc-600 dark:text-zinc-400">
                <span className="truncate font-mono">{disk.friendlyName}</span>
                <span className="shrink-0 pl-2">
                  {disk.busType} {disk.mediaType} · {disk.healthStatus}
                </span>
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* Display Management */}
      <div className="mp-card p-5">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <Monitor className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
            <div>
              <h3 className="text-sm font-semibold">Display Management</h3>
              <p className="text-xs text-zinc-500 dark:text-zinc-400">
                {display?.monitorFriendlyName ?? 'Primary Display'} · {display?.deviceName} · {display?.bitsPerColorChannel ?? 8}-bit
              </p>
            </div>
          </div>
          {display && <CapabilityBadge status={display.hdrCapability} />}
        </div>

        {display?.available ? (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div className="mp-subtle space-y-3 p-4">
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold uppercase tracking-wide text-zinc-500">Resolution & Refresh Rate</span>
                <span className="font-mono text-xs text-zinc-600 dark:text-zinc-300">
                  {display.currentWidth}×{display.currentHeight} @ {display.currentRefreshRateHz}Hz
                </span>
              </div>
              <div className="grid grid-cols-2 gap-2">
                <select
                  className="rounded-lg border border-zinc-300 bg-white px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-900"
                  value={selectedRes}
                  onChange={(e) => {
                    const next = e.target.value;
                    setSelectedRes(next);
                    const [w, h] = next.split('x').map(Number);
                    const rates = display.supportedModes.filter((m) => m.width === w && m.height === h).map((m) => m.refreshRateHz);
                    if (rates.length > 0 && !rates.includes(selectedHz)) {
                      setSelectedHz(Math.max(...rates));
                    }
                  }}
                >
                  {resolutions.map((r) => (
                    <option key={r} value={r}>
                      {r.replace('x', ' × ')}
                    </option>
                  ))}
                </select>

                <select
                  className="rounded-lg border border-zinc-300 bg-white px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-900"
                  value={selectedHz}
                  onChange={(e) => setSelectedHz(Number(e.target.value))}
                >
                  {refreshRatesForRes.map((hz) => (
                    <option key={hz} value={hz}>
                      {hz} Hz
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex items-center justify-between gap-2">
                <span className="text-[11px] text-zinc-500 dark:text-zinc-400">
                  Validated with CDS_TEST · 15s auto-rollback
                </span>
                <button className="mp-btn-primary" disabled={busyDisplay} onClick={() => void handleApplyDisplayMode()}>
                  Apply Mode
                </button>
              </div>
            </div>

            <div className="mp-subtle space-y-4 p-4">
              <div className="flex items-center justify-between">
                <div>
                  <div className="text-sm font-medium">Display Scaling (DPI)</div>
                  <div className="text-xs text-zinc-500 dark:text-zinc-400">Current: {display.currentScalePercent}%</div>
                </div>
                {display.scalingSupported ? (
                  <select
                    className="rounded-lg border border-zinc-300 bg-white px-3 py-1.5 text-sm dark:border-zinc-700 dark:bg-zinc-900"
                    value={display.currentScalePercent}
                    disabled={busyDisplay}
                    onChange={(e) => void handleScaleChange(Number(e.target.value))}
                  >
                    {display.supportedScalePercents.map((p) => (
                      <option key={p} value={p}>
                        {p}%
                      </option>
                    ))}
                  </select>
                ) : (
                  <StatusBadge tone="muted">Unavailable</StatusBadge>
                )}
              </div>

              <div className="border-t border-zinc-200/80 pt-3 dark:border-zinc-800">
                <div className="flex items-center justify-between">
                  <div>
                    <div className="text-sm font-medium">HDR (High Dynamic Range)</div>
                    <div className="text-xs text-zinc-500 dark:text-zinc-400">{display.hdrStatusMessage}</div>
                  </div>
                  {display.hdrSupported && !display.hdrForceDisabled ? (
                    <ToggleSwitch
                      checked={display.hdrEnabled}
                      disabled={busyDisplay}
                      onChange={(next) => void handleHdrToggle(next)}
                      label="Toggle HDR"
                    />
                  ) : (
                    <StatusBadge tone="muted">Not Supported</StatusBadge>
                  )}
                </div>
              </div>
            </div>
          </div>
        ) : (
          <p className="text-sm text-zinc-500">Display configuration interface unavailable.</p>
        )}
      </div>

      {/* Microphone + Keyboard / Fn Lock */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="mp-card p-5">
          <div className="mb-3 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Mic className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
              <h3 className="text-sm font-semibold">Microphone</h3>
            </div>
            <StatusBadge tone="ok">Never Recorded</StatusBadge>
          </div>

          {audio?.available && audio.microphones.length > 0 ? (
            <div className="space-y-3">
              {audio.microphones.map((mic) => (
                <div key={mic.id} className="mp-subtle space-y-2.5 p-3.5">
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <span className="truncate text-sm font-medium">{mic.name}</span>
                        {mic.isDefault && <StatusBadge tone="info">Default</StatusBadge>}
                      </div>
                      <p className="text-[11px] text-zinc-500 dark:text-zinc-400">
                        Status: {mic.isMuted ? 'Muted' : 'Active'} · Input Level: {mic.volumePercent.toFixed(0)}%
                      </p>
                    </div>
                    <button
                      className={mic.isMuted ? 'mp-btn-primary shrink-0' : 'mp-btn-secondary shrink-0'}
                      onClick={() => void handleMicMute(mic.id, !mic.isMuted)}
                    >
                      {mic.isMuted ? <MicOff className="h-4 w-4" /> : <Mic className="h-4 w-4" />}
                      {mic.isMuted ? 'Unmute' : 'Mute'}
                    </button>
                  </div>

                  <div className="space-y-1">
                    <input
                      type="range"
                      min={0}
                      max={100}
                      value={mic.volumePercent}
                      onChange={(e) => void handleMicVolume(mic.id, Number(e.target.value))}
                      className="h-1.5 w-full cursor-pointer accent-[#0067C0] dark:accent-[#4CC2FF]"
                      aria-label={`Volume for ${mic.name}`}
                    />
                    <div className="flex items-center justify-between text-[11px] text-zinc-500">
                      <span>Peak Activity Meter</span>
                      <span>{mic.peakLevelPercent.toFixed(1)}%</span>
                    </div>
                    <ProgressBar percent={mic.isMuted ? 0 : mic.peakLevelPercent} tone="ok" />
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <p className="text-sm text-zinc-500">{audio?.statusMessage || 'No active microphone devices found.'}</p>
          )}
        </div>

        <div className="mp-card p-5">
          <div className="mb-3 flex items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <Keyboard className="h-4 w-4 text-[#0067C0] dark:text-[#4CC2FF]" />
              <h3 className="text-sm font-semibold">Keyboard &amp; Fn Lock</h3>
            </div>
            {keyboard && <CapabilityBadge status={keyboard.fnLockCapability} />}
          </div>
          {keyboard && (
            <div className="space-y-3">
              <div className="mp-subtle flex items-center justify-between gap-4 p-4">
                <div>
                  <div className="text-sm font-semibold">Fn Lock</div>
                  <div className="text-xs text-zinc-500 dark:text-zinc-400">
                    {keyboard.fnLockStatusLabel}
                  </div>
                </div>
                {keyboard.fnLockSupported ? (
                  <ToggleSwitch
                    checked={keyboard.fnLockEnabled}
                    disabled={busyFnLock}
                    onChange={(next) => void handleFnLockToggle(next)}
                    label="Toggle Fn Lock"
                  />
                ) : (
                  <StatusBadge tone="muted">Unavailable</StatusBadge>
                )}
              </div>

              <div>
                <InfoRow label="OEM Driver" value={keyboard.detectedDriverName} mono />
                <InfoRow label="OEM Service" value={keyboard.detectedServiceStatus} />
              </div>

              <div className="mp-subtle p-3 text-xs leading-relaxed text-zinc-600 dark:text-zinc-400">
                <p>{keyboard.fnLockReason}</p>
                <p className="mt-1">{keyboard.biosHotkeyNote}</p>
              </div>
              {oem && (
                <p className="text-[11px] text-zinc-500 dark:text-zinc-400">
                  Baseboard: <span className="font-mono">{oem.baseboardProduct}</span> · {oem.detectedDrivers.length} OEM drivers, {oem.detectedServices.length} OEM services
                </p>
              )}
            </div>
          )}
        </div>
      </div>

      {/* Display Confirm / Auto-Rollback Modal */}
      {pendingConfirm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <div className="mp-card w-full max-w-md p-6 shadow-2xl">
            <h3 className="text-base font-semibold">Keep these display settings?</h3>
            <p className="mt-2 text-sm text-zinc-600 dark:text-zinc-400">{pendingConfirm.message}</p>
            <p className="mt-2 font-mono text-xs text-amber-600 dark:text-amber-400">
              Automatically reverting in {pendingConfirm.secondsLeft}s if not confirmed.
            </p>
            <div className="mt-5 flex justify-end gap-2">
              <button className="mp-btn-secondary" onClick={() => void handleRevertDisplay()}>
                Revert Now
              </button>
              <button className="mp-btn-primary" onClick={() => void handleConfirmDisplay()}>
                Keep Changes
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
