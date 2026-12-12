import { describe, expect, it } from 'vitest';
import { formatMoney } from './techwise';

describe('formatMoney', () => {
  it('renders the product-native currency instead of one assumed currency', () => {
    expect(formatMoney(1234, 'GBP')).toContain('£');
    expect(formatMoney(1234, 'USD')).not.toContain('£');
    expect(formatMoney(1234, 'EGP')).toContain('1,234');
  });

  it('shows an honest gap rather than converting a missing amount', () => {
    expect(formatMoney(null, 'GBP')).toBe('—');
  });
});
