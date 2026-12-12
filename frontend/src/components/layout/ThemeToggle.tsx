import { useEffect, useRef, useState, type KeyboardEvent as ReactKeyboardEvent } from 'react';
import { Icon, type IconName } from '../ui/Icon';
import { useTheme, type ThemeMode } from '../../features/theme/ThemeProvider';
import styles from './layout.module.css';

const options: { mode: ThemeMode; label: string; icon: IconName }[] = [
  { mode: 'system', label: 'System', icon: 'monitor' },
  { mode: 'light', label: 'Light', icon: 'sun' },
  { mode: 'dark', label: 'Dark', icon: 'moon' },
];

/**
 * Theme selector for the header. It is a real menu button: the current mode is named in its
 * accessible label, each option is a `menuitemradio`, Escape closes it, and an outside click is
 * handled so the menu never traps the pointer.
 */
export function ThemeToggle() {
  const { mode, resolved, setMode } = useTheme();
  const [open, setOpen] = useState(false);
  const wrap = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const items = useRef<(HTMLButtonElement | null)[]>([]);
  const current = options.find((option) => option.mode === mode) ?? options[0];

  const focusItem = (index: number) => {
    const count = options.length;
    const next = (index + count) % count;
    items.current[next]?.focus();
  };

  const onTriggerKeyDown = (event: ReactKeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setOpen(true);
      const checked = options.findIndex((option) => option.mode === mode);
      // Focus after paint so the menu items exist.
      requestAnimationFrame(() => focusItem(checked));
    }
  };

  const onMenuKeyDown = (event: ReactKeyboardEvent<HTMLDivElement>) => {
    const active = items.current.indexOf(document.activeElement as HTMLButtonElement);
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      focusItem(active + 1);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      focusItem(active - 1);
    } else if (event.key === 'Home') {
      event.preventDefault();
      focusItem(0);
    } else if (event.key === 'End') {
      event.preventDefault();
      focusItem(options.length - 1);
    } else if (event.key === 'Tab') {
      setOpen(false);
    }
  };

  useEffect(() => {
    if (!open) {
      return;
    }

    const onPointerDown = (event: PointerEvent) => {
      if (!wrap.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false);
        trigger.current?.focus();
      }
    };

    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);

    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  return (
    <div className={styles.themeMenuWrap} ref={wrap}>
      <button
        ref={trigger}
        type="button"
        className={styles.iconLink}
        aria-label={`Theme: ${current.label}${mode === 'system' ? ` (${resolved})` : ''}`}
        aria-haspopup="menu"
        aria-expanded={open}
        title={`Theme: ${current.label}`}
        onClick={() => setOpen((value) => !value)}
        onKeyDown={onTriggerKeyDown}
      >
        <Icon name={current.icon} size={19} />
      </button>

      {open ? (
        <div className={styles.themeMenu} role="menu" aria-label="Colour theme" onKeyDown={onMenuKeyDown}>
          {options.map((option, index) => (
            <button
              key={option.mode}
              type="button"
              role="menuitemradio"
              aria-checked={mode === option.mode}
              className={styles.themeMenuItem}
              ref={(node) => {
                items.current[index] = node;
              }}
              tabIndex={-1}
              onClick={() => {
                setMode(option.mode);
                setOpen(false);
                trigger.current?.focus();
              }}
            >
              <Icon name={option.icon} size={16} />
              <span>{option.label}</span>
              {mode === option.mode ? <Icon name="check" size={15} /> : null}
            </button>
          ))}
        </div>
      ) : null}
    </div>
  );
}
