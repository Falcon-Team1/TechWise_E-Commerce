import type { ReactNode } from 'react';
import { cx } from '../../lib/cx';
import styles from './ui.module.css';

export type BadgeTone = 'neutral' | 'success' | 'warning' | 'danger' | 'info' | 'dark';
export type BadgeVariant = 'pill' | 'tag' | 'status';

export interface BadgeProps {
  tone?: BadgeTone;
  variant?: BadgeVariant;
  size?: 'md' | 'lg';
  dot?: boolean;
  icon?: ReactNode;
  outline?: boolean;
  className?: string;
  /** Raw vocabulary code when the visible label is humanised. */
  title?: string;
  children: ReactNode;
}

const toneClass: Record<BadgeTone, string | undefined> = {
  neutral: styles.neutral,
  success: styles.success,
  warning: styles.warning,
  danger: styles.dangerTone,
  info: styles.info,
  dark: styles.dark,
};

export function Badge({
  tone = 'neutral',
  variant = 'pill',
  size = 'md',
  dot = false,
  icon,
  outline = false,
  className,
  title,
  children,
}: BadgeProps) {
  return (
    <span
      className={cx(
        styles.badge,
        styles[variant],
        toneClass[tone],
        size === 'lg' && styles.badgeLg,
        outline && styles.outline,
        className,
      )}
      title={title}
    >
      {dot ? <span className={styles.badgeDot} aria-hidden="true" /> : null}
      {icon ? <span className={styles.badgeIcon}>{icon}</span> : null}
      {children}
    </span>
  );
}
