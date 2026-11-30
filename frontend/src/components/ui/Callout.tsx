import type { ReactNode } from 'react';
import { cx } from '../../lib/cx';
import { Icon, type IconName } from './Icon';
import styles from './ui.module.css';

export type CalloutTone = 'neutral' | 'success' | 'warning' | 'danger' | 'info';

const toneClass: Record<CalloutTone, string | undefined> = {
  neutral: undefined,
  success: styles.calloutSuccess,
  warning: styles.calloutWarning,
  danger: styles.calloutDanger,
  info: styles.calloutInfo,
};

const defaultIcon: Record<CalloutTone, IconName> = {
  neutral: 'info',
  success: 'check-circle',
  warning: 'alert-triangle',
  danger: 'alert-circle',
  info: 'info',
};

export interface CalloutProps {
  tone?: CalloutTone;
  title?: ReactNode;
  icon?: IconName | null;
  children: ReactNode;
  className?: string;
}

export function Callout({
  tone = 'neutral',
  title,
  icon,
  children,
  className,
}: CalloutProps) {
  const resolvedIcon = icon === null ? null : (icon ?? defaultIcon[tone]);

  return (
    <div
      className={cx(styles.callout, toneClass[tone], className)}
      role={tone === 'danger' ? 'alert' : undefined}
    >
      {resolvedIcon ? (
        <span className={styles.calloutIcon}>
          <Icon name={resolvedIcon} size={17} />
        </span>
      ) : null}
      <div className={styles.calloutBody}>
        {title ? <div className={styles.calloutTitle}>{title}</div> : null}
        {children}
      </div>
    </div>
  );
}
