import { useState } from 'react';
import type { FormEvent } from 'react';
import { Badge, Button, Card, CardHeader, SelectField, TextField } from '../../components/ui';
import { ingestProductFact, recordProductConflict } from '../../lib/api/techwise';
import type { FactProvenance } from '../../lib/api/techwise';
import styles from './techwise.module.css';

const producers = ['Reviewer', 'UserReported', 'Manufacturer', 'Laboratory', 'Telemetry', 'AiGenerated'];
const sourceTypes = ['PlatformInspection', 'Manufacturer', 'IndependentLaboratory', 'Reviewer', 'UserReported', 'AiGenerated'];
const confidences = ['High', 'Medium', 'Low', 'Unknown'];
const verifiedProducers = ['Manufacturer', 'Laboratory', 'Telemetry'];

type Feedback = { tone: 'good' | 'warn'; text: string } | null;

function messageFrom(error: unknown): string {
  return error instanceof Error ? error.message : 'The request could not be completed.';
}

/**
 * Reviewer/admin-only write surface. It submits facts for backend validation; it never computes a
 * verification state itself. The AI option is forced to Unverified so generated text cannot be
 * promoted to a verified product fact from this form.
 */
export function TruthWritePanel({
  productId,
  facts,
  onSaved,
}: {
  productId: string;
  facts: FactProvenance[];
  onSaved: () => Promise<void>;
}) {
  const [factName, setFactName] = useState('');
  const [value, setValue] = useState('');
  const [producer, setProducer] = useState('Reviewer');
  const [verification, setVerification] = useState('SourceAttributed');
  const [confidence, setConfidence] = useState('Medium');
  const [sourceType, setSourceType] = useState('PlatformInspection');
  const [sourceReference, setSourceReference] = useState('');
  const [publisher, setPublisher] = useState('');
  const [sourceUrl, setSourceUrl] = useState('');
  const [evidenceId, setEvidenceId] = useState('');
  const [firstFactId, setFirstFactId] = useState('');
  const [secondFactId, setSecondFactId] = useState('');
  const [conflictDescription, setConflictDescription] = useState('');
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<Feedback>(null);

  const verificationOptions = producer === 'AiGenerated'
    ? ['Unverified']
    : verifiedProducers.includes(producer)
      ? ['SourceAttributed', 'PlatformVerified', 'Unverified', 'Disputed']
      : ['SourceAttributed', 'Unverified', 'Disputed'];

  const submitFact = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setFeedback(null);
    setBusy(true);

    try {
      const result = await ingestProductFact(productId, {
        factName,
        textValue: value,
        producerTypeCode: producer,
        verificationStatusCode: producer === 'AiGenerated' ? 'Unverified' : verification,
        confidenceLevelCode: confidence,
        source: {
          sourceTypeCode: sourceType,
          sourceReference,
          publisherName: publisher || null,
          url: sourceUrl || null,
        },
        evidenceSubmissionId: evidenceId || null,
      });

      setFeedback({
        tone: 'good',
        text: result.created ? 'Fact recorded with its source.' : 'This fact was already recorded; no duplicate was created.',
      });
      setFactName('');
      setValue('');
      setSourceReference('');
      setPublisher('');
      setSourceUrl('');
      setEvidenceId('');
      await onSaved();
    } catch (error) {
      setFeedback({ tone: 'warn', text: messageFrom(error) });
    } finally {
      setBusy(false);
    }
  };

  const submitConflict = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setFeedback(null);
    setBusy(true);

    try {
      await recordProductConflict(productId, firstFactId, {
        otherProductFactId: secondFactId,
        description: conflictDescription,
      });
      setFeedback({ tone: 'good', text: 'Conflict recorded. Both values remain visible to shoppers.' });
      setConflictDescription('');
      await onSaved();
    } catch (error) {
      setFeedback({ tone: 'warn', text: messageFrom(error) });
    } finally {
      setBusy(false);
    }
  };

  return (
    <Card>
      <CardHeader
        kicker="Reviewer tools"
        title="Record a sourced fact"
        description="The backend validates every field and writes the audit record. Roles only unlock this form; they do not bypass validation."
        action={<Badge tone="warning">Reviewer / Administrator</Badge>}
      />

      {feedback ? <p className={styles.note} data-tone={feedback.tone} role="status">{feedback.text}</p> : null}

      <form className={styles.truthForm} onSubmit={(event) => void submitFact(event)}>
        <TextField label="Fact name" required value={factName} onChange={(event) => setFactName(event.target.value)} />
        <TextField label="Text value" required value={value} onChange={(event) => setValue(event.target.value)} />
        <SelectField label="Producer" value={producer} onChange={(event) => setProducer(event.target.value)}>
          {producers.map((option) => <option key={option} value={option}>{option}</option>)}
        </SelectField>
        <SelectField label="Verification" value={producer === 'AiGenerated' ? 'Unverified' : verification} disabled={producer === 'AiGenerated'} onChange={(event) => setVerification(event.target.value)}>
          {verificationOptions.map((option) => <option key={option} value={option}>{option}</option>)}
        </SelectField>
        <SelectField label="Confidence" value={confidence} onChange={(event) => setConfidence(event.target.value)}>
          {confidences.map((option) => <option key={option} value={option}>{option}</option>)}
        </SelectField>
        <SelectField label="Source type" value={sourceType} onChange={(event) => setSourceType(event.target.value)}>
          {sourceTypes.map((option) => <option key={option} value={option}>{option}</option>)}
        </SelectField>
        <TextField label="Source reference" required value={sourceReference} onChange={(event) => setSourceReference(event.target.value)} hint="Document ID, inspection reference, or publisher record." />
        <TextField label="Publisher" value={publisher} onChange={(event) => setPublisher(event.target.value)} />
        <TextField label="Source URL" type="url" value={sourceUrl} onChange={(event) => setSourceUrl(event.target.value)} />
        <TextField label="Evidence submission ID" value={evidenceId} onChange={(event) => setEvidenceId(event.target.value)} hint="Optional; must belong to this product." />
        <div className={styles.truthFormWide}>
          <Button type="submit" loading={busy} disabled={busy}>Record fact</Button>
        </div>
      </form>

      <hr />

      <CardHeader
        kicker="Conflicts"
        title="Record conflicting facts"
        description="Select two stored facts for this product. The platform keeps both recorded values and does not silently choose a winner."
      />
      <form className={styles.truthForm} onSubmit={(event) => void submitConflict(event)}>
        <SelectField label="First fact" required value={firstFactId} onChange={(event) => setFirstFactId(event.target.value)}>
          <option value="">Select a fact</option>
          {facts.map((fact) => <option key={fact.productFactId} value={fact.productFactId}>{fact.displayName ?? fact.factName}: {fact.value ?? '—'}</option>)}
        </SelectField>
        <SelectField label="Conflicting fact" required value={secondFactId} onChange={(event) => setSecondFactId(event.target.value)}>
          <option value="">Select a fact</option>
          {facts.map((fact) => <option key={fact.productFactId} value={fact.productFactId}>{fact.displayName ?? fact.factName}: {fact.value ?? '—'}</option>)}
        </SelectField>
        <TextField containerClassName={styles.truthFormWide} label="Why these facts conflict" required value={conflictDescription} onChange={(event) => setConflictDescription(event.target.value)} />
        <div className={styles.truthFormWide}>
          <Button type="submit" variant="secondary" loading={busy} disabled={busy || facts.length < 2}>Record conflict</Button>
        </div>
      </form>
    </Card>
  );
}
