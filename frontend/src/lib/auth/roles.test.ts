import { describe, expect, it } from 'vitest';
import { canReview, hasAnyRole, isAdministrator } from './roles';

describe('role helpers', () => {
  it('rejects an empty or missing role list', () => {
    expect(hasAnyRole(undefined, ['Reviewer'])).toBe(false);
    expect(hasAnyRole([], ['Reviewer'])).toBe(false);
  });

  it('does not treat a customer as a reviewer', () => {
    expect(canReview(['Customer'])).toBe(false);
    expect(canReview(['Customer', 'Seller'])).toBe(false);
    expect(isAdministrator(['Customer', 'Seller'])).toBe(false);
  });

  it('allows reviewers and administrators', () => {
    expect(canReview(['Reviewer'])).toBe(true);
    expect(canReview(['Customer', 'Administrator'])).toBe(true);
    expect(isAdministrator(['Administrator'])).toBe(true);
    expect(isAdministrator(['Reviewer'])).toBe(false);
  });
});
