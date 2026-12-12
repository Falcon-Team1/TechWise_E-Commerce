import { useEffect, useState, type FormEvent } from 'react';
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom';
import { Icon } from '../ui/Icon';
import { IconButton } from '../ui/Button';
import { primaryNav } from '../../routes/navigation';
import { useSession } from '../../hooks/useSession';
import { setCartCount, setCartCountFromCart, useCartCount } from '../../features/shop/cartStore';
import { useCompare } from '../../features/shop/compareStore';
import { canReview, isAdministrator } from '../../lib/auth/roles';
import { getCart } from '../../lib/api/techwise';
import { Brand } from './Brand';
import { ThemeToggle } from './ThemeToggle';
import styles from './layout.module.css';

export interface TopBarProps {
  onOpenMenu: () => void;
}

export function TopBar({ onOpenMenu }: TopBarProps) {
  const navigate = useNavigate();
  const location = useLocation();
  const { session, signOut } = useSession();
  const signedIn = Boolean(session);
  const { entries } = useCompare();
  const cartCount = useCartCount();
  const [query, setQuery] = useState('');

  useEffect(() => {
    if (!signedIn) {
      setCartCount(0);
      return;
    }

    let active = true;

    void getCart()
      .then((cart) => {
        if (active) {
          setCartCountFromCart(cart);
        }
      })
      .catch(() => {
        if (active) {
          setCartCount(0);
        }
      });

    return () => {
      active = false;
    };
  }, [signedIn, location.pathname]);

  const handleSearch = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = query.trim();
    navigate(trimmed ? `/search-results?q=${encodeURIComponent(trimmed)}` : '/hardware');
  };

  const handleSignOut = () => {
    signOut();
    setCartCount(0);
    navigate('/sign-in');
  };

  return (
    <header className={styles.topbar}>
      <div className={styles.topbarInner}>
        <Brand />

        <nav className={styles.nav} aria-label="Primary">
          {primaryNav.map((item) => (
            <NavLink key={item.to} to={item.to} className={styles.navLink}>
              {item.label}
              {item.to === '/compare' && entries.length > 0 ? (
                <span
                  className={styles.countBadge}
                  aria-label={`${entries.length} products selected for comparison`}
                >
                  {entries.length}
                </span>
              ) : null}
            </NavLink>
          ))}
        </nav>

        <form className={styles.search} role="search" onSubmit={handleSearch}>
          <Icon name="search" size={16} />
          <input
            className={styles.searchInput}
            type="search"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Search products, specs, or ask a question"
            aria-label="Search products"
          />
          <button type="submit" className={styles.searchAction} aria-label="Search">
            <Icon name="arrow-right" size={15} />
          </button>
        </form>

        <div className={styles.actions}>
          <Link to="/hardware" className={`${styles.iconLink} mobile-only`} aria-label="Shop">
            <Icon name="search" size={19} />
          </Link>
          {canReview(session?.user.roles) ? (
            <NavLink to="/review" className={styles.reviewLink} aria-label="Reviewer console">
              <Icon name="shield-check" size={16} />
              <span>Review</span>
            </NavLink>
          ) : null}
          {isAdministrator(session?.user.roles) ? (
            <NavLink to="/admin" className={styles.reviewLink} aria-label="Administration">
              <Icon name="shield-check" size={16} />
              <span>Admin</span>
            </NavLink>
          ) : null}
          <Link
            to="/cart"
            className={`${styles.iconLink} ${styles.cartLink} desktop-only`}
            aria-label={cartCount > 0 ? `Cart, ${cartCount} item${cartCount === 1 ? '' : 's'}` : 'Cart, empty'}
          >
            <Icon name="cart" size={20} />
            {cartCount > 0 ? <span className={styles.countBadge}>{cartCount}</span> : null}
          </Link>
          <ThemeToggle />
          <Link
            to={session ? '/account' : '/sign-in'}
            className={styles.account}
            aria-label={session ? `Account for ${session.user.displayName}` : 'Sign in'}
          >
            <span className={styles.avatar} aria-hidden="true">
              {session ? session.user.displayName.slice(0, 1).toUpperCase() : '?'}
            </span>
            <span className={styles.accountText}>{session ? session.user.displayName : 'Sign in'}</span>
          </Link>
          {session ? (
            <button
              type="button"
              onClick={handleSignOut}
              className={styles.account}
              style={{ borderRadius: '999px' }}
            >
              Sign out
            </button>
          ) : null}
          <IconButton
            className={styles.menuButton}
            icon="menu"
            label="Open navigation menu"
            onClick={onOpenMenu}
            aria-haspopup="dialog"
          />
        </div>
      </div>
    </header>
  );
}