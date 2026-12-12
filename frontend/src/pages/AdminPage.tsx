import { useState, type FormEvent, type ReactNode } from 'react';
import {
  Badge,
  Button,
  ButtonLink,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { isApiError } from '../lib/api/errors';
import {
  getAdminUsers,
  getRoleChangeAudit,
  grantUserRole,
  revokeUserRole,
  type AdminRoleChangeAuditEntry,
  type AdminUserView,
} from '../lib/api/techwise';
import { isAdministrator } from '../lib/auth/roles';

const manageableRoles = ['Customer', 'Seller', 'Reviewer', 'Administrator'] as const;

function roleFromMetadata(entry: AdminRoleChangeAuditEntry): string | null {
  if (!entry.metadataJson) {
    return null;
  }

  try {
    const parsed = JSON.parse(entry.metadataJson) as { roleCode?: unknown };
    return typeof parsed.roleCode === 'string' ? parsed.roleCode : null;
  } catch {
    return null;
  }
}

function describeAudit(entry: AdminRoleChangeAuditEntry): string {
  const role = roleFromMetadata(entry) ?? 'role';
  return entry.action === 'admin.role.revoke' ? `Revoked ${role}` : `Granted ${role}`;
}

function formatDateTime(value: string): string {
  return new Date(value).toLocaleString(undefined, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

/**
 * Administrator-only role management.
 *
 * The page hides itself from other roles, but that is convenience, not enforcement: every request
 * goes to endpoints that require the Administrator policy and derive the actor from the token. The
 * server also refuses self-escalation and removing the last Administrator, and those refusals are
 * shown here instead of being swallowed.
 */
export function AdminPage() {
  useDocumentTitle('Administration');

  const { session } = useSession();
  const allowed = isAdministrator(session?.user.roles);

  const [draftEmail, setDraftEmail] = useState('');
  const [emailFilter, setEmailFilter] = useState('');
  const [busyKey, setBusyKey] = useState<string | null>(null);
  const [message, setMessage] = useState<{ tone: 'good' | 'error'; text: string } | null>(null);

  const users = useApiResource(
    (signal) => getAdminUsers({ email: emailFilter || undefined, take: 50 }, signal),
    { enabled: allowed, key: emailFilter },
  );
  const audit = useApiResource((signal) => getRoleChangeAudit(signal), { enabled: allowed });

  const search = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setMessage(null);
    setEmailFilter(draftEmail.trim());
  };

  const mutate = async (user: AdminUserView, role: string, grant: boolean) => {
    const key = `${user.userId}:${role}`;
    setBusyKey(key);
    setMessage(null);

    try {
      if (grant) {
        await grantUserRole(user.userId, role);
      } else {
        await revokeUserRole(user.userId, role);
      }

      setMessage({
        tone: 'good',
        text: `${grant ? 'Granted' : 'Revoked'} ${role} for ${user.email}.`,
      });

      await users.reload();
      await audit.reload();
    } catch (caught) {
      setMessage({
        tone: 'error',
        text: isApiError(caught)
          ? caught.userMessage
          : `The ${grant ? 'grant' : 'revoke'} could not be completed.`,
      });
    } finally {
      setBusyKey(null);
    }
  };

  const shell = (content: ReactNode) => (
    <>
      <PageHeader
        eyebrow="Administration"
        title="Roles and access"
        lede="Grant or revoke confirmed platform roles. Ownership is never implied by a role, and the last Administrator cannot be removed."
      />
      <Container>
        <div style={{ maxWidth: 980, margin: '0 auto 64px' }}>{content}</div>
      </Container>
    </>
  );

  if (!session) {
    return shell(
      <EmptyState
        icon="shield-check"
        title="Sign in to open the administrator console"
        description="Role management requires an Administrator account. The API rejects every other token with 403."
        action={<ButtonLink to="/sign-in" size="sm">Sign in</ButtonLink>}
      />,
    );
  }

  if (!allowed) {
    return shell(
      <Card>
        <CardHeader
          kicker="Not authorized"
          title="Administrator access required"
          description={`Your account has the roles: ${session.user.roles.join(', ') || 'none'}. This page is hidden from other roles, and the backend enforces the same rule.`}
        />
        <div className={styles.inlineForm}>
          <ButtonLink to="/account" size="sm" variant="secondary">
            My account
          </ButtonLink>
          <ButtonLink to="/home" size="sm" variant="ghost">
            Continue shopping
          </ButtonLink>
        </div>
      </Card>,
    );
  }

  return shell(
    <div className={styles.stack}>
      <Card>
        <CardHeader
          kicker="Find an account"
          title="Users"
          description="Search by the exact email address, or browse the newest accounts. Results are capped at 50 per request."
        />

        <form className={styles.inlineForm} role="search" onSubmit={search}>
          <label className={styles.field} style={{ flex: 1 }}>
            Email address
            <input
              type="search"
              value={draftEmail}
              onChange={(event) => setDraftEmail(event.target.value)}
              placeholder="person@example.com"
              autoComplete="off"
            />
          </label>
          <Button type="submit" variant="secondary">
            Search
          </Button>
          <Button
            type="button"
            variant="ghost"
            onClick={() => {
              setDraftEmail('');
              setEmailFilter('');
              setMessage(null);
            }}
          >
            Show newest
          </Button>
        </form>

        {message ? (
          <p
            role={message.tone === 'error' ? 'alert' : 'status'}
            className={message.tone === 'error' ? styles.errorText : styles.successBox}
            style={{ marginTop: 16 }}
          >
            {message.tone === 'good' ? <Icon name="check-circle" size={15} /> : null}
            <span>{message.text}</span>
          </p>
        ) : null}
      </Card>

      {users.isLoading ? <LoadingState label="Loading accounts…" /> : null}
      {users.error ? <ErrorState error={users.error} onRetry={() => void users.reload()} /> : null}

      {users.data && users.data.length === 0 ? (
        <EmptyState
          icon="users"
          title="No account matches"
          description="No user has that exact email address. Clear the filter to browse the newest accounts."
        />
      ) : null}

      {users.data && users.data.length > 0 ? (
        <Card>
          <CardHeader
            kicker={`${users.data.length} account${users.data.length === 1 ? '' : 's'}`}
            title={emailFilter ? 'Search result' : 'Newest accounts'}
            description="Every change is recorded in the role-change trail below."
          />

          <div className={styles.tableWrap}>
            <table className={styles.table}>
              <caption className={styles.hintText}>
                Role buttons are disabled while a change is in flight. Server refusals are shown above.
              </caption>
              <thead>
                <tr>
                  <th scope="col">Account</th>
                  <th scope="col">Status</th>
                  <th scope="col">Roles</th>
                  <th scope="col">Change role</th>
                </tr>
              </thead>
              <tbody>
                {users.data.map((user) => (
                  <tr key={user.userId}>
                    <td>
                      <strong>{user.displayName}</strong>
                      <div className={styles.hintText}>{user.email}</div>
                    </td>
                    <td>
                      <Badge tone={user.accountStatusCode === 'Active' ? 'success' : 'warning'}>
                        {user.accountStatusCode}
                      </Badge>
                    </td>
                    <td>
                      <div className={styles.inlineActions}>
                        {user.roles.length === 0 ? <span className={styles.hintText}>No roles</span> : null}
                        {user.roles.map((role) => (
                          <Badge key={role}>{role}</Badge>
                        ))}
                      </div>
                    </td>
                    <td>
                      <div className={styles.inlineActions}>
                        {manageableRoles.map((role) => {
                          const held = user.roles.includes(role);
                          const key = `${user.userId}:${role}`;

                          return (
                            <Button
                              key={role}
                              size="sm"
                              variant={held ? 'secondary' : 'ghost'}
                              disabled={busyKey !== null}
                              aria-busy={busyKey === key}
                              onClick={() => void mutate(user, role, !held)}
                            >
                              {held ? `Revoke ${role}` : `Grant ${role}`}
                            </Button>
                          );
                        })}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      ) : null}

      <Card>
        <CardHeader
          kicker="Audit trail"
          title="Recent role changes"
          description="Newest first. Each row records the authenticated administrator as the actor, never a client-supplied identity."
        />

        {audit.isLoading ? <LoadingState label="Loading the audit trail…" /> : null}
        {audit.error ? <ErrorState error={audit.error} onRetry={() => void audit.reload()} /> : null}

        {audit.data && audit.data.length === 0 ? (
          <p className={styles.hintText}>No role changes have been recorded yet.</p>
        ) : null}

        {audit.data && audit.data.length > 0 ? (
          <ul className={styles.reasons}>
            {audit.data.map((entry) => (
              <li key={`${entry.eventAt}-${entry.targetId}-${entry.action}`}>
                <strong>{describeAudit(entry)}</strong>{' '}
                <span className={styles.hintText}>
                  {entry.targetId} · by {entry.actorUserId ?? 'unknown actor'} ·{' '}
                  {formatDateTime(entry.eventAt)} · {entry.outcome}
                </span>
              </li>
            ))}
          </ul>
        ) : null}
      </Card>
    </div>,
  );
}
