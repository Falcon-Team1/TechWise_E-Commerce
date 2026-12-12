import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Button, Container } from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/shop/shop.module.css';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { register, signIn, signOutSession } from '../lib/api/techwise';

type Mode = 'signin' | 'register';

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export function SignInPage() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const { session, signIn: saveSession, signOut } = useSession();

  const mode: Mode = params.get('mode') === 'register' ? 'register' : 'signin';
  useDocumentTitle(mode === 'register' ? 'Create your account' : 'Sign in');

  const [email, setEmail] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [acceptedTerms, setAcceptedTerms] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const endSession = () => {
    // Revoke server-side first, then clear locally. A delivery/network failure never blocks sign-out.
    void signOutSession(session?.refreshToken ?? null).catch(() => undefined);
    signOut();
    navigate('/home');
  };

  const switchMode = (next: Mode) => {
    setError(null);
    setSuccess(null);
    setParams(next === 'register' ? { mode: 'register' } : {}, { replace: true });
  };

  const validate = (): string | null => {
    if (!emailPattern.test(email.trim())) {
      return 'Enter a valid email address.';
    }

    if (password.length < 8) {
      return 'Your password must be at least 8 characters long.';
    }

    if (mode === 'register') {
      if (displayName.trim().length < 2) {
        return 'Tell us the name you want buyers and reviewers to see.';
      }

      if (password !== confirmPassword) {
        return 'The two passwords do not match.';
      }

      if (!acceptedTerms) {
        return 'Please accept the terms to create an account.';
      }
    }

    return null;
  };

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError(null);
    setSuccess(null);

    const validationError = validate();

    if (validationError) {
      setError(validationError);
      return;
    }

    setBusy(true);

    try {
      const token = mode === 'register'
        ? await register(email.trim(), displayName.trim(), password)
        : await signIn(email.trim(), password);

      saveSession({
        accessToken: token.accessToken,
        expiresAtUtc: token.expiresAtUtc,
        refreshToken: token.refreshToken,
        refreshTokenExpiresAtUtc: token.refreshTokenExpiresAtUtc,
        user: token.user,
      });

      setSuccess(mode === 'register' ? 'Account created.' : 'Signed in.');
      window.setTimeout(() => navigate('/home', { replace: true }), 450);
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Authentication failed. Please try again.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Container>
      <div className={styles.authPage}>
        <aside className={styles.authAside}>
          <span className={styles.authBrand}>TechWise</span>

          <div>
            <h1 className={styles.authAsideTitle}>
              {mode === 'register' ? 'Start shopping with the facts.' : 'Welcome back.'}
            </h1>
            <p className={styles.authAsideText}>
              {mode === 'register'
                ? 'One account carries your comparisons, your products, and your second-life history.'
                : 'Pick up where you left off: your shortlist, your products and your reviews.'}
            </p>
          </div>

          <ul className={styles.authAsideList}>
            <li><Icon name="check-circle" size={15} /> Compare products on recorded facts</li>
            <li><Icon name="check-circle" size={15} /> Get a recommendation that explains itself</li>
            <li><Icon name="check-circle" size={15} /> Keep ownership and resale evidence in one place</li>
          </ul>

          <p className={styles.hintText} style={{ color: 'var(--on-dark-muted)' }}>
            Your password is hashed on the server. The browser never decides what you are allowed to do.
          </p>
        </aside>

        <div className={styles.authPanel}>
          <div className={styles.authTabs} role="tablist" aria-label="Authentication mode">
            <button
              type="button"
              role="tab"
              aria-selected={mode === 'signin'}
              className={`${styles.authTab} ${mode === 'signin' ? styles.authTabActive : ''}`}
              onClick={() => switchMode('signin')}
            >
              Sign in
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={mode === 'register'}
              className={`${styles.authTab} ${mode === 'register' ? styles.authTabActive : ''}`}
              onClick={() => switchMode('register')}
            >
              Create account
            </button>
          </div>

          <h2 className={styles.authHeading}>
            {mode === 'register' ? 'Create your account' : 'Welcome back'}
          </h2>
          <p className={styles.authSub}>
            {mode === 'register'
              ? 'New accounts start as customers. Seller, Reviewer and Administrator access is granted by an administrator.'
              : 'Use the account you registered with.'}
          </p>

          {session ? (
            <div className={styles.successBox} style={{ marginBottom: 16 }}>
              <Icon name="user" size={15} />
              Signed in as {session.user.displayName} ({session.user.email})
              <button type="button" className={styles.linkButton} onClick={endSession}>
                Sign out
              </button>
            </div>
          ) : null}

          <form className={styles.authForm} onSubmit={(event) => void submit(event)} noValidate>
            <label className={styles.field}>
              Email
              <input
                type="email"
                autoComplete="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                aria-invalid={error ? true : undefined}
                placeholder="you@example.com"
                required
              />
            </label>

            {mode === 'register' ? (
              <label className={styles.field}>
                Name
                <input
                  value={displayName}
                  onChange={(event) => setDisplayName(event.target.value)}
                  autoComplete="name"
                  placeholder="How your name appears"
                  required
                />
              </label>
            ) : null}

            <label className={styles.field}>
              Password
              <span className={styles.passwordWrap}>
                <input
                  type={showPassword ? 'text' : 'password'}
                  autoComplete={mode === 'register' ? 'new-password' : 'current-password'}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  aria-invalid={error ? true : undefined}
                  required
                />
                <button
                  type="button"
                  className={styles.eyeBtn}
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  title={showPassword ? 'Hide password' : 'Show password'}
                  onClick={() => setShowPassword((current) => !current)}
                >
                  <Icon name="eye" size={16} />
                </button>
              </span>
              <span className={styles.hintText}>
                {mode === 'register' ? 'At least 8 characters.' : 'Your password is never stored in the browser.'}
              </span>
            </label>

            {mode === 'register' ? (
              <>
                <label className={styles.field}>
                  Confirm password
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

                <label className={styles.checkRow}>
                  <input
                    type="checkbox"
                    checked={acceptedTerms}
                    onChange={(event) => setAcceptedTerms(event.target.checked)}
                  />
                  <span className={styles.termsRow}>
                    I accept the TechWise terms of use and the privacy notice for account and
                    ownership data.
                  </span>
                </label>
              </>
            ) : null}

            {error ? <p className={styles.errorText} role="alert">{error}</p> : null}
            {success ? (
              <div className={styles.successBox} role="status">
                <Icon name="check-circle" size={15} /> {success} Taking you to the shop…
              </div>
            ) : null}

            <Button type="submit" block size="lg" loading={busy}>
              {mode === 'register' ? 'Create account' : 'Sign in'}
            </Button>
          </form>

          <div className={styles.authFoot}>
            {mode === 'signin' ? (
              <>
                <Link className={styles.linkButton} to="/forgot-password">
                  Forgot password?
                </Link>
                <span>
                  New to TechWise?{' '}
                  <button type="button" className={styles.linkButton} onClick={() => switchMode('register')}>
                    Create an account
                  </button>
                </span>
              </>
            ) : (
              <span>
                Already have an account?{' '}
                <button type="button" className={styles.linkButton} onClick={() => switchMode('signin')}>
                  Sign in
                </button>
              </span>
            )}
          </div>

          {mode === 'signin' ? (
            <p className={styles.hintText} style={{ marginTop: 12 }}>
              Reset links are sent by the development mail sender in this build. No production email
              provider is configured.
            </p>
          ) : null}
        </div>
      </div>
    </Container>
  );
}
