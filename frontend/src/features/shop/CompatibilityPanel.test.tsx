import { renderToString } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import {
  CompatibilityNotApplicableNotice,
  CompatibilityOutcomeBadge,
  ProductCompatibilityPanel,
} from './CompatibilityPanel';
import type { CompatibilityVerdict } from '../../lib/api/techwise';

const notApplicable: CompatibilityVerdict = {
  subjectProductId: 'product-1',
  subjectProductName: 'Daily Mineral SPF 50',
  targetProductId: 'product-2',
  targetProductName: 'Balance Gel Moisturizer',
  relationshipType: 'compatible_with',
  outcome: 'NotApplicable',
  isUnknown: false,
  isNotApplicable: true,
  conditions: [],
  explanation: 'Compatibility is not a supported question for this category.',
  sourceReference: null,
  recordedAt: null,
};

const compatible: CompatibilityVerdict = {
  ...notApplicable,
  outcome: 'Compatible',
  isNotApplicable: false,
  explanation: 'A recorded assertion exists for this direction.',
};

describe('compatibility NotApplicable presentation', () => {
  it('renders a normal "Not applicable" label instead of an outcome or an unknown state', () => {
    const html = renderToString(<CompatibilityOutcomeBadge verdict={notApplicable} />);

    expect(html).toContain('Not applicable');
    expect(html).not.toContain('Unknown');
    expect(html).not.toContain('NotApplicable');
  });

  it('keeps the real outcome for a category that supports compatibility', () => {
    const html = renderToString(<CompatibilityOutcomeBadge verdict={compatible} />);

    expect(html).toContain('Compatible');
    expect(html).not.toContain('Not applicable');
  });

  it('explains that a non-applicable category is not an unknown assertion', () => {
    const html = renderToString(<CompatibilityNotApplicableNotice />);

    expect(html).toContain('Compatibility is not applicable to this category');
    expect(html).toContain('not an unknown result');
    expect(html).toContain('role="status"');
    expect(html).not.toContain('role="alert"');
    expect(html).not.toContain('Something went wrong');
  });

  it('shows the notice on the product panel before any assertion is requested', () => {
    const html = renderToString(
      <ProductCompatibilityPanel productId="product-1" supportsCompatibility={false} />,
    );

    expect(html).toContain('Compatibility is not applicable to this category');
    expect(html).not.toContain('No compatibility assertion has been recorded');
    expect(html).not.toContain('Something went wrong');
    expect(html).not.toContain('role="alert"');
  });
});
