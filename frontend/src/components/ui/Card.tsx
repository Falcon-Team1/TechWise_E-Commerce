import type { HTMLAttributes, ReactNode } from 'react';
import { cx } from '../../lib/cx';
import styles from './ui.module.css';

export type CardVariant = 'default' | 'flat' | 'soft' | 'xl' | 'dark';

export interface CardProps extends HTMLAttributes<HTMLDivElement> {
  variant?: CardVariant;
}

export function Card({ variant = 'default', className, children, ...rest }: CardProps) {
  return (
    <div
      className={cx(
        styles.card,
        variant === 'flat' && styles.cardFlat,
        variant === 'soft' && styles.cardSoft,
        variant === 'xl' && styles.cardXl,
        variant === 'dark' && styles.cardDark,
        className,
      )}
      {...rest}
    >
      {children}
    </div>
  );
}

export interface CardHeaderProps {
  kicker?: ReactNode;
  title: ReactNode;
  description?: ReactNode;
  action?: ReactNode;
  className?: string;
}

export function CardHeader({ kicker, title, description, action, className }: CardHeaderProps) {
  return (
    <div className={cx(styles.cardHeader, className)}>
      <div className={styles.cardHeaderText}>
        {kicker ? <div className={styles.cardKicker}>{kicker}</div> : null}
        <h3 className={styles.cardTitle}>{title}</h3>
        {description ? <p className={styles.cardDescription}>{description}</p> : null}
      </div>
      {action ? <div className={styles.cardAction}>{action}</div> : null}
    </div>
  );
}

export interface CardFooterProps {
  children: ReactNode;
  className?: string;
}

export function CardFooter({ children, className }: CardFooterProps) {
  return <div className={cx(styles.cardFooter, className)}>{children}</div>;
}
