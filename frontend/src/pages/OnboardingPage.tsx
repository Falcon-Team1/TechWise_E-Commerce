import { useState } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { Button } from '../components/ui/Button';
import { Icon, type IconName } from '../components/ui/Icon';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { getUserPreferences, updateUserPreferences } from '../lib/api/techwise';
import styles from '../features/shop/shop.module.css';

const STORAGE_KEY = 'techwise.onboarding.v1';

interface Stage {
  icon: IconName;
  kicker: string;
  title: string;
  text: string;
  points: string[];
}

const stages: Stage[] = [
  {
    icon: 'search',
    kicker: 'Discover',
    title: 'Find products the way you think',
    text: 'Describe the job in a sentence. TechWise turns it into structured requirements and matches recorded product facts, not marketing copy.',
    points: ['Natural-language search', 'Category-aware filters', 'Match reasons you can read'],
  },
  {
    icon: 'columns',
    kicker: 'Compare',
    title: 'Compare what actually matters',
    text: 'Line up to four products. Differences are highlighted, similarities stay quiet, and a fact that is missing stays missing.',
    points: ['Side-by-side facts', 'Explicit gaps', 'No invented specifications'],
  },
  {
    icon: 'sparkles',
    kicker: 'Choose',
    title: 'Get guidance for your priorities',
    text: 'Answer a few short questions and the decision engine weighs them. You see the score, the trade-offs and a clear alternative.',
    points: ['Your priorities', 'Explainable scores', 'A recommendation you can question'],
  },
  {
    icon: 'box',
    kicker: 'Own & resell',
    title: 'Buy, own, upgrade and pass it on',
    text: 'Your product keeps its history: ownership, reviews and the evidence needed to resell it through the second-life market.',
    points: ['Ownership records', 'Verified reviews', 'Second-life marketplace'],
  },
];

export function OnboardingPage() {
  useDocumentTitle('Welcome to TechWise');
  const navigate = useNavigate();
  const { session } = useSession();
  const [index, setIndex] = useState(0);
  const preferences = useApiResource((signal) => getUserPreferences(signal), {
    enabled: Boolean(session),
    key: session?.user.userId ?? '',
  });

  if (
    typeof window !== 'undefined' &&
    (window.localStorage.getItem(STORAGE_KEY) === 'done' || preferences.data?.onboardingCompleted === true)
  ) {
    return <Navigate to="/home" replace />;
  }

  const finish = (destination: string) => {
    window.localStorage.setItem(STORAGE_KEY, 'done');

    // A signed-in shopper's completion is stored with the account, so it follows them to another
    // device. The local flag stays as the anonymous fallback.
    if (session) {
      void updateUserPreferences({ onboardingCompleted: true }).catch(() => undefined);
    }

    navigate(destination, { replace: true });
  };

  const stage = stages[index];
  const isLast = index === stages.length - 1;

  return (
    <main className={styles.onboardingPage}>
      <div className={styles.onboardingShell}>
        <header className={styles.onboardingTop}>
          <span className={styles.onboardingBrand}>
            <span aria-hidden="true">T</span> TechWise
          </span>
          <button type="button" className={styles.linkButton} onClick={() => finish('/home')}>
            Skip
          </button>
        </header>

        <div
          className={styles.onboardingArtLarge}
          aria-hidden="true"
          key={stage.title}
        >
          <Icon name={stage.icon} size={38} />
        </div>

        <span className={styles.onboardingKicker}>
          {stage.kicker} · Step {index + 1} of {stages.length}
        </span>
        <h1 className={styles.onboardingPageTitle}>{stage.title}</h1>
        <p className={styles.onboardingPageText}>{stage.text}</p>

        <ul className={styles.onboardingPagePoints}>
          {stage.points.map((point) => (
            <li key={point}>
              <Icon name="check-circle" size={16} /> {point}
            </li>
          ))}
        </ul>

        <div className={styles.onboardingDots} aria-label={`Step ${index + 1} of ${stages.length}`}>
          {stages.map((item, dotIndex) => (
            <span
              key={item.title}
              className={dotIndex === index ? styles.dotActive : styles.dot}
              aria-hidden="true"
            />
          ))}
        </div>

        <div className={styles.onboardingActions}>
          <Button
            variant="ghost"
            onClick={() => setIndex((current) => Math.max(0, current - 1))}
            disabled={index === 0}
            iconLeft={<Icon name="arrow-left" size={15} />}
          >
            Back
          </Button>

          {isLast ? (
            <Button onClick={() => finish('/home')} iconRight={<Icon name="arrow-right" size={15} />}>
              Start shopping
            </Button>
          ) : (
            <Button
              onClick={() => setIndex((current) => Math.min(stages.length - 1, current + 1))}
              iconRight={<Icon name="arrow-right" size={15} />}
            >
              Next
            </Button>
          )}
        </div>

        <p className={styles.onboardingFoot}>
          Already have an account?{' '}
          <Link to="/sign-in" className="text-link">Sign in</Link>
        </p>
      </div>
    </main>
  );
}
