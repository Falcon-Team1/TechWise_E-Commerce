import styles from './shieldMark.module.css';

/**
 * The TechWise shield: the landing and storefront hero identity. It is decorative, so it is hidden
 * from assistive technology and its quiet breathing animation is disabled under reduced motion.
 */
export function ShieldMark({
  size = 40,
  className,
}: {
  size?: number;
  className?: string;
}) {
  return (
    <span
      className={[styles.shield, className].filter(Boolean).join(' ')}
      aria-hidden="true"
      style={{ width: size, height: size }}
    >
      <svg viewBox="0 0 48 48" role="presentation" focusable="false">
        <path
          className={styles.shieldBody}
          d="M24 3.5 40 9v12.4c0 10.1-6.4 18.2-16 23.1-9.6-4.9-16-13-16-23.1V9L24 3.5Z"
        />
        <path
          className={styles.shieldCheck}
          d="m16.4 24.2 5.1 5.1 10.4-10.6"
          fill="none"
        />
      </svg>
    </span>
  );
}
