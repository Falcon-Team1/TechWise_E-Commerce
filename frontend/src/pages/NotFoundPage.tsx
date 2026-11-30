import { Link, useLocation } from 'react-router-dom';
import { ButtonLink, Card, CardHeader, Container, PageSection } from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import styles from './pages.module.css';

const recoveryLinks = [
  { to: '/home', label: 'Home', icon: 'home' as const },
  { to: '/hardware', label: 'Hardware', icon: 'cpu' as const },
  { to: '/compare', label: 'Compare', icon: 'columns' as const },
  { to: '/own', label: 'My products', icon: 'box' as const },
  { to: '/market', label: 'Market', icon: 'store' as const },
  { to: '/search', label: 'Search', icon: 'search' as const },
];

export function NotFoundPage() {
  useDocumentTitle('Page not found');
  const { pathname } = useLocation();

  return (
    <>
      <Container>
        <div className={styles.notFound}>
          <div className={styles.notFoundCode} aria-hidden="true">
            404
          </div>
          <h1 className={styles.notFoundTitle}>This page does not exist</h1>
          <p className={styles.notFoundText}>
            {pathname === '/404' ? (
              <>The page you asked for isn&apos;t here. Use a link below to continue shopping.</>
            ) : (
              <>
                We couldn&apos;t find <span className="mono">{pathname}</span>. The address may be
                mistyped, or the page may have moved.
              </>
            )}
          </p>
          <div className={styles.notFoundActions}>
            <ButtonLink to="/home" iconLeft={<Icon name="home" size={16} />}>
              Go home
            </ButtonLink>
            <ButtonLink to="/search" variant="secondary" iconLeft={<Icon name="search" size={16} />}>
              Search instead
            </ButtonLink>
            <ButtonLink to="/docs" variant="ghost" iconLeft={<Icon name="book" size={16} />}>
              Documentation
            </ButtonLink>
          </div>

          <div className={styles.notFoundLinks}>
            <Card variant="soft">
              <CardHeader
                kicker="Recovery"
                title="Popular destinations"
                description="Every link below resolves inside the registered route map."
              />
              <div className="grid grid--2">
                {recoveryLinks.map((link) => (
                  <Link key={link.to} to={link.to} className={styles.relatedLink}>
                    <span className="inline inline--2">
                      <Icon name={link.icon} size={15} />
                      {link.label}
                    </span>
                    <Icon name="chevron-right" size={14} />
                  </Link>
                ))}
              </div>
            </Card>
          </div>
        </div>
      </Container>

      <PageSection tight>
        <Container size="reading">
          <p className="text-xs dim text-center">
            Unknown routes render this page through a catch-all route. The explicit{' '}
            <span className="route-chip">/404</span> path is also registered for testing.
          </p>
        </Container>
      </PageSection>
    </>
  );
}
