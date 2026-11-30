import type { ReactNode } from 'react';
import { cx } from '../../lib/cx';
import styles from './ui.module.css';

export interface SectionHeaderProps {
  kicker?: ReactNode;
  title: ReactNode;
  description?: ReactNode;
  action?: ReactNode;
  headingLevel?: 2 | 3;
  className?: string;
}

export function SectionHeader({
  kicker,
  title,
  description,
  action,
  headingLevel = 2,
  className,
}: SectionHeaderProps) {
  const Heading = headingLevel === 3 ? 'h3' : 'h2';

  return (
    <div className={cx(styles.sectionHeader, className)}>
      <div className={styles.sectionHeaderText}>
        {kicker ? <div className={styles.sectionHeaderKicker}>{kicker}</div> : null}
        <Heading className={styles.sectionHeaderTitle}>{title}</Heading>
        {description ? <p className={styles.sectionHeaderDescription}>{description}</p> : null}
      </div>
      {action ? <div className={styles.sectionHeaderAction}>{action}</div> : null}
    </div>
  );
}
