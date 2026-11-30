/**
 * Role helpers for progressive disclosure only.
 *
 * They decide whether to show a link or a page shell. They are never the authorization boundary:
 * the API rejects an unauthorized call with 401/403 regardless of what the browser renders.
 */

export const REVIEWER_ROLES = ['Reviewer', 'Administrator'] as const;
export const ADMIN_ROLES = ['Administrator'] as const;

export function hasAnyRole(
  roles: readonly string[] | undefined | null,
  required: readonly string[],
): boolean {
  if (!roles || roles.length === 0) {
    return false;
  }

  return required.some((role) => roles.includes(role));
}

export function canReview(roles: readonly string[] | undefined | null): boolean {
  return hasAnyRole(roles, REVIEWER_ROLES);
}

export function isAdministrator(roles: readonly string[] | undefined | null): boolean {
  return hasAnyRole(roles, ADMIN_ROLES);
}
