import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Button, Card, CardHeader, Container, ErrorState, LoadingState, PageHeader } from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/shop/shop.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { isApiError } from '../lib/api/errors';
import { completePasswordReset, validatePasswordReset } from '../lib/api/techwise';
import { clearSession } from '../lib/auth/session';

/**
 * Set-password page for a recovery link.
 *
 * The token is validated before the form is shown, so an expired or already-used link is reported
 * honestly instead of accepting a password that cannot be saved. A successful reset revokes every
 * refresh session on the server, so the local session is cleared too.
 */
export function ResetPasswordPage() {
  useDocumentTitle('Choose a new password');

  const [params] = useSearchParams();
  const token = params.get('token') ?? '';
  const validation = useApiResource(
    () => validatePasswordReset(token),
    { enabled: token.length > 0, key: token },
  );

  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [done, setDone] = useState(false);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError(null);
    setFieldErrors({});

    if (password.length < 8) {
      setError('Your new password must be at least 8 characters long.');
      return;
    }

    if (!/[A-Za-z]/.test(password) || !/[0-9]/.test(password)) {
      setError('Your new password must contain at least one letter and one digit.');
      return;
    }

    if (password !== confirmPassword) {
      setError('The two passwords do not match.');
      return;
    }

    setBusy(true);

    try {
      await completePasswordReset(token, password);
      clearSession();
      setDone(true);
    } catch (caught) {
      if (isApiError(caught) && caught.fieldErrors) {
        setFieldErrors(caught.fieldErrors);
      }

      setError(
        isApiError(caught)
          ? caught.userMessage
          : 'The password could not be changed. Request a new link.',
      );
    } finally {
      setBusy(false);
    }
  };

  const shell = (content: ReactNode) => (
    <>
      <PageHeader
        eyebrow="Account"
        title="Choose a new password"
        lede="This link works once and expires 30 minutes after it was requested. Choosing a new password signs out every existing session for the account."
      />
      <Container>
        <div style={{ maxWidth: 560, margin: '0 auto 64px' }}>{content}</div>
      </Container>
    </>
  );

  if (token.length === 0) {
    return shell(
      <Card>
        <CardHeader
          kicker="Password reset"
          title="This link is incomplete"
          description="The reset link does not contain a token. Open the newest link from your reset email, or request a new one."
        />
        <div className={styles.inlineForm}>
          <Link className="text-link" to="/forgot-password">
            Request a new link
          </Link>
          <Link className="text-link" to="/sign-in">
            Back to sign in
          </Link>
        </div>
      </Card>,
    );
  }

  if (validation.isLoading) {
    return shell(<LoadingState label="Checking this reset link…" />);
  }

  if (validation.error) {
    return shell(<ErrorState error={validation.error} onRetry={() => void validation.reload()} />);
  }

  if (validation.data?.isValid === false) {
    return shell(
      <Card>
        <CardHeader
          kicker="Password reset"
          title="This link has expired or was already used"
          description="Reset links are single-use. Request a new one and use the newest message; older links stop working as soon as a new one is sent."
        />
        <div className={styles.inlineForm}>
          <Link className="text-link" to="/forgot-password">
            Request a new link
          </Link>
          <Link className="text-link" to="/sign-in">
            Back to sign in
          </Link>
        </div>
      </Card>,
    );
  }

  if (done) {
    return shell(
      <Card>
        <CardHeader
          kicker="Password reset"
          title="Password changed"
          description="Every signed-in session for this account was revoked. Sign in with your new password to continue."
        />
        <div className={styles.successBox} role="status">
          <Icon name="check-circle" size={15} />
          <span>The new password is active. The reset link cannot be used again.</span>
        </div>
        <div className={styles.inlineForm} style={{ marginTop: 16 }}>
          <Link className="text-link" to="/sign-in">
            Continue to sign in
          </Link>
        </div>
      </Card>,
    );
  }

  return shell(
    <Card>
      <CardHeader
        kicker="Password reset"
        title="Set a new password"
        description="Use at least 8 characters, including one letter and one digit. The link is consumed when the password is saved."
      />

      <form className={styles.authForm} onSubmit={(event) => void submit(event)} noValidate>
        <label className={styles.field}>
          New password
          <span className={styles.passwordWrap}>
            <input
              type={showPassword ? 'text' : 'password'}
              autoComplete="new-password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              required
            />
            <button
              type="button"
              className={styles.eyeBtn}
              aria-label={showPassword ? 'Hide password' : 'Show password'}
              onClick={() => setShowPassword((current) => !current)}
            >
              <Icon name="eye" size={16} />
            </button>
          </span>
        </label>

        <label className={styles.field}>
          Confirm new password
          <input
            type={showPassword ? 'text' : 'password'}
            autoComplete="new-password"
            value={confirmPassword}
            onChange={(event) => setConfirmPassword(event.target.value)}
            aria-invalid={confirmPassword.length > 0 && confirmPassword !== password ? true : undefined}
            required
          />
          {confirmPassword.length > 0 && confirmPassword !== password ? (
            <span className={styles.errorText}>The passwords do not match yet.</span>
          ) : null}
        </label>

        {error ? (
          <p className={styles.errorText} role="alert">
            {error}
          </p>
        ) : null}

        {Object.keys(fieldErrors).length > 0 ? (
          <ul className={styles.optionReasons} role="alert">
            {Object.entries(fieldErrors).flatMap(([field, messages]) =>
              messages.map((message) => <li key={`${field}-${message}`}>{message}</li>),
            )}
          </ul>
        ) : null}

        <Button type="submit" block size="lg" loading={busy}>
          Save new password
        </Button>

        <p className={styles.hintText}>
          Link expired? <Link className="text-link" to="/forgot-password">Request a new one</Link>
        </p>
      </form>
    </Card>,
  );
}
