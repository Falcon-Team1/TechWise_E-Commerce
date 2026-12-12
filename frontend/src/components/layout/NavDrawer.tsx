import { useEffect, useId, useRef } from 'react';
import { NavLink } from 'react-router-dom';
import { ButtonLink, IconButton } from '../ui/Button';
import { Icon, type IconName } from '../ui/Icon';
import { primaryNav } from '../../routes/navigation';
import { useSession } from '../../hooks/useSession';
import { canReview, isAdministrator } from '../../lib/auth/roles';
import { Brand } from './Brand';
import styles from './layout.module.css';

const FOCUSABLE_SELECTOR =
  'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

interface DrawerLink {
  to: string;
  label: string;
  icon: IconName;
}

const exploreLinks: DrawerLink[] = [
  { to: '/search', label: 'Search', icon: 'search' },
  { to: '/categories', label: 'Categories', icon: 'layers' },
];

export interface NavDrawerProps {
  open: boolean;
  onClose: () => void;
}

export function NavDrawer({ open, onClose }: NavDrawerProps) {
  const { session } = useSession();
  const titleId = useId();
  const panelRef = useRef<HTMLDivElement>(null);
  const onCloseRef = useRef(onClose);

  useEffect(() => {
    onCloseRef.current = onClose;
  });

  useEffect(() => {
    if (!open) {
      return;
    }

    const previouslyFocused =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const previousOverflow = document.body.style.overflow;

    document.body.style.overflow = 'hidden';

    const panel = panelRef.current;
    const focusable = panel?.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR);
    (focusable?.[0] ?? panel)?.focus();

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.stopPropagation();
        onCloseRef.current();
        return;
      }

      if (event.key !== 'Tab' || !panel) {
        return;
      }

      const items = Array.from(panel.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)).filter(
        (element) => element.offsetParent !== null,
      );

      if (items.length === 0) {
        event.preventDefault();
        panel.focus();
        return;
      }

      const first = items[0];
      const last = items[items.length - 1];

      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      } else if (!panel.contains(document.activeElement)) {
        event.preventDefault();
        first.focus();
      }
    };

    document.addEventListener('keydown', handleKeyDown, true);

    return () => {
      document.removeEventListener('keydown', handleKeyDown, true);
      document.body.style.overflow = previousOverflow;
      previouslyFocused?.focus();
    };
  }, [open]);

  if (!open) {
    return null;
  }

  const renderLink = (item: DrawerLink) => (
    <NavLink key={item.to} to={item.to} className={styles.drawerLink} onClick={onClose}>
      <Icon name={item.icon} size={18} />
      {item.label}
    </NavLink>
  );

  return (
    <div
      className={styles.drawerOverlay}
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) {
          onClose();
        }
      }}
    >
      <div
        ref={panelRef}
        className={styles.drawer}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        tabIndex={-1}
      >
        <div className={styles.drawerHead}>
          <div id={titleId}>
            <Brand onClick={onClose} />
          </div>
          <IconButton icon="x" label="Close navigation menu" onClick={onClose} />
        </div>

        <div className={styles.drawerBody}>
          <div className={styles.drawerGroup}>
            <b className={styles.drawerGroupLabel}>Primary</b>
            {primaryNav.map(renderLink)}
          </div>

          <div className={styles.drawerGroup}>
            <b className={styles.drawerGroupLabel}>Explore</b>
            {exploreLinks.map(renderLink)}
          </div>

          <div className={styles.drawerGroup}>
            <b className={styles.drawerGroupLabel}>Account</b>
            {renderLink({ to: '/orders', label: 'Orders and receipts', icon: 'wallet' })}
            {renderLink({ to: '/cart', label: 'Cart', icon: 'cart' })}
          </div>

          {canReview(session?.user.roles) ? (
            <div className={styles.drawerGroup}>
              <b className={styles.drawerGroupLabel}>Your role</b>
              {renderLink({ to: '/review', label: 'Reviewer console', icon: 'shield-check' })}
            </div>
          ) : null}

          {isAdministrator(session?.user.roles) ? (
            <div className={styles.drawerGroup}>
              <b className={styles.drawerGroupLabel}>Administration</b>
              {renderLink({ to: '/admin', label: 'Roles and access', icon: 'shield-check' })}
            </div>
          ) : null}
        </div>

        <div className={styles.drawerFoot}>
          {!session ? (
            <ButtonLink to="/sign-in" variant="secondary" block onClick={onClose}>
              Sign in
            </ButtonLink>
          ) : null}
          <p className={styles.drawerNote}>
            Prices are recorded reference prices, not live retailer quotes.
          </p>
        </div>
      </div>
    </div>
  );
}
