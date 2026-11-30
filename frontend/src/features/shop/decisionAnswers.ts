import type { InterviewQuestion } from '../../lib/api/techwise';

/** One guided answer. Scalars cover single/boolean/number/range/text; arrays cover multiple. */
export type InterviewAnswer = string | string[];
export type InterviewAnswers = Record<string, InterviewAnswer | undefined>;

function numericBounds(question: InterviewQuestion): { min: number; max: number; step: number } {
  const min = question.min ?? 0;
  const max = question.max ?? Math.max(min, question.options.length - 1);
  const step = question.step && question.step > 0 ? question.step : 1;

  return { min, max, step };
}

function align(value: number, step: number, min: number): number {
  const aligned = min + Math.round((value - min) / step) * step;
  const decimals = step.toString().split('.')[1]?.length ?? 0;

  return Number(aligned.toFixed(decimals));
}

/** A deterministic starting value so a range control is always a real answer, not a guess. */
export function initialAnswer(question: InterviewQuestion): InterviewAnswer | undefined {
  switch (question.kind) {
    case 'range': {
      const { min, max, step } = numericBounds(question);
      return String(align((min + max) / 2, step, min));
    }
    case 'multiple':
      return [];
    case 'text':
      return '';
    default:
      return undefined;
  }
}

export function currentAnswer(question: InterviewQuestion, answers: InterviewAnswers): InterviewAnswer | undefined {
  return answers[question.id] ?? initialAnswer(question);
}

function asNumber(value: InterviewAnswer | undefined): number | null {
  if (typeof value !== 'string' || value.trim() === '') {
    return null;
  }

  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
}

/** Validates against the semantics declared by the backend; optional free text may be empty. */
export function isAnswerComplete(question: InterviewQuestion, answer: InterviewAnswer | undefined): boolean {
  switch (question.kind) {
    case 'multiple': {
      const values = Array.isArray(answer) ? answer.filter((value) => value.trim() !== '') : [];
      const maximum = question.maxSelections ?? Math.max(values.length, 0);

      return values.length > 0 && values.length <= maximum;
    }
    case 'number':
    case 'range': {
      const value = asNumber(answer);

      if (value === null) {
        return false;
      }

      if (question.min !== null && question.min !== undefined && value < Number(question.min)) {
        return false;
      }

      if (question.max !== null && question.max !== undefined && value > Number(question.max)) {
        return false;
      }

      return true;
    }
    case 'text':
      return typeof answer === 'string';
    case 'boolean':
    case 'single':
      return typeof answer === 'string' && answer.trim() !== '';
    default:
      return false;
  }
}

export function toggleMultiple(
  question: InterviewQuestion,
  answer: InterviewAnswer | undefined,
  value: string,
): InterviewAnswer {
  const selected = Array.isArray(answer) ? answer : [];
  const maximum = question.maxSelections ?? selected.length + 1;

  if (selected.includes(value)) {
    return selected.filter((item) => item !== value);
  }

  if (selected.length >= maximum) {
    return selected;
  }

  return [...selected, value];
}

/** Fills deterministic defaults and returns only scalar/array values the backend accepts. */
export function resolveAnswers(
  questions: InterviewQuestion[],
  answers: InterviewAnswers,
): Record<string, InterviewAnswer> {
  const resolved: Record<string, InterviewAnswer> = {};

  for (const question of questions) {
    const value = currentAnswer(question, answers);

    if (value !== undefined) {
      resolved[question.id] = value;
    }
  }

  return resolved;
}

/**
 * Budget is not part of the Compare question flow: product prices must not define an allowed
 * range. Older API builds can still return the legacy price-bounded budget questions, so they are
 * dropped before the plan is rendered or answered.
 */
export function withoutBudgetQuestions(questions: InterviewQuestion[]): InterviewQuestion[] {
  return questions.filter((question) => question.id !== 'budget' && question.id !== 'budgetCap');
}

export function selectedOptionLabel(question: InterviewQuestion, answer: InterviewAnswer | undefined): string | null {
  if (typeof answer !== 'string') {
    return null;
  }

  return question.options.find((option) => option.value === answer)?.label ?? null;
}

export function rangeBounds(question: InterviewQuestion): { min: number; max: number; step: number } {
  return numericBounds(question);
}

/** Human-readable answer summary so users can see the requirements they supplied. */
export function describeAnswer(question: InterviewQuestion, answer: InterviewAnswer | undefined): string {
  if (Array.isArray(answer)) {
    const labels = answer
      .map((value) => question.options.find((option) => option.value === value)?.label ?? value)
      .filter(Boolean);

    return labels.length > 0 ? labels.join(', ') : 'Not answered';
  }

  if (answer === undefined || answer === '') {
    return 'No extra constraint';
  }

  return selectedOptionLabel(question, answer) ?? answer;
}
