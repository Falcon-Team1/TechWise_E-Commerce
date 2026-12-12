import { useId, useState } from 'react';
import { Link } from 'react-router-dom';
import { Badge, Button, ButtonLink, ErrorState, LoadingState, Textarea } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import { useSession } from '../../hooks/useSession';
import {
  formatMoney,
  getDecisionInterview,
  getRecommendation,
  type InterviewPlan,
  type InterviewQuestion,
  type RecommendationResult,
} from '../../lib/api/techwise';
import { toApiError, type ApiError } from '../../lib/api/errors';
import {
  currentAnswer,
  describeAnswer,
  initialAnswer,
  isAnswerComplete,
  rangeBounds,
  resolveAnswers,
  selectedOptionLabel,
  toggleMultiple,
  withoutBudgetQuestions,
  type InterviewAnswer,
  type InterviewAnswers,
} from './decisionAnswers';
import styles from './shop.module.css';

type Phase = 'idle' | 'loading' | 'questions' | 'submitting' | 'result' | 'error';

export interface DecisionAssistantProps {
  productIds: string[];
  categoryCode: string;
}

/**
 * "Help me choose" for the products already selected in Compare.
 *
 * The backend declares each question's kind. The UI renders that kind, then sends the answer in the
 * shape the backend converter accepts. The deterministic engine owns weights, scores, hard budget
 * filtering and the final ranking; a configured AI provider may only reword prompts or explanations.
 */
