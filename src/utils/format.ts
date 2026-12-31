export function formatBytes(bytes: number | null | undefined, decimals = 1): string {
  if (bytes === null || bytes === undefined || bytes < 0) return 'Unknown';
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.min(Math.floor(Math.log(bytes) / Math.log(k)), sizes.length - 1);
  return `${(bytes / Math.pow(k, i)).toFixed(decimals)} ${sizes[i]}`;
}

export function formatUptime(seconds: number): string {
  const days = Math.floor(seconds / 86400);
  const hours = Math.floor((seconds % 86400) / 3600);
  const mins = Math.floor((seconds % 3600) / 60);
  if (days > 0) return `${days}d ${hours}h ${mins}m`;
  if (hours > 0) return `${hours}h ${mins}m`;
  return `${mins}m`;
}

export function formatSignedWatts(watts: number | null | undefined): string {
  if (watts === null || watts === undefined) return 'Rate Unavailable';
  if (watts > 0) return `+ ${watts.toFixed(2)} W`;
  if (watts < 0) return `- ${Math.abs(watts).toFixed(2)} W`;
  return '0.00 W';
}

export function formatMwhToWh(mwh: number | null | undefined): string {
  if (mwh === null || mwh === undefined) return 'Not Available';
  return `${(mwh / 1000).toFixed(2)} Wh`;
}
