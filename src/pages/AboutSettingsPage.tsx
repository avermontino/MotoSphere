import { useEffect, useState } from 'react';
import {
  Info,
  Monitor,
  Moon,
  RotateCcw,
  Shield,
  Sun,
  Trash2,
} from 'lucide-react';
import motoSphereLogo from '../assets/motosphere-logo.png';
import { motoApi } from '../services/bridge';
import type { AppInfo, AppSettings, ThemeMode } from '../types/api';
import { InfoRow, SectionHeader, StatusBadge, ToggleSwitch } from '../components/UiPrimitives';

interface Props {
  settings: AppSettings;
  onSettingsUpdated: (next: AppSettings) => void;
  notify: (type: 'ok' | 'error' | 'info', message: string) => void;
}

export function AboutSettingsPage({ settings, onSettingsUpdated, notify }: Props) {
  const [info, setInfo] = useState<AppInfo | null>(null);
  const [confirmAction, setConfirmAction] = useState<'history' | 'reset' | null>(null);

  useEffect(() => {
    void motoApi
      .getAppInfo()
      .then(setInfo)
      .catch(() => setInfo(null));
  }, []);

  const update = async (patch: Partial<AppSettings>) => {
    const next = { ...settings, ...patch };
    onSettingsUpdated(next);
    try {
      const res = await motoApi.saveSettings(next);
      if (res.data) onSettingsUpdated(res.data);
      if (!res.ok) notify('error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed saving settings.');
    }
  };

  const handleClearHistory = async () => {
    setConfirmAction(null);
    try {
      const res = await motoApi.clearBatteryHistory();
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed clearing history.');
    }
  };

  const handleClearLogs = async () => {
    try {
      const res = await motoApi.clearLogs();
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed clearing logs.');
    }
  };

  const handleReset = async () => {
    setConfirmAction(null);
    try {
      const res = await motoApi.resetSettings();
      if (res.data) onSettingsUpdated(res.data);
      notify(res.ok ? 'ok' : 'error', res.message);
    } catch (e) {
      notify('error', e instanceof Error ? e.message : 'Failed resetting preferences.');
    }
  };

  const themes: { id: ThemeMode; label: string; icon: typeof Monitor }[] = [
    { id: 'System', label: 'System Default', icon: Monitor },
    { id: 'Light', label: 'Light Mode', icon: Sun },
    { id: 'Dark', label: 'Dark Mode', icon: Moon },
  ];

  return (
    <div className="space-y-6 pb-8">
      <SectionHeader
        title="About & Settings"
        subtitle="Appearance, startup behavior, local privacy, and application details"
      />

      {/* Appearance */}
      <div className="mp-card p-5">
        <h3 className="text-sm font-semibold">Appearance</h3>
        <p className="mt-0.5 text-xs text-zinc-500 dark:text-zinc-400">
          Choose how MotoSphere matches your Windows 11 desktop.
        </p>
        <div className="mt-4 grid grid-cols-1 gap-2.5 sm:grid-cols-3">
          {themes.map(({ id, label, icon: Icon }) => {
            const active = settings.theme === id;
            return (
              <button
                key={id}
                onClick={() => void update({ theme: id })}
                className={`flex items-center justify-center gap-2 rounded-xl border px-4 py-3 text-sm font-medium transition-all ${
                  active
                    ? 'border-[#0067C0] bg-blue-50/70 text-[#0067C0] dark:border-[#4CC2FF] dark:bg-sky-950/30 dark:text-[#4CC2FF]'
                    : 'border-zinc-200 bg-zinc-50/70 text-zinc-700 hover:border-zinc-300 dark:border-zinc-800 dark:bg-zinc-900/50 dark:text-zinc-300'
                }`}
              >
                <Icon className="h-4 w-4" />
                {label}
              </button>
            );
          })}
        </div>
      </div>

      {/* General & Privacy Settings */}
      <div className="mp-card divide-y divide-zinc-100 p-5 dark:divide-zinc-800/80">
        <div className="pb-3">
          <h3 className="text-sm font-semibold">General & Privacy</h3>
          <p className="mt-0.5 text-xs text-zinc-500 dark:text-zinc-400">
            Zero telemetry. Zero cloud uploads. All settings stay on this laptop.
          </p>
        </div>

        <SettingRow
          title="Start with Windows"
          description="Only runs for your Windows user account (no administrator elevation)."
          control={
            <ToggleSwitch
              checked={settings.startWithWindows}
              onChange={(v) => void update({ startWithWindows: v })}
              label="Start with Windows"
            />
          }
        />
        <SettingRow
          title="Minimize to System Tray"
          description="Off by default (X exits completely). When enabled, X hides MotoSphere to the tray icon."
          control={
            <ToggleSwitch
              checked={settings.minimizeToTray}
              onChange={(v) => void update({ minimizeToTray: v })}
              label="Minimize to System Tray"
            />
          }
        />
        <SettingRow
          title="Launch Minimized"
          description="When started with Windows, open silently inside the system tray."
          control={
            <ToggleSwitch
              checked={settings.launchMinimized}
              onChange={(v) => void update({ launchMinimized: v })}
              label="Launch Minimized"
            />
          }
        />
        <SettingRow
          title="Power Status Notifications"
          description="Show subtle tray notifications when AC power connects or disconnects."
          control={
            <ToggleSwitch
              checked={settings.notificationsEnabled}
              onChange={(v) => void update({ notificationsEnabled: v })}
              label="Power Status Notifications"
            />
          }
        />
        <SettingRow
          title="Monitoring Frequency"
          description="How often live hardware readings refresh while the window is open."
          control={
            <select
              value={settings.pollingIntervalSeconds}
              onChange={(e) => void update({ pollingIntervalSeconds: Number(e.target.value) })}
              className="rounded-lg border border-zinc-300 bg-white px-3 py-1.5 text-sm dark:border-zinc-700 dark:bg-zinc-900"
            >
              <option value={2}>Every 2 seconds</option>
              <option value={3}>Every 3 seconds</option>
              <option value={5}>Every 5 seconds</option>
              <option value={10}>Every 10 seconds</option>
              <option value={15}>Every 15 seconds</option>
            </select>
          }
        />
        <SettingRow
          title="Store Local Battery History"
          description="Saves battery snapshots in AppData for the Battery & Power graphs."
          control={
            <ToggleSwitch
              checked={settings.localHistoryEnabled}
              onChange={(v) => void update({ localHistoryEnabled: v })}
              label="Store Local Battery History"
            />
          }
        />
        <SettingRow
          title="Local Diagnostic Logs"
          description="Saves API error and action logs locally for troubleshooting."
          control={
            <ToggleSwitch
              checked={settings.localLoggingEnabled}
              onChange={(v) => void update({ localLoggingEnabled: v })}
              label="Local Diagnostic Logs"
            />
          }
        />

        <div className="flex flex-wrap gap-2 pt-4">
          <button className="mp-btn-secondary" onClick={() => setConfirmAction('history')}>
            <Trash2 className="h-4 w-4" /> Clear Battery History
          </button>
          <button className="mp-btn-secondary" onClick={() => void handleClearLogs()}>
            <Trash2 className="h-4 w-4" /> Clear Logs
          </button>
          <button className="mp-btn-secondary text-rose-600 dark:text-rose-400" onClick={() => setConfirmAction('reset')}>
            <RotateCcw className="h-4 w-4" /> Reset Preferences
          </button>
        </div>
      </div>

      {/* Application Information */}
      <div className="mp-card p-5">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <img
              src={motoSphereLogo}
              alt="MotoSphere logo"
              className="h-12 w-12 shrink-0 object-contain"
            />
            <div>
              <h3 className="font-display text-base font-semibold tracking-tight">MotoSphere</h3>
              <p className="text-xs text-zinc-500 dark:text-zinc-400">
                An independent laptop monitoring and control utility.
              </p>
            </div>
          </div>
          <StatusBadge tone="ok">
            <Shield className="h-3.5 w-3.5" /> Offline &amp; Private
          </StatusBadge>
        </div>
        <InfoRow label="Application" value={info?.name ?? 'MotoSphere'} />
        <InfoRow label="Version" value={info ? `${info.version} (Build ${info.buildNumber})` : '1.0.1'} mono />
        <InfoRow label="Runtime" value={info ? `${info.runtimeVersion} · ${info.architecture}` : '.NET 9 Self-Contained'} mono />
        <InfoRow label="Execution Mode" value={info?.isElevated ? 'Administrator' : 'Standard User (Safe Default)'} />
        <InfoRow label="Developer" value={info?.developer ?? 'Ayush Kumar (@avermontino)'} />
        <InfoRow label="Contact" value="avermontino@gmail.com" mono />
        <InfoRow label="GitHub" value="github.com/avermontino/MotoSphere" mono />
        <InfoRow label="License" value={info?.license ?? 'Source-Available Proprietary Freeware'} />
        <InfoRow label="Updates" value={info?.updateStatus ?? 'GitHub Releases (avermontino/MotoSphere)'} />
        {info && (
          <>
            <InfoRow label="Data Directory" value={info.dataDirectory} mono />
            <InfoRow label="Log Directory" value={info.logDirectory} mono />
          </>
        )}
        <div className="mp-subtle mt-4 flex items-start gap-2 p-3 text-xs text-zinc-600 dark:text-zinc-400">
          <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-zinc-400" />
          <span>
            MotoSphere is an independent utility developed by Ayush Kumar and is not affiliated with, sponsored by, or endorsed by Motorola.
          </span>
        </div>
      </div>

      {/* Confirm Dialog */}
      {confirmAction && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <div className="mp-card w-full max-w-sm p-6 shadow-2xl">
            <h3 className="text-base font-semibold">
              {confirmAction === 'history' ? 'Clear local battery history?' : 'Reset all preferences?'}
            </h3>
            <p className="mt-2 text-sm text-zinc-600 dark:text-zinc-400">
              {confirmAction === 'history'
                ? 'This deletes saved battery graph points stored on your laptop.'
                : 'This restores theme, startup, and polling settings back to defaults.'}
            </p>
            <div className="mt-5 flex justify-end gap-2">
              <button className="mp-btn-secondary" onClick={() => setConfirmAction(null)}>
                Cancel
              </button>
              <button
                className="mp-btn-primary"
                onClick={() => (confirmAction === 'history' ? void handleClearHistory() : void handleReset())}
              >
                Confirm
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

function SettingRow({
  title,
  description,
  control,
}: {
  title: string;
  description: string;
  control: React.ReactNode;
}) {
  return (
    <div className="flex items-center justify-between gap-4 py-3.5">
      <div>
        <div className="text-sm font-medium text-zinc-900 dark:text-zinc-100">{title}</div>
        <div className="text-xs text-zinc-500 dark:text-zinc-400">{description}</div>
      </div>
      {control}
    </div>
  );
}