export function DecisionAssistant({ productIds, categoryCode }: DecisionAssistantProps) {
  const { session } = useSession();
  const fieldId = useId();
  const [phase, setPhase] = useState<Phase>('idle');
  const [plan, setPlan] = useState<InterviewPlan | null>(null);
  const [index, setIndex] = useState(0);
  const [answers, setAnswers] = useState<InterviewAnswers>({});
  const [submittedAnswers, setSubmittedAnswers] = useState<Record<string, InterviewAnswer>>({});
  const [result, setResult] = useState<RecommendationResult | null>(null);
  const [error, setError] = useState<ApiError | null>(null);

  const start = async () => {
    if (!session) {
      return;
    }

    setPhase('loading');
    setError(null);
    setResult(null);

    try {
      const nextPlan = await getDecisionInterview(productIds, categoryCode);
      setPlan({ ...nextPlan, questions: withoutBudgetQuestions(nextPlan.questions) });
      setIndex(0);
      setAnswers({});
      setSubmittedAnswers({});
      setPhase('questions');
    } catch (caught) {
      setError(toApiError(caught, 'interview-request'));
      setPhase('error');
    }
  };

  const submit = async (finalAnswers: Record<string, InterviewAnswer>) => {
    if (!plan) {
      return;
    }

    setPhase('submitting');
    setError(null);
    setSubmittedAnswers(finalAnswers);

    try {
      const recommendation = await getRecommendation(productIds, finalAnswers, categoryCode, plan.questions);
      setResult(recommendation);
      setPhase('result');
    } catch (caught) {
      setError(toApiError(caught, 'recommendation-request'));
      setPhase('error');
    }
  };

  const question = plan?.questions[index];
  const answer = question ? currentAnswer(question, answers) : undefined;
  const isLast = plan ? index === plan.questions.length - 1 : false;
  const complete = question ? isAnswerComplete(question, answer) : false;

  const goNext = () => {
    if (!plan || !question || !complete) {
      return;
    }

    if (isLast) {
      void submit(resolveAnswers(plan.questions, answers));
      return;
    }

    setIndex((current) => current + 1);
  };

  const restart = () => {
    setPhase('idle');
    setPlan(null);
    setResult(null);
    setAnswers({});
    setSubmittedAnswers({});
    setError(null);
  };

  return (
    <section className={styles.assistant} aria-labelledby="assistant-title">
      <div className={styles.assistantHead}>
        <div>
          <span className={styles.assistantKicker}>Decision surface</span>
          <h2 id="assistant-title" className={styles.assistantTitle}>Help me choose</h2>
          <p className={styles.assistantText}>
            Answer a few questions about how you will use these products. An AI adviser analyses
            their recorded differences, generates the questions and evaluates your answers against
            the stored facts. If the adviser is unavailable, the deterministic engine still ranks
            the shortlist.
          </p>
        </div>
        {phase === 'result' && result ? (
          <Badge tone={result.explanation.generatedBy.startsWith('ai-assisted') ? 'info' : 'neutral'} dot>
            {result.explanation.generatedBy === 'ai-assisted+llm-recommendation'
              ? 'AI recommendation · grounded in recorded facts'
              : result.explanation.generatedBy.startsWith('ai-assisted')
                ? 'AI-assisted explanation · engine score'
                : 'Deterministic engine'}
          </Badge>
        ) : null}
      </div>

      <div className={styles.assistantPanel}>
        {!session ? (
          <div className={styles.altCard}>
            <span>
              Sign in to save a decision run. Your answers are used only to weight the deterministic
              decision engine for this comparison.
            </span>
            <ButtonLink to="/sign-in" size="sm">Sign in to continue</ButtonLink>
          </div>
        ) : null}

        {session && phase === 'idle' ? (
          <div className={styles.assistantActions}>
            <span className={styles.hintText}>
              {productIds.length} products in this comparison. Questions are generated from their
              recorded differences, so each answer maps to a real trade-off.
            </span>
            <Button onClick={() => void start()} iconRight={<Icon name="arrow-right" size={15} />}>
              Start guided choice
            </Button>
          </div>
        ) : null}

        {phase === 'loading' ? <LoadingState label="Preparing your questions…" /> : null}
        {phase === 'submitting' ? <LoadingState label="Weighing your priorities against recorded facts…" /> : null}

        {phase === 'questions' && plan && question ? (
          <QuestionView
            question={question}
            index={index}
            total={plan.questions.length}
            contextSummary={plan.contextSummary}
            generatedBy={plan.generatedBy}
            answer={answer}
            fieldId={`${fieldId}-${question.id}`}
            onAnswer={(next) => setAnswers((current) => ({ ...current, [question.id]: next }))}
            onBack={() => setIndex((current) => Math.max(0, current - 1))}
            onNext={goNext}
            canGoBack={index > 0}
            complete={complete}
            isLast={isLast}
          />
        ) : null}

        {phase === 'result' && result && plan ? (
          <RecommendationView
            result={result}
            plan={plan}
            answers={submittedAnswers}
            onRestart={restart}
          />
        ) : null}

        {phase === 'error' && error ? (
          <>
            <ErrorState
              error={error}
              title="The recommendation could not be completed"
              description={error.status === 401
                ? 'Your session expired. Sign in again and restart the guidance.'
                : 'Nothing was changed. You can retry the questions or keep comparing on facts alone.'}
              onRetry={() => void start()}
            />
            <div className={styles.assistantActions}>
              <Button variant="ghost" onClick={restart}>Back to compare</Button>
              {error.status === 401 ? <ButtonLink to="/sign-in" size="sm">Sign in</ButtonLink> : null}
            </div>
          </>
        ) : null}
      </div>
    </section>
  );
}

interface QuestionViewProps {
  question: InterviewQuestion;
  index: number;
  total: number;
  contextSummary: string;
  generatedBy: string;
  answer: InterviewAnswer | undefined;
  fieldId: string;
  onAnswer: (answer: InterviewAnswer) => void;
  onBack: () => void;
  onNext: () => void;
  canGoBack: boolean;
  complete: boolean;
  isLast: boolean;
}

