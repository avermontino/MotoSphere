import { describe, expect, it } from 'vitest';
import { formatBytes, formatMwhToWh, formatSignedWatts, formatUptime } from './format';

describe('format utilities', () => {
  it('formats bytes cleanly', () => {
    expect(formatBytes(0)).toBe('0 B');
    expect(formatBytes(1024 * 1024 * 1024, 0)).toBe('1 GB');
    expect(formatBytes(null)).toBe('Unknown');
  });

  it('formats uptime accurately', () => {
    expect(formatUptime(90)).toBe('1m');
    expect(formatUptime(3720)).toBe('1h 2m');
    expect(formatUptime(90060)).toBe('1d 1h 1m');
  });

  it('preserves sign on battery wattage and never fakes unavailable as 0', () => {
    expect(formatSignedWatts(15)).toBe('+ 15.00 W');
    expect(formatSignedWatts(-8)).toBe('- 8.00 W');
    expect(formatSignedWatts(0)).toBe('0.00 W');
    expect(formatSignedWatts(null)).toBe('Rate Unavailable');
  });

  it('converts mWh to Wh', () => {
    expect(formatMwhToWh(60000)).toBe('60.00 Wh');
    expect(formatMwhToWh(59650)).toBe('59.65 Wh');
    expect(formatMwhToWh(null)).toBe('Not Available');
  });
});
