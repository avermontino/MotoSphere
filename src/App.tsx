import { useCallback, useEffect, useState } from 'react';
import { BatteryCharging, Info, MonitorSmartphone, ShieldAlert } from 'lucide-react';
import motoSphereLogo from './assets/motosphere-logo.png';
import { isHostConnected, motoApi } from './services/bridge';
import type { AppSettings, NavSection, ThemeMode } from './types/api';
import { SystemPage } from './pages/SystemPage';
import { BatteryPowerPage } from './pages/BatteryPowerPage';
import { AboutSettingsPage } from './pages/AboutSettingsPage';
import { ToastBanner } from './components/UiPrimitives';

const DEFAULT_SETTINGS: AppSettings = {
  theme: 'System',
  startWithWindows: false,
  minimizeToTray: false,
  launchMinimized: false,
  notificationsEnabled: true,
  pollingIntervalSeconds: 3,
  localHistoryEnabled: true,
  localLoggingEnabled: true,
};

function applyThemeClass(mode: ThemeMode) {
  const prefersDark = window.matchMedia?.('(prefers-color-scheme: dark)').matches ?? true;
  const isDark = mode === 'Dark' || (mode === 'System' && prefersDark);
  document.documentElement.classList.toggle('dark', isDark);
}

export function App() {
  const [section, setSection] = useState<NavSection>('system');
  const [settings, setSettings] = useState<AppSettings>(DEFAULT_SETTINGS);
  const [toast, setToast] = useState<{ type: 'ok' | 'error' | 'info'; message: string } | null>(null);
  const hostReady = isHostConnected();

  const notify = useCallback((type: 'ok' | 'error' | 'info', message: string) => {
    setToast({ type, message });
  }, []);

  useEffect(() => {
    if (!toast) return;
    const t = setTimeout(() => setToast(null), 4500);
    return () => clearTimeout(t);
  }, [toast]);

  useEffect(() => {
    applyThemeClass(settings.theme);
    const mq = window.matchMedia?.('(prefers-color-scheme: dark)');
    const onChange = () => {
      if (settings.theme === 'System') applyThemeClass('System');
    };
    mq?.addEventListener('change', onChange);
    return () => mq?.removeEventListener('change', onChange);
  }, [settings.theme]);

  useEffect(() => {
    if (!hostReady) return;
    void motoApi
      .getSettings()
      .then((s) => setSettings(s))
      .catch(() => {
        // Fallback safely to defaults if read fails.
      });
  }, [hostReady]);

  const navItems: { id: NavSection; label: string; icon: typeof MonitorSmartphone }[] = [
    { id: 'system', label: 'SYSTEM', icon: MonitorSmartphone },
    { id: 'battery', label: 'BATTERY & POWER', icon: BatteryCharging },
    { id: 'about', label: 'ABOUT', icon: Info },
  ];

  return (
    <div className="flex h-full w-full overflow-hidden bg-[#F3F4F6] text-zinc-900 dark:bg-[#141518] dark:text-zinc-100">
      {/* Left Sidebar */}
      <aside className="flex w-60 shrink-0 flex-col border-r border-zinc-200/90 bg-white/80 p-4 dark:border-zinc-800/90 dark:bg-[#181A1F]">
        <div className="mb-6 flex items-center gap-3 px-1 pt-1">
          <img
            src={motoSphereLogo}
            alt="MotoSphere logo"
            className="h-10 w-10 shrink-0 object-contain"
          />
          <div className="min-w-0">
            <div className="font-display text-sm font-semibold tracking-tight">MotoSphere</div>
            <div className="text-[11px] text-zinc-500 dark:text-zinc-400">Laptop Utility</div>
          </div>
        </div>

        <nav className="flex-1 space-y-1">
          {navItems.map(({ id, label, icon: Icon }) => {
            const active = section === id;
            return (
              <button
                key={id}
                onClick={() => setSection(id)}
                className={`flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-left text-xs font-semibold tracking-wide transition-colors ${
                  active
                    ? 'bg-blue-500/10 text-[#0067C0] dark:bg-sky-400/15 dark:text-[#4CC2FF]'
                    : 'text-zinc-600 hover:bg-zinc-100 dark:text-zinc-400 dark:hover:bg-zinc-800/70'
                }`}
              >
                <Icon className="h-4 w-4 shrink-0" />
                {label}
              </button>
            );
          })}
        </nav>

        <div className="rounded-lg border border-zinc-200/70 bg-zinc-50 p-3 text-[11px] text-zinc-500 dark:border-zinc-800 dark:bg-zinc-900/60 dark:text-zinc-400">
          <div className="font-semibold text-zinc-700 dark:text-zinc-300">Safety-First Mode</div>
          <p className="mt-0.5 leading-snug">
            Documented Windows &amp; signed EnergyDrv APIs only · Zero raw EC writes.
          </p>
        </div>
      </aside>

      {/* Main Content */}
      <main className="flex-1 overflow-y-auto px-6 py-6 lg:px-8">
        {!hostReady && (
          <div className="mb-5 flex items-start gap-3 rounded-xl border border-amber-500/30 bg-amber-50 p-4 text-sm text-amber-900 dark:bg-amber-950/40 dark:text-amber-200">
            <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0" />
            <div>
              <div className="font-semibold">Desktop Host Not Connected</div>
              <p className="mt-0.5 text-xs">
                MotoSphere never shows fake hardware data. Open this app through the installed <span className="font-mono">MotoSphere</span> shortcut on Windows 11 to view real sensors, battery health, and controls.
              </p>
            </div>
          </div>
        )}

        <div className="mx-auto max-w-6xl">
          {section === 'system' && (
            <SystemPage pollingSeconds={settings.pollingIntervalSeconds} notify={notify} />
          )}
          {section === 'battery' && (
            <BatteryPowerPage pollingSeconds={settings.pollingIntervalSeconds} notify={notify} />
          )}
          {section === 'about' && (
            <AboutSettingsPage
              settings={settings}
              onSettingsUpdated={setSettings}
              notify={notify}
            />
          )}
        </div>
      </main>

      <ToastBanner toast={toast} onDismiss={() => setToast(null)} />
    </div>
  );
}
export default App;
