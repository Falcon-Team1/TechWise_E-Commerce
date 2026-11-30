import { useLocation, useNavigate } from 'react-router-dom';
import { Button } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import { useCompare } from './compareStore';
import styles from './shop.module.css';

/** Floating comparison shortlist that survives navigation. */
export function CompareTray() {
  const { entries, remove, clear, limit } = useCompare();
  const { pathname } = useLocation();
  const navigate = useNavigate();

  // The tray is a shopping aid: it appears while browsing products and stays out of the way of
  // task pages such as checkout, selling, ownership, authentication and the comparison itself.
  const isShoppingSurface = pathname === '/'
    || pathname === '/home'
    || pathname.startsWith('/hardware')
    || pathname.startsWith('/search')
    || pathname.startsWith('/product/');

  if (entries.length === 0 || !isShoppingSurface) {
    return null;
  }

  return (
    <aside className={styles.tray} aria-label="Comparison shortlist">
      <div className={styles.trayInner}>
        <div className={styles.trayHead}>
          <span className={styles.trayCount}>{entries.length} of {limit} selected</span>
          <span className={styles.trayTotal}>{entries.length === 1 ? 'Add one more' : 'Ready to compare'}</span>
        </div>

        <ul className={styles.trayItems}>
          {entries.map((entry) => (
            <li key={entry.productId} className={styles.trayChip}>
              <span className={styles.trayChipBody}>
                <b>{entry.name}</b>
                <span>{entry.brand}</span>
              </span>
              <button
                type="button"
                className={styles.trayRemove}
                aria-label={`Remove ${entry.name} from the comparison`}
                onClick={() => remove(entry.productId)}
              >
                <Icon name="x" size={13} />
              </button>
            </li>
          ))}
        </ul>

        <div className={styles.trayActions}>
          <button type="button" className={styles.trayClear} onClick={clear}>
            Clear
          </button>
          <Button
            size="sm"
            disabled={entries.length < 2}
            onClick={() => navigate('/compare')}
            iconRight={<Icon name="arrow-right" size={14} />}
          >
            Compare products
          </Button>
        </div>
      </div>
    </aside>
  );
}
