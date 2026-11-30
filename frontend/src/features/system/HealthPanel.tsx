import { Badge, Button, ButtonLink, Card, CardHeader, ErrorState, LoadingState } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import { useApiResource } from '../../hooks/useApiResource';
import { formatDateTime, formatUptime } from '../../lib/format';
import { toneForStatus } from '../../lib/status';
import { getSystemHealth } from './healthApi';
import styles from './system.module.css';

export interface HealthPanelProps {
  compact?: boolean;
  showRaw?: boolean;
}

/**
 * Proves the frontend-to-backend path with a real HTTP request. There is no
 * fixture fallback: if the API is down, the error state is shown honestly.
 */
export function HealthPanel({ compact = false, showRaw = false }: HealthPanelProps) {
  const { data, error, isLoading, isRefreshing, reload } = useApiResource(getSystemHealth, {
    key: 'system-health',
  });

  return (
    <Card>
      <CardHeader
        kicker="Live API"
        title="Backend health"
        description="Real request to GET /api/v1/system/health through the configured API origin."
        action={
          <Button
            variant="secondary"
            size="sm"
            iconLeft={<Icon name="refresh" size={14} />}
            onClick={() => void reload()}
            disabled={isLoading || isRefreshing}
          >
            {isRefreshing ? 'Refreshing…' : 'Refresh'}
          </Button>
        }
      />

      {isLoading ? <LoadingState label="Contacting the TechWise API…" /> : null}

      {error ? (
        <ErrorState
          error={error}
          title="The backend health check failed"
          onRetry={() => void reload()}
          retryLabel="Retry health check"
        />
      ) : null}

      {data ? (
        <>
          <div className={styles.statusLine}>
            <Badge tone={toneForStatus(data.status)} dot>
              {data.status}
            </Badge>
            <span className="text-xs dim">
              {data.service} · v{data.version}
            </span>
          </div>

          <div className={styles.metaGrid}>
            <div className={styles.metaItem}>
              <div className={styles.metaLabel}>Environment</div>
              <div className={styles.metaValue}>{data.environment}</div>
            </div>
            <div className={styles.metaItem}>
              <div className={styles.metaLabel}>Uptime</div>
              <div className={styles.metaValue}>{formatUptime(data.uptimeSeconds)}</div>
            </div>
            <div className={styles.metaItem}>
              <div className={styles.metaLabel}>Checked at</div>
              <div className={styles.metaValue}>{formatDateTime(data.timestampUtc)}</div>
            </div>
            <div className={styles.metaItem}>
              <div className={styles.metaLabel}>Checks</div>
              <div className={styles.metaValue}>{data.checks.length} reported</div>
            </div>
          </div>

          <div className={styles.checks}>
            {data.checks.map((check) => (
              <div className={styles.checkRow} key={check.name}>
                <span className={styles.checkName}>
                  <Icon
                    name={check.status === 'ok' ? 'check-circle' : 'alert-circle'}
                    size={15}
                  />
                  {check.name}
                </span>
                <span className={styles.checkDetail}>
                  <Badge tone={toneForStatus(check.status)} variant="status" dot>
                    {check.status}
                  </Badge>
                  {check.detail ? ` · ${check.detail}` : null}
                </span>
              </div>
            ))}
          </div>

          {showRaw ? (
            <details className={styles.rawDetails}>
              <summary>Raw health response</summary>
              <pre className={styles.codeBlock}>{JSON.stringify(data, null, 2)}</pre>
            </details>
          ) : null}

          {!compact ? (
            <div className={styles.footRow}>
              <span className="text-xs dim">
                Correlation IDs are sent on every request and surfaced on failures.
              </span>
              <ButtonLink to="/diagnostics" variant="ghost" size="sm" iconRight={<Icon name="arrow-right" size={14} />}>
                Open diagnostics
              </ButtonLink>
            </div>
          ) : null}
        </>
      ) : null}
    </Card>
  );
}
