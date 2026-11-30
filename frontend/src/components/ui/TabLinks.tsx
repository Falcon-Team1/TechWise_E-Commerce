import { NavLink } from 'react-router-dom';
import { cx } from '../../lib/cx';
import styles from './ui.module.css';

export interface TabLinkItem {
  to: string;
  label: string;
  end?: boolean;
}

export interface TabLinksProps {
  items: TabLinkItem[];
  ariaLabel?: string;
  className?: string;
}

export function TabLinks({ items, ariaLabel = 'Sections', className }: TabLinksProps) {
  return (
    <nav aria-label={ariaLabel} className={cx(styles.tabs, className)}>
      {items.map((item) => (
        <NavLink
          key={item.to}
          to={item.to}
          end={item.end}
          className={({ isActive }) => cx(styles.tab, isActive && styles.tabActive)}
        >
          {item.label}
        </NavLink>
      ))}
    </nav>
  );
}