function QuestionView({
  question,
  index,
  total,
  contextSummary,
  generatedBy,
  answer,
  fieldId,
  onAnswer,
  onBack,
  onNext,
  canGoBack,
  complete,
  isLast,
}: QuestionViewProps) {
  const selected = Array.isArray(answer) ? answer : [];
  const { min, max, step } = rangeBounds(question);
  const rangeLabel = selectedOptionLabel(question, answer);
  const selectionLimit = question.maxSelections ?? question.options.length;

  return (
    <>
      <div className={styles.progress}>
        <span>Question {index + 1} of {total}</span>
        <div className={styles.progressBar}>
          <i style={{ width: `${((index + 1) / total) * 100}%` }} />
        </div>
      </div>

      <p className={styles.hintText}>{contextSummary}</p>

      <div className={styles.question}>
        <h3>{question.prompt}</h3>
        {question.hint ? <p>{question.hint}</p> : null}
        {generatedBy === 'ai-assisted+spec-grounded' ? (
          <p className={styles.hintText}>
            This question was generated from a difference recorded between these products; every
            option is validated by the backend.
          </p>
        ) : generatedBy.startsWith('ai-assisted') ? (
          <p className={styles.hintText}>Question wording was AI-assisted; the answer options are fixed.</p>
        ) : null}
      </div>

      {(question.kind === 'single' || question.kind === 'boolean' || question.kind === 'multiple') ? (
        <>
          {question.kind === 'multiple' ? (
            <p className={styles.selectionHint} aria-live="polite">
              {selected.length} of {selectionLimit} selected
            </p>
          ) : null}
          <div className={styles.optionGrid} role="group" aria-label={question.prompt}>
            {question.options.map((option) => {
              const isSelected = question.kind === 'multiple'
                ? selected.includes(option.value)
                : answer === option.value;

              return (
                <button
                  key={option.value}
                  type="button"
                  className={`${styles.optionCard} ${isSelected ? styles.optionSelected : ''}`}
                  aria-pressed={isSelected}
                  onClick={() => onAnswer(
                    question.kind === 'multiple'
                      ? toggleMultiple(question, answer, option.value)
                      : option.value,
                  )}
                >
                  <b>{option.label}</b>
                  {option.description ? <span>{option.description}</span> : null}
                </button>
              );
            })}
          </div>
        </>
      ) : null}

      {question.kind === 'range' ? (
        <div className={styles.rangeAnswer}>
          <label htmlFor={fieldId}>
            <b>{rangeLabel ?? answer ?? 'Choose a level'}</b>
            <span>Drag to set the importance of portability.</span>
          </label>
          <input
            id={fieldId}
            type="range"
            min={min}
            max={max}
            step={step}
            value={typeof answer === 'string' ? answer : String(min)}
            onChange={(event) => onAnswer(event.target.value)}
          />
          <div className={styles.rangeLabels}>
            {question.options.map((option) => (
              <button
                key={option.value}
                type="button"
                className={`${styles.rangeLabel} ${answer === option.value ? styles.rangeLabelActive : ''}`}
                onClick={() => onAnswer(option.value)}
              >
                {option.label}
              </button>
            ))}
          </div>
        </div>
      ) : null}

      {question.kind === 'text' ? (
        <div className={styles.answerControl}>
          <label htmlFor={fieldId}>Optional context</label>
          <Textarea
            id={fieldId}
            rows={3}
            value={typeof answer === 'string' ? answer : ''}
            onChange={(event) => onAnswer(event.target.value)}
            placeholder="For example: I carry it every day and work near windows"
          />
          <span className={styles.hintText}>Free text is shown as context; it never changes the score.</span>
        </div>
      ) : null}

      <div className={styles.assistantActions}>
        <Button variant="ghost" onClick={onBack} disabled={!canGoBack} iconLeft={<Icon name="arrow-left" size={15} />}>
          Back
        </Button>
        <Button onClick={onNext} disabled={!complete}>
          {isLast ? 'Show my recommendation' : 'Next question'}
        </Button>
      </div>
    </>
  );
}

