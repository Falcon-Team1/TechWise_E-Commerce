import { describe, expect, it } from 'vitest';
import type { InterviewQuestion } from '../../lib/api/techwise';
import {
  currentAnswer,
  initialAnswer,
  isAnswerComplete,
  resolveAnswers,
  toggleMultiple,
  withoutBudgetQuestions,
} from './decisionAnswers';

const base = {
  id: 'q',
  prompt: 'Question?',
  hint: null,
  options: [],
};

const multiple: InterviewQuestion = {
  ...base,
  id: 'usage',
  kind: 'multiple',
  options: [
    { value: 'a', label: 'A', description: null },
    { value: 'b', label: 'B', description: null },
  ],
  maxSelections: 2,
};

const range: InterviewQuestion = {
  ...base,
  id: 'portability',
  kind: 'range',
  options: [],
  min: 0,
  max: 2,
  step: 1,
};

const number: InterviewQuestion = {
  ...base,
  id: 'quantity',
  kind: 'number',
  options: [],
  min: 100,
  max: 500,
  step: 1,
};

describe('decision interview answer semantics', () => {
  it('requires at least one multi-select answer and respects maxSelections', () => {
    expect(isAnswerComplete(multiple, [])).toBe(false);
    expect(isAnswerComplete(multiple, ['a'])).toBe(true);
    expect(isAnswerComplete(multiple, ['a', 'b'])).toBe(true);
    expect(isAnswerComplete(multiple, ['a', 'b', 'a'])).toBe(false);

    expect(toggleMultiple(multiple, ['a'], 'b')).toEqual(['a', 'b']);
    expect(toggleMultiple(multiple, ['a', 'b'], 'a')).toEqual(['b']);
  });

  it('starts a range at its deterministic midpoint and validates numeric bounds', () => {
    expect(initialAnswer(range)).toBe('1');
    expect(isAnswerComplete(range, currentAnswer(range, {}))).toBe(true);
    expect(isAnswerComplete(number, '50')).toBe(false);
    expect(isAnswerComplete(number, '250')).toBe(true);
    expect(isAnswerComplete(number, '600')).toBe(false);
  });

  it('allows optional free text to be empty but requires a single choice', () => {
    expect(isAnswerComplete({ ...base, kind: 'text' }, '')).toBe(true);
    expect(isAnswerComplete({ ...base, kind: 'single', options: multiple.options }, '')).toBe(false);
  });

  it('keeps multi-select answers as arrays when serialising for the backend', () => {
    const resolved = resolveAnswers(
      [multiple, range],
      { usage: ['a', 'b'], portability: '2' },
    );

    expect(resolved).toEqual({ usage: ['a', 'b'], portability: '2' });
  });

  it('drops legacy price-bounded budget questions from the compare plan', () => {
    const budget: InterviewQuestion = {
      ...base,
      id: 'budget',
      kind: 'number',
      options: [],
      min: 18,
      max: 99,
      step: 1,
    };
    const budgetCap: InterviewQuestion = {
      ...base,
      id: 'budgetCap',
      kind: 'boolean',
      options: [
        { value: 'true', label: 'Yes', description: null },
        { value: 'false', label: 'No', description: null },
      ],
    };
    const priority: InterviewQuestion = {
      ...base,
      id: 'priority',
      kind: 'single',
      options: multiple.options,
    };

    expect(withoutBudgetQuestions([multiple, budget, budgetCap, priority]))
      .toEqual([multiple, priority]);
    expect(resolveAnswers(withoutBudgetQuestions([multiple, budget]), { usage: ['a'] }))
      .toEqual({ usage: ['a'] });
  });
});
