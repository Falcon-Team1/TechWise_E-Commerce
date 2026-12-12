import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Button, Card, CardHeader, Container, PageHeader } from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/shop/shop.module.css';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { requestPasswordReset } from '../lib/api/techwise';

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * Password-recovery request page.
 *
 * The page never claims an account exists. The backend answers the same way for a known, unknown,
 * or malformed address, so the UI shows one neutral confirmation after any accepted request.
 */
export function ForgotPasswordPage() {
  useDocumentTitle('Reset your password');

  const [email, setEmail] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [sent, setSent] = useState(false);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError(null);

    if (!emailPattern.test(email.trim())) {
      setError('Enter a valid email address.');
      return;
    }

    setBusy(true);

    try {
      await requestPasswordReset(email.trim());
      setSent(true);
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'The request could not be sent. Try again.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Account"
        title="Forgot your password?"
        lede="Enter the address you registered with. If it belongs to an account, we will send a single-use reset link that expires in 30 minutes."
      />

      <Container>
        <div style={{ maxWidth: 560, margin: '0 auto 64px' }}>
          <Card>
            <CardHeader
              kicker="Password recovery"
              title={sent ? 'Check your email' : 'Request a reset link'}
              description={
                sent
                  ? 'If an account exists for that address, a reset link has been sent. The same message is shown for every address, so this page never reveals whether an account exists.'
                  : 'No account is created or changed by this request.'
              }
            />

            {sent ? (
              <div className={styles.stack}>
                <div className={styles.successBox} role="status">
                  <Icon name="check-circle" size={15} />
                  <span>
                    Request accepted. In this build the message is written by the development mail
                    sender, not a production email provider.
                  </span>
                </div>

                <p className={styles.hintText}>
                  Did not arrive? Requesting again invalidates the previous link and sends a new one.
                </p>

                <div className={styles.inlineForm}>
                  <Button variant="secondary" onClick={() => setSent(false)}>
                    Send another link
                  </Button>
                  <Link className="text-link" to="/sign-in">
                    Back to sign in
                  </Link>
                </div>
              </div>
            ) : (
              <form className={styles.authForm} onSubmit={(event) => void submit(event)} noValidate>
                <label className={styles.field}>
                  Email
                  <input
                    type="email"
                    autoComplete="email"
                    value={email}
                    onChange={(event) => setEmail(event.target.value)}
                    placeholder="you@example.com"
                    required
                  />
                </label>

                {error ? (
                  <p className={styles.errorText} role="alert">
                    {error}
                  </p>
                ) : null}

                <Button type="submit" block size="lg" loading={busy}>
                  Send reset link
                </Button>

                <p className={styles.hintText}>
                  Remembered it? <Link className="text-link" to="/sign-in">Sign in</Link>
                </p>
              </form>
            )}
          </Card>
        </div>
      </Container>
    </>
  );
}
