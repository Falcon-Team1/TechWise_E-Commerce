import { Link } from 'react-router-dom';
import { footerColumns } from '../../routes/navigation';
import { Brand } from './Brand';
import styles from './layout.module.css';

export function Footer() {
  return (
    <footer className={styles.footer}>
      <div className={styles.footerInner}>
        <div className={styles.footerBrand}>
          <Brand />
          <p className={styles.footerTagline}>
            Smart e-commerce and product intelligence: discover, compare on recorded facts, decide
            with an explanation, and carry ownership into a second life.
          </p>
        </div>

        <nav className={styles.footerCols} aria-label="Footer">
          {footerColumns.map((column) => (
            <div className={styles.footerCol} key={column.heading}>
              <b className={styles.footerHeading}>{column.heading}</b>
              {column.links.map((link) => (
                <Link key={`${column.heading}-${link.to}`} to={link.to} className={styles.footerLink}>
                  {link.label}
                </Link>
              ))}
            </div>
          ))}
        </nav>
      </div>

      <div className={styles.footerLegal}>
        <div className={styles.footerLegalInner}>
          <span>© {new Date().getFullYear()} TechWise · Falcon Team</span>
          <span>Prices are recorded reference prices, not live retailer quotes.</span>
        </div>
      </div>
    </footer>
  );
}
