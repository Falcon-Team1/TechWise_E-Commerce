import { env } from '../../config/env';
import styles from './layout.module.css';

export function EnvBanner() {
  if (!env.showEnvBanner) {
    return null;
  }

  return (
    <div className={styles.envBanner}>
      <div className={styles.envBannerInner}>
        <span className={styles.envBannerText}>
          <span className={styles.envDot} aria-hidden="true" />
          Demo environment · demonstration catalogue · simulated payment
        </span>
        <span className={styles.envBannerMeta}>
          Prices and availability come from the TechWise catalogue.
        </span>
      </div>
    </div>
  );
}
