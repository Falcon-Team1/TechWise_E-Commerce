import { Link } from 'react-router-dom';
import styles from './layout.module.css';

export interface BrandProps {
  onClick?: () => void;
}

export function Brand({ onClick }: BrandProps) {
  return (
    <Link to="/home" className={styles.brand} onClick={onClick} aria-label="TechWise — go to home">
      <span className={styles.brandMark} aria-hidden="true">
        T
      </span>
      <span className={styles.brandWord}>TechWise</span>
    </Link>
  );
}
