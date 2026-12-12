import { useEffect, useMemo, useRef, useState } from 'react';
import { Badge, Button, Callout, Card, CardHeader, LoadingState } from '../../components/ui';
import { useApiResource } from '../../hooks/useApiResource';
import {
  evaluateProductFit,
  explainProductFit,
  getProductFitQuestions,
  type ProductFitAnswer,
  type ProductFitCheck,
  type ProductFitResult,
} from '../../lib/api/techwise';
import styles from './shop.module.css';

interface ProductFitPanelProps {
  id: string;
  productId: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

/**
 * Single-product fit check. It is deliberately separate from comparing several products: the
 * questions are tied to this product's category, the backend evaluates every answer against stored
 * facts, and this component only renders the verdict. It never invents a percentage locally.
 */
export function ProductFitPanel({ id, productId, open, onOpenChange }: ProductFitPanelProps) {
  const plan = useApiResource((signal) => getProductFitQuestions(productId, signal), {
    enabled: open,
    key: productId,
  });
  const headingRef = useRef<HTMLHeadingElement>(null);
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [result, setResult] = useState<ProductFitResult | null>(null);
  const [resultSignature, setResultSignature] = useState<string | null>(null);
  const [evaluating, setEvaluating] = useState(false);
  const [explaining, setExplaining] = useState(false);
  const [explanationNote, setExplanationNote] = useState<string | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const explainRequestRef = useRef(0);

  useEffect(() => {
    if (!open) {
      return;
    }

    // The panel is opened by a button in the decision area; move focus to its heading so keyboard
    // and screen-reader users land on the new content instead of staying on the trigger.
    headingRef.current?.focus();
  }, [open]);

  const submitted = useMemo<ProductFitAnswer[]>(
    () =>
      (plan.data?.questions ?? [])
        .filter((question) => (answers[question.id] ?? '').trim().length > 0)
        .map((question) => ({ questionId: question.id, value: answers[question.id].trim() })),
    [answers, plan.data],
  );

  const signature = useMemo(
    () => JSON.stringify([...submitted].sort((left, right) => left.questionId.localeCompare(right.questionId))),
    [submitted],
  );
  const stale = result !== null && signature !== resultSignature;

  if (!open) {
    return null;
  }

  const setAnswer = (questionId: string, value: string) => {
    setAnswers((previous) => ({ ...previous, [questionId]: value }));
  };

  const evaluate = async () => {
    if (submitted.length === 0 || evaluating) {
      return;
    }

    const requestId = ++explainRequestRef.current;

    setEvaluating(true);
    setFailure(null);
    setExplanationNote(null);

    try {
      const next = await evaluateProductFit(productId, submitted);

      if (explainRequestRef.current !== requestId) {
        return;
      }

      setResult(next);
      setResultSignature(signature);

      if (next.evaluable === 0) {
        // Nothing could be checked against recorded facts, so there is no result for a provider to
        // explain. A deterministic statement is the honest output.
        setExplaining(false);
        return;
      }

      setExplaining(true);

      // The verdict is already on screen. The provider narrative is a bounded upgrade; if it is
      // slow or rejected, the deterministic summary stays and the fallback is stated plainly.
      void explainProductFit(productId, submitted)
        .then((explanation) => {
          if (explainRequestRef.current !== requestId) {
            return;
          }

          setResult((current) =>
            current
              ? {
                  ...current,
                  summary: explanation.summary,
                  generatedBy: explanation.generatedBy,
                  fallbackReason: explanation.fallbackReason,
                }
              : current,
          );
          setExplanationNote(explanation.fallbackReason);
        })
        .catch(() => {
          if (explainRequestRef.current === requestId) {
            setExplanationNote('The live explanation was not available. The deterministic summary is shown.');
          }
        })
        .finally(() => {
          if (explainRequestRef.current === requestId) {
            setExplaining(false);
          }
        });
    } catch (error) {
      if (explainRequestRef.current === requestId) {
        setFailure(
          error instanceof Error
            ? error.message
            : 'The fit check could not be completed. Please try again.',
        );
      }
    } finally {
      setEvaluating(false);
    }
  };

  const total = plan.data?.questions.length ?? 0;

  return (
    <Card id={id} className={styles.fitPanel}>
      <CardHeader
        kicker="Product fit"
        title={<span ref={headingRef} tabIndex={-1}>Is this right for me?</span>}
        description="Short questions, checked against this product's recorded facts. Nothing is saved."
        action={
          <Button variant="ghost" size="sm" onClick={() => onOpenChange(false)}>
            Close
          </Button>
        }
      />

      {plan.isLoading ? <LoadingState label="Preparing questions for this product…" /> : null}

      {plan.error ? (
        <Callout tone={plan.error.status === 400 ? 'info' : 'danger'} title="Questions are not available">
          {plan.error.status === 400
            ? 'A fit check is not available for this category yet. The rest of the product page still reflects the recorded facts.'
            : plan.error.userMessage}
          {plan.error.status !== 400 ? (
            <p className={styles.fitRetryRow}>
              <Button variant="secondary" size="sm" onClick={() => void plan.reload()}>
                Try again
              </Button>
            </p>
          ) : null}
        </Callout>
      ) : null}

      {plan.data ? (
        <>
          <p className={styles.fitContext}>{plan.data.contextSummary}</p>

          <div className={styles.fitQuestions}>
            {plan.data.questions.map((question, index) => {
              const inputId = `fit-${productId}-${question.id}`;
              const hintId = question.hint ? `${inputId}-hint` : undefined;

              return (
                <div key={question.id} className={styles.fitQuestion}>
                  <label className={styles.fitQuestionLabel} htmlFor={inputId}>
                    <span>
                      <span className={styles.fitQuestionNumber} aria-hidden="true">
                        {index + 1}
                      </span>
                      {question.prompt}
                    </span>
                    {question.isMustHave ? <Badge tone="neutral">Must-have</Badge> : null}
                  </label>

                  {question.kind === 'number' ? (
                    <div className={styles.fitNumberRow}>
                      <input
                        id={inputId}
                        type="number"
                        inputMode="decimal"
                        min={question.min ?? undefined}
                        max={question.max ?? undefined}
                        step={question.step ?? undefined}
                        value={answers[question.id] ?? ''}
                        aria-describedby={hintId}
                        onChange={(event) => setAnswer(question.id, event.target.value)}
                      />
                      {question.currency ? (
                        <span className={styles.fitNumberSuffix}>{question.currency}</span>
                      ) : null}
                    </div>
                  ) : (
                    <select
                      id={inputId}
                      value={answers[question.id] ?? ''}
                      aria-describedby={hintId}
                      onChange={(event) => setAnswer(question.id, event.target.value)}
                    >
                      <option value="">Choose an answer</option>
                      {question.options.map((option) => (
                        <option key={option.value} value={option.value}>
                          {option.label}
                        </option>
                      ))}
                    </select>
                  )}

                  {question.hint ? (
                    <p id={hintId} className={styles.fitHint}>
                      {question.hint}
                    </p>
                  ) : null}
                </div>
              );
            })}
          </div>

          <div className={styles.fitActions}>
            <Button
              variant="secondary"
              loading={evaluating}
              disabled={submitted.length === 0}
              onClick={() => void evaluate()}
            >
              {result ? 'Update result' : 'Check the fit'}
            </Button>
            <span className={styles.fitAnswered}>
              {submitted.length} of {total} questions answered
            </span>
          </div>

          {failure ? (
            <Callout tone="danger" title="The fit check did not finish">
              {failure}
            </Callout>
          ) : null}

          {stale && result ? (
            <Callout tone="info" title="Your answers changed">
              Update the result to see how the new answers compare with the recorded facts.
            </Callout>
          ) : null}
        </>
      ) : null}

      {result ? (
        <FitResult
          result={result}
          stale={stale}
          explaining={explaining}
          explanationNote={explanationNote}
        />
      ) : null}
    </Card>
  );
}

function FitResult({
  result,
  stale,
  explaining,
  explanationNote,
}: {
  result: ProductFitResult;
  stale: boolean;
  explaining: boolean;
  explanationNote: string | null;
}) {
  const fits = result.checks.filter((check) => check.status === 'fit');
  const doesNotFit = result.checks.filter((check) => check.status === 'does_not_fit');
  const unknown = result.checks.filter((check) => check.status === 'unknown');
  const live = result.generatedBy.includes('ai-assisted');

  return (
    <div className={styles.fitResult} aria-live="polite" aria-busy={stale || undefined} data-testid="product-fit-result">
      <div className={styles.fitResultHead}>
        <div>
          <div className={styles.fitResultKicker}>Your result</div>
          <div className={styles.fitResultLabel}>
            {result.matchLabel}
          </div>
        </div>
        <Badge tone={live ? 'success' : 'neutral'}>
          <span data-testid="fit-explanation-state">
            {live
              ? 'Live AI explanation · backend validated'
              : explaining
                ? 'Composing live explanation…'
                : 'Deterministic explanation'}
          </span>
        </Badge>
      </div>

      {result.showMatchPercent ? (
        <div className={styles.fitScore}>
          <span className={styles.fitScoreValue} data-testid="fit-percent">{result.matchPercent}%</span>
          <span className={styles.fitScoreLabel}>Match with your stated preferences</span>
        </div>
      ) : (
        <Callout tone="warning" title="No match score is shown">
          A score appears only when enough recorded evidence can be checked and every must-have is
          met. {result.matchLabel}.
        </Callout>
      )}

      <p className={styles.fitCoverage}>
        <strong>
          {result.evaluable} of {result.answered}
        </strong>{' '}
        stated preferences could be checked against the recorded facts
        {result.showMatchPercent ? ` · ${result.evidenceCoveragePercent}% evidence coverage` : ''}.
      </p>

      <p className={styles.fitSummary}>{result.summary}</p>

      {(explanationNote ?? result.fallbackReason) ? (
        <p className={styles.fitFallback}>
          Live explanation not used: {explanationNote ?? result.fallbackReason}
        </p>
      ) : null}

      <FitGroup
        title="Fits your stated preferences"
        tone="fit"
        checks={fits}
        empty="No answered preference is confirmed by the recorded facts."
      />
      <FitGroup
        title="Does not fit"
        tone="does-not-fit"
        checks={doesNotFit}
        empty="No answered preference is contradicted by the recorded facts."
      />
      <FitGroup
        title="The catalogue does not say"
        tone="unknown"
        checks={unknown}
        empty="Every answered preference had recorded evidence."
      />
    </div>
  );
}

function FitGroup({
  title,
  tone,
  checks,
  empty,
}: {
  title: string;
  tone: 'fit' | 'does-not-fit' | 'unknown';
  checks: ProductFitCheck[];
  empty: string;
}) {
  return (
    <section className={styles.fitGroup} data-tone={tone} data-testid={`fit-group-${tone}`}>
      <h4 className={styles.fitGroupTitle}>
        {title}
        <span className={styles.fitGroupCount}>{checks.length}</span>
      </h4>
      {checks.length === 0 ? (
        <p className={styles.fitEmpty}>{empty}</p>
      ) : (
        <ul className={styles.fitCheckList}>
          {checks.map((check) => (
            <li key={check.questionId} className={styles.fitCheck}>
              <div className={styles.fitCheckHead}>
                <span>{check.question}</span>
                <span className={styles.fitCheckAnswer}>You: {check.answerLabel}</span>
              </div>
              <p className={styles.fitCheckExplanation}>{check.explanation}</p>
              {check.recordedValue || check.sourceStatus ? (
                <p className={styles.fitCheckEvidence}>
                  {check.recordedValue ? `Recorded: ${check.recordedValue}` : 'No recorded value'}
                  {check.sourceStatus ? ` · ${check.sourceStatus}` : ''}
                </p>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
