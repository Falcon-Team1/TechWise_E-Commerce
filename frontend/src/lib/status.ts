import type { BadgeTone } from '../components/ui/Badge';

/** Maps backend health/status strings to a semantic badge tone. */
export function toneForStatus(status: string): BadgeTone {
  switch (status.toLowerCase()) {
    case 'ok':
    case 'healthy':
    case 'ready':
    case 'success':
    case 'verified':
      return 'success';
    case 'degraded':
    case 'warning':
    case 'not_configured':
    case 'pending':
      return 'warning';
    case 'error':
    case 'failed':
    case 'unhealthy':
    case 'not_ready':
      return 'danger';
    case 'info':
      return 'info';
    default:
      return 'neutral';
  }
}