function RecommendationView({
  result,
  plan,
  answers,
  onRestart,
}: {
  result: RecommendationResult;
  plan: InterviewPlan;
  answers: Record<string, InterviewAnswer>;
  onRestart: () => void;
}) {
  const candidates = [...result.outcome.candidates].sort((left, right) => left.rank - right.rank);
  const winner = candidates[0];
  const runnerUp = candidates[1];
  const close = winner && runnerUp ? Math.abs(winner.score - runnerUp.score) < 0.05 : false;
  const explanation = result.explanation;

  return (
    <div className={styles.resultCard} aria-live="polite">
      <div className={styles.resultTop}>
        <div>
          <span className={styles.resultKicker}>Recommendation context</span>
          <h3 className={styles.resultName}>
            {winner ? `${close ? 'Leading (close result):' : 'Leading option:'} ${winner.productName}` : 'No ranked candidate'}
          </h3>
          <p className={styles.resultMeta}>{explanation.summary}</p>
        </div>
        {winner ? (
          <div className={styles.resultScore}>
            <b>{winner.score.toFixed(2)}</b>
            <span>fit score</span>
          </div>
        ) : null}
      </div>

      {close ? (
        <p className={styles.note} data-tone="warn">
          The leading scores are close. Treat this as a shortlist, not a decisive answer; the ranking
          can change when your priorities change.
        </p>
      ) : null}

      {explanation.fallbackReason ? (
        <p className={styles.hintText}>
          AI explanation was not used; the explanation above is based on the recorded scores.
        </p>
      ) : null}

      <div className={styles.resultColumns}>
        <div>
          <span className={styles.resultLabel}>Signals from recorded facts</span>
          <ul className={styles.whyList}>
            {explanation.why.map((reason) => (
              <li key={reason}><Icon name="check-circle" size={14} /> {reason}</li>
            ))}
          </ul>
        </div>
        <div>
          <span className={styles.resultLabel}>Trade-offs</span>
          {explanation.tradeOffs.length === 0 ? (
            <p className={styles.hintText}>No trade-off was recorded for the leading option.</p>
          ) : (
            <ul className={styles.tradeList}>
              {explanation.tradeOffs.map((item) => (
                <li key={item}><Icon name="info" size={14} /> {item}</li>
              ))}
            </ul>
          )}
        </div>
      </div>

      {candidates.length > 0 ? (
        <div>
          <span className={styles.resultLabel}>Ranked shortlist</span>
          <ul className={styles.rankedList}>
            {candidates.map((candidate) => (
              <li key={candidate.productId}>
                <span className={styles.rankNumber}>{candidate.rank}</span>
                <span>{candidate.productName}</span>
                <span>{formatMoney(candidate.price)}</span>
                <b>{candidate.score.toFixed(2)}</b>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      <div>
        <span className={styles.resultLabel}>Your requirements</span>
        <ul className={styles.requirementList}>
          {plan.questions.map((question) => (
            <li key={question.id}>
              <span>{question.prompt}</span>
              <b>{describeAnswer(question, answers[question.id] ?? initialAnswer(question))}</b>
            </li>
          ))}
        </ul>
      </div>

      {winner ? (
        <div>
          <span className={styles.resultLabel}>Recorded-fact breakdown retained for traceability</span>
          <div className={styles.breakdown}>
            {winner.breakdown.filter((item) => item.normalisedScore !== null).map((item) => (
              <div key={item.criterionCode} className={styles.breakdownRow}>
                <span>{item.displayName}</span>
                <i><b style={{ width: `${Math.round((item.normalisedScore ?? 0) * 100)}%` }} /></i>
                <span>{(item.weight * 100).toFixed(0)}%</span>
              </div>
            ))}
          </div>
          <p className={styles.hintText} style={{ marginTop: 8 }}>
            Rule {result.outcome.ruleVersionLabel} · missing data is reported as Unknown, never as satisfied.
          </p>
        </div>
      ) : null}

      <div className={styles.assistantActions}>
        <Button variant="ghost" size="sm" onClick={onRestart}>Try different priorities</Button>
        {winner ? (
          <Link className="text-link" to={`/product/${winner.productId}`}>
            View the leading product <Icon name="arrow-right" size={13} />
          </Link>
        ) : null}
      </div>
    </div>
  );
}
