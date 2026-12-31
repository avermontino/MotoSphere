import React from 'react';
import { AlertCircle, CheckCircle2, Info, Lock, ShieldAlert } from 'lucide-react';
import type { CapabilityStatus } from '../types/api';

export function StatusBadge({
  tone,
  children,
}: {
  tone: 'ok' | 'warn' | 'muted' | 'danger' | 'info';
  children: React.ReactNode;
}) {
  const styles: Record<string, string> = {
    ok: 'bg-emerald-500/10 text-emerald-700 border-emerald-500/20 dark:text-emerald-400',
    warn: 'bg-amber-500/10 text-amber-700 border-amber-500/20 dark:text-amber-400',
    info: 'bg-blue-500/10 text-blue-700 border-blue-500/20 dark:text-sky-400',
    danger: 'bg-rose-500/10 text-rose-700 border-rose-500/20 dark:text-rose-400',
    muted: 'bg-zinc-500/10 text-zinc-600 border-zinc-500/20 dark:text-zinc-400',
  };
  return (
    <span className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-medium ${styles[tone]}`}>
      {children}
    </span>
  );
}

export function CapabilityBadge({ status }: { status: CapabilityStatus }) {
  switch (status) {
    case 'Supported':
      return (
        <StatusBadge tone="ok">
          <CheckCircle2 className="h-3.5 w-3.5" /> Supported
        </StatusBadge>
      );
    case 'SupportedWithLimitations':
      return (
        <StatusBadge tone="info">
          <Info className="h-3.5 w-3.5" /> OS-Level Control
        </StatusBadge>
      );
    case 'DetectedButInaccessible':
      return (
        <StatusBadge tone="warn">
          <Lock className="h-3.5 w-3.5" /> Access Restricted
        </StatusBadge>
      );
    case 'RequiresOemInvestigation':
      return (
        <StatusBadge tone="warn">
          <ShieldAlert className="h-3.5 w-3.5" /> Requires OEM Support
        </StatusBadge>
      );
    case 'Unavailable':
      return (
        <StatusBadge tone="muted">
          <AlertCircle className="h-3.5 w-3.5" /> Unavailable
        </StatusBadge>
      );
    default:
      return (
        <StatusBadge tone="muted">
          <AlertCircle className="h-3.5 w-3.5" /> Not Supported
        </StatusBadge>
      );
  }
}

export function SectionHeader({
  title,
  subtitle,
  action,
}: {
  title: string;
  subtitle?: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div>
        <h2 className="font-display text-xl font-semibold tracking-tight text-zinc-900 dark:text-zinc-50">{title}</h2>
        {subtitle && <p className="mt-0.5 text-sm text-zinc-500 dark:text-zinc-400">{subtitle}</p>}
      </div>
      {action}
    </div>
  );
}

export function ToastBanner({
  toast,
  onDismiss,
}: {
  toast: { type: 'ok' | 'error' | 'info'; message: string } | null;
  onDismiss: () => void;
}) {
  if (!toast) return null;
  const cls =
    toast.type === 'ok'
      ? 'border-emerald-500/30 bg-emerald-50 text-emerald-800 dark:bg-emerald-950/70 dark:text-emerald-200'
      : toast.type === 'error'
      ? 'border-rose-500/30 bg-rose-50 text-rose-800 dark:bg-rose-950/70 dark:text-rose-200'
      : 'border-blue-500/30 bg-blue-50 text-blue-800 dark:bg-sky-950/70 dark:text-sky-200';
  return (
    <div className={`fixed bottom-5 right-5 z-50 flex max-w-md items-center gap-3 rounded-xl border px-4 py-3 text-sm shadow-lg ${cls}`}>
      <span className="flex-1">{toast.message}</span>
      <button onClick={onDismiss} className="text-xs font-medium opacity-70 hover:opacity-100">
        Dismiss
      </button>
    </div>
  );
}

export function ToggleSwitch({
  checked,
  disabled,
  onChange,
  label,
}: {
  checked: boolean;
  disabled?: boolean;
  onChange: (next: boolean) => void;
  label: string;
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      className={`relative inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-full border transition-colors disabled:cursor-not-allowed disabled:opacity-50 ${
        checked
          ? 'border-[#0067C0] bg-[#0067C0] dark:border-[#4CC2FF] dark:bg-[#4CC2FF]'
          : 'border-zinc-400 bg-zinc-200 dark:border-zinc-600 dark:bg-zinc-800'
      }`}
    >
      <span
        className={`inline-block h-4 w-4 transform rounded-full bg-white shadow transition-transform dark:bg-zinc-950 ${
          checked ? 'translate-x-5' : 'translate-x-1'
        }`}
      />
    </button>
  );
}

export function ProgressBar({
  percent,
  tone = 'accent',
}: {
  percent: number;
  tone?: 'accent' | 'ok' | 'warn' | 'danger';
}) {
  const clamped = Math.max(0, Math.min(100, percent));
  const fill =
    tone === 'ok'
      ? 'bg-emerald-500'
      : tone === 'warn'
      ? 'bg-amber-500'
      : tone === 'danger'
      ? 'bg-rose-500'
      : 'bg-[#0067C0] dark:bg-[#4CC2FF]';
  return (
    <div className="h-2 w-full overflow-hidden rounded-full bg-zinc-200 dark:bg-zinc-800">
      <div className={`h-full rounded-full transition-all duration-300 ${fill}`} style={{ width: `${clamped}%` }} />
    </div>
  );
}

export function InfoRow({ label, value, mono }: { label: string; value: string; mono?: boolean }) {
  return (
    <div className="flex items-center justify-between gap-4 border-b border-zinc-100 py-2 last:border-b-0 dark:border-zinc-800/70">
      <span className="text-xs text-zinc-500 dark:text-zinc-400">{label}</span>
      <span className={`text-right text-sm font-medium text-zinc-900 dark:text-zinc-100 ${mono ? 'font-mono text-xs' : ''}`}>
        {value}
      </span>
    </div>
  );
}
