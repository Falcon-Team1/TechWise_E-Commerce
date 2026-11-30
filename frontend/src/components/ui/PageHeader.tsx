import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { cx } from '../../lib/cx';
import { Icon } from './Icon';
import { Container } from './Layout';
import styles from './ui.module.css';

export interface Breadcrumb {
  label: string;
  to?: string;
}

export interface PageHeaderProps {
  eyebrow?: ReactNode;
  title: ReactNode;
  lede?: ReactNode;
  actions?: ReactNode;
  breadcrumbs?: Breadcrumb[];
  className?: string;
}

export function PageHeader({
  eyebrow,
  title,
  lede,
  actions,
  breadcrumbs,
  className,
}: PageHeaderProps) {
  return (
    <header className={cx(styles.pageHeader, className)}>
      <Container>
        {breadcrumbs && breadcrumbs.length > 0 ? (
          <nav aria-label="Breadcrumb" className={styles.breadcrumbs}>
            {breadcrumbs.map((crumb, index) => (
              <span key={`${crumb.label}-${index}`} className="inline inline--1">
                {index > 0 ? (
                  <span className={styles.breadcrumbSep} aria-hidden="true">
                    /
                  </span>
                ) : null}
                {crumb.to ? (
                  <Link to={crumb.to} className={styles.breadcrumbLink}>
                    {crumb.label}
                  </Link>
                ) : (
                  <span className={styles.breadcrumbCurrent} aria-current="page">
                    {crumb.label}
                  </span>
                )}
              </span>
            ))}
          </nav>
        ) : null}

        <div className={styles.pageHeaderTop}>
          <div>
            {eyebrow ? <div className="eyebrow">{eyebrow}</div> : null}
            <h1 className={cx(styles.pageHeaderTitle, eyebrow ? 'mt-2' : undefined)}>{title}</h1>
            {lede ? <p className={styles.pageHeaderLede}>{lede}</p> : null}
          </div>
          {actions ? <div className={styles.pageHeaderActions}>{actions}</div> : null}
        </div>
      </Container>
    </header>
  );
}

export interface BackLinkProps {
  to: string;
  children: ReactNode;
}

export function BackLink({ to, children }: BackLinkProps) {
  return (
    <Link to={to} className="text-link">
      <Icon name="arrow-left" size={15} />
      {children}
    </Link>
  );
}
