import type {
  AppInfo,
  AppSettings,
  AudioState,
  BatteryHistoryPoint,
  BatteryTelemetry,
  ChargeLimitState,
  DisplayState,
  KeyboardCapabilityState,
  LiveSensorsSnapshot,
  OemProfile,
  OperationResult,
  SystemOverview,
  SystemPowerPlanInfo,
} from '../types/api';

interface WebViewMessageEvent {
  data: {
    id: string;
    ok: boolean;
    data?: unknown;
    error?: string;
  };
}

interface ChromeWebView {
  postMessage: (message: unknown) => void;
  addEventListener: (type: 'message', listener: (ev: WebViewMessageEvent) => void) => void;
}

declare global {
  interface Window {
    chrome?: {
      webview?: ChromeWebView;
    };
  }
}

type Pending = {
  resolve: (value: unknown) => void;
  reject: (err: Error) => void;
  timer: ReturnType<typeof setTimeout>;
};

const pending = new Map<string, Pending>();
let listenerAttached = false;
let counter = 0;

function getWebView(): ChromeWebView | null {
  return window.chrome?.webview ?? null;
}

export function isHostConnected(): boolean {
  return getWebView() !== null;
}

function ensureListener(wv: ChromeWebView) {
  if (listenerAttached) return;
  listenerAttached = true;
  wv.addEventListener('message', (ev) => {
    const msg = ev.data;
    if (!msg || !msg.id) return;
    const entry = pending.get(msg.id);
    if (!entry) return;
    clearTimeout(entry.timer);
    pending.delete(msg.id);
    if (msg.ok) {
      entry.resolve(msg.data);
    } else {
      entry.reject(new Error(msg.error || 'Unknown host error'));
    }
  });
}

function invoke<T>(command: string, payload?: Record<string, unknown>, timeoutMs = 15000): Promise<T> {
  const wv = getWebView();
  if (!wv) {
    return Promise.reject(
      new Error('MotoSphere native Windows host is not connected. Launch MotoSphere to access real hardware.')
    );
  }
  ensureListener(wv);
  const id = `req_${++counter}_${Date.now()}`;
  return new Promise<T>((resolve, reject) => {
    const timer = setTimeout(() => {
      pending.delete(id);
      reject(new Error(`Request timed out: ${command}`));
    }, timeoutMs);
    pending.set(id, {
      resolve: (val) => resolve(val as T),
      reject,
      timer,
    });
    wv.postMessage({ id, command, payload: payload ?? {} });
  });
}

export const motoApi = {
  getSystemOverview: () => invoke<SystemOverview>('system.getOverview'),
  getLiveSensors: () => invoke<LiveSensorsSnapshot>('system.getSensors'),
  getOemProfile: () => invoke<OemProfile>('system.getOemProfile'),
  getKeyboardCapabilities: () => invoke<KeyboardCapabilityState>('system.getKeyboard'),
  setFnLock: (enabled: boolean) => invoke<OperationResult<KeyboardCapabilityState>>('system.setFnLock', { enabled }),

  getDisplayState: () => invoke<DisplayState>('display.getState'),
  applyDisplayMode: (width: number, height: number, refreshRateHz: number) =>
    invoke<OperationResult<DisplayState>>('display.applyMode', { width, height, refreshRateHz }),
  confirmDisplayMode: () => invoke<OperationResult<DisplayState>>('display.confirmMode'),
  revertDisplayMode: () => invoke<OperationResult<DisplayState>>('display.revertMode'),
  setHdrEnabled: (enabled: boolean) => invoke<OperationResult<DisplayState>>('display.setHdr', { enabled }),
  setDisplayScale: (percent: number) => invoke<OperationResult<DisplayState>>('display.setScale', { percent }),

  getAudioState: () => invoke<AudioState>('audio.getState'),
  setMicMute: (deviceId: string, muted: boolean) =>
    invoke<OperationResult<AudioState>>('audio.setMicMute', { deviceId, muted }),
  setMicVolume: (deviceId: string, volumePercent: number) =>
    invoke<OperationResult<AudioState>>('audio.setMicVolume', { deviceId, volumePercent }),

  getBatteryTelemetry: () => invoke<BatteryTelemetry>('battery.getTelemetry'),
  getBatteryHistory: () => invoke<BatteryHistoryPoint[]>('battery.getHistory'),
  clearBatteryHistory: () => invoke<OperationResult<boolean>>('battery.clearHistory'),
  getChargeLimit: () => invoke<ChargeLimitState>('battery.getChargeLimit'),
  setConservationMode: (enabled: boolean) =>
    invoke<OperationResult<ChargeLimitState>>('battery.setConservationMode', { enabled }),

  getPowerPlanInfo: () => invoke<SystemPowerPlanInfo>('power.getPlanInfo'),

  getAppInfo: () => invoke<AppInfo>('app.getInfo'),
  getSettings: () => invoke<AppSettings>('app.getSettings'),
  saveSettings: (settings: AppSettings) =>
    invoke<OperationResult<AppSettings>>('app.saveSettings', settings as unknown as Record<string, unknown>),
  resetSettings: () => invoke<OperationResult<AppSettings>>('app.resetSettings'),
  clearLogs: () => invoke<OperationResult<boolean>>('app.clearLogs'),
};
