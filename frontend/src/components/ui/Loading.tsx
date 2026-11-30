import type { CSSProperties, ReactNode } from 'react';
import { cx } from '../../lib/cx';
import type { ApiError } from '../../lib/api/errors';
import { Button } from './Button';
import { Icon, type IconName } from './Icon';
import styles from './ui.module.css';

export interface SpinnerProps {
  size?: 'sm' | 'md' | 'lg';
  label?: string;
  className?: string;
}

export function Spinner({ size = 'md', label, className }: SpinnerProps) {
  return (
    <span
      className={cx(
        styles.spinner,
        size === 'sm' && styles.spinnerSm,
        size === 'lg' && styles.spinnerLg,
        className,
      )}
      role={label ? 'status' : undefined}
      aria-label={label}
      aria-hidden={label ? undefined : true}
    />
  );
}

export interface SkeletonProps {
  width?: string | number;
  height?: string | number;
  className?: string;
  style?: CSSProperties;
}

export function Skeleton({ width = '100%', height = 16, className, style }: SkeletonProps) {
  return (
    <span
      className={cx(styles.skeleton, className)}
      style={{ width, height, ...style }}
      aria-hidden="true"
    />
  );
}

export interface LoadingStateProps {
  label?: string;
  description?: ReactNode;
  className?: string;
}

export function LoadingState({
  label = 'Loading…',
  description,
  className,
}: LoadingStateProps) {
  return (
    <div className={cx(styles.loadingState, className)} role="status" aria-live="polite">
      <Spinner size="sm" />
      <div>
        <div className={styles.loadingLabel}>{label}</div>
        {description ? <div className="text-xs dim">{description}</div> : null}
      </div>
    </div>
  );
}

export interface EmptyStateProps {
  icon?: IconName;
  title: string;
  description?: ReactNode;
  action?: ReactNode;
  className?: string;
}

export function EmptyState({
  icon = 'search',
  title,
  description,
  action,
  className,
}: EmptyStateProps) {
  return (
    <div className={cx(styles.emptyState, className)}>
      <div className={styles.emptyIcon}>
        <Icon name={icon} size={22} />
      </div>
      <h3 className={styles.emptyTitle}>{title}</h3>
      {description ? <p className={styles.emptyDescription}>{description}</p> : null}
      {action ? <div className={styles.emptyAction}>{action}</div> : null}
    </div>
  );
}

export interface ErrorStateProps {
  error?: ApiError | null;
  title?: string;
  description?: ReactNode;
  onRetry?: () => void;
  retryLabel?: string;
  className?: string;
}

export function ErrorState({
  error,
  title = 'Something went wrong',
  description,
  onRetry,
  retryLabel = 'Try again',
  className,
}: ErrorStateProps) {
  const message = description ?? error?.userMessage ?? 'The request could not be completed.';

  return (
    <div className={cx(styles.errorState, className)} role="alert">
      <div className={styles.errorHead}>
        <div className={styles.errorIcon}>
          <Icon name={error?.kind === 'network' ? 'wifi-off' : 'alert-triangle'} size={19} />
        </div>
        <div>
          <div className={styles.errorTitle}>{title}</div>
          <p className={styles.errorDescription}>{message}</p>
        </div>
      </div>

      {error ? (
        <details className={styles.errorDetails}>
          <summary>Technical details</summary>
          <dl className={styles.errorMeta}>
            <dt>Kind</dt>
            <dd>{error.kind}</dd>
            {error.status !== undefined ? (
              <>
                <dt>Status</dt>
                <dd>{error.status}</dd>
              </>
            ) : null}
            {error.code ? (
              <>
                <dt>Code</dt>
                <dd>{error.code}</dd>
              </>
            ) : null}
            {error.requestId ? (
              <>
                <dt>Request ID</dt>
                <dd>{error.requestId}</dd>
              </>
            ) : null}
            {error.traceId ? (
              <>
                <dt>Trace ID</dt>
                <dd>{error.traceId}</dd>
              </>
            ) : null}
          </dl>
        </details>
      ) : null}

      {onRetry ? (
        <div className={styles.errorActions}>
          <Button variant="secondary" size="sm" iconLeft={<Icon name="refresh" size={15} />} onClick={onRetry}>
            {retryLabel}
          </Button>
        </div>
      ) : null}
    </div>
  );
}
