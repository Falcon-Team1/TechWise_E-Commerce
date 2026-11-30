import { renderToString } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { FactTable } from './components';
import type { FactProvenance } from '../../lib/api/techwise';

const sourcedFact: FactProvenance = {
  productFactId: 'fact-1',
  factName: 'battery_capacity_wh',
  displayName: 'Battery capacity',
  value: '80',
  producerType: 'Laboratory',
  verificationStatus: 'PlatformVerified',
  confidenceLevel: 'High',
  sourceReference: 'lab-report-42',
  sourcePublisher: 'Independent lab',
  isUnsourced: false,
  isDemoData: false,
  evidence: [{
    evidenceSubmissionId: 'submission-1',
    evidenceItemId: 'item-1',
    evidenceTypeCode: 'Receipt',
    fileName: 'inspection.pdf',
    storageReference: 'dev://inspection.pdf',
    submittedAt: '2026-11-27T00:00:00Z',
    reviewStatus: 'Approved',
  }],
  conflicts: [{
    informationConflictId: 'conflict-1',
    productFactId: 'fact-1',
    otherFactId: 'fact-2',
    otherFactName: 'battery_capacity_wh',
    otherValue: '75',
    otherSourceReference: 'seller-claim-19',
    description: 'Sources disagree on capacity.',
    resolutionStatusCode: null,
    detectedAt: '2026-11-27T00:00:00Z',
  }],
};

describe('FactTable', () => {
  it('shows verification, confidence, evidence, and both sides of a conflict', () => {
    const html = renderToString(<FactTable facts={[sourcedFact]} />);

    expect(html).toContain('Platform Verified');
    expect(html).toContain('High');
    expect(html).toContain('lab-report-42');
    expect(html).toContain('inspection.pdf');
    expect(html).toContain('75');
    expect(html).toContain('Sources disagree on capacity.');
  });

  it('labels demo data and unsourced facts instead of implying verification', () => {
    const html = renderToString(<FactTable facts={[{
      ...sourcedFact,
      producerType: 'DemoDataset',
      verificationStatus: 'Unverified',
      confidenceLevel: 'Unknown',
      isDemoData: true,
      isUnsourced: true,
      evidence: [],
      conflicts: [],
    }]} />);

    expect(html).toContain('demo dataset');
    expect(html).toContain('No source recorded');
    expect(html).toContain('Unverified');
  });
});
