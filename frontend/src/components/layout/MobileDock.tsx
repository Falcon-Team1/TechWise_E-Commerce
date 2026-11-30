import { NavLink } from 'react-router-dom';
import { Icon } from '../ui/Icon';
import { dockNav } from '../../routes/navigation';
import styles from './layout.module.css';

export function MobileDock() {
  return (
    <nav className={styles.dock} aria-label="Mobile primary">
      {dockNav.map((item) => (
        <NavLink key={item.to} to={item.to} className={styles.dockLink}>
          <Icon name={item.icon} size={19} />
          <span>{item.label}</span>
        </NavLink>
      ))}
    </nav>
  );
}
