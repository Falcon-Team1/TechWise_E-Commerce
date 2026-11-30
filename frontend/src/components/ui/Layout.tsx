import type { HTMLAttributes, ReactNode } from 'react';
import { cx } from '../../lib/cx';

export interface ContainerProps extends HTMLAttributes<HTMLDivElement> {
  size?: 'default' | 'narrow' | 'reading';
}

export function Container({ size = 'default', className, children, ...rest }: ContainerProps) {
  return (
    <div
      className={cx(
        'container',
        size === 'narrow' && 'container--narrow',
        size === 'reading' && 'container--reading',
        className,
      )}
      {...rest}
    >
      {children}
    </div>
  );
}

export interface StackProps extends HTMLAttributes<HTMLDivElement> {
  gap?: 2 | 3 | 4 | 5 | 6 | 7 | 8;
}

export function Stack({ gap = 4, className, children, ...rest }: StackProps) {
  return (
    <div className={cx('stack', `stack--${gap}`, className)} {...rest}>
      {children}
    </div>
  );
}

export interface InlineProps extends HTMLAttributes<HTMLDivElement> {
  gap?: 1 | 2 | 3 | 5 | 6;
  between?: boolean;
  end?: boolean;
  nowrap?: boolean;
}

export function Inline({
  gap = 3,
  between = false,
  end = false,
  nowrap = false,
  className,
  children,
  ...rest
}: InlineProps) {
  return (
    <div
      className={cx(
        'inline',
        `inline--${gap}`,
        between && 'inline--between',
        end && 'inline--end',
        nowrap && 'inline--nowrap',
        className,
      )}
      {...rest}
    >
      {children}
    </div>
  );
}

export interface GridProps extends HTMLAttributes<HTMLDivElement> {
  columns?: 2 | 3 | 4;
  sidebar?: boolean;
  sidebarLeft?: boolean;
}

export function Grid({
  columns,
  sidebar = false,
  sidebarLeft = false,
  className,
  children,
  ...rest
}: GridProps) {
  return (
    <div
      className={cx(
        'grid',
        columns !== undefined && `grid--${columns}`,
        sidebar && 'grid--sidebar',
        sidebarLeft && 'grid--sidebar-left',
        className,
      )}
      {...rest}
    >
      {children}
    </div>
  );
}

export interface PageSectionProps extends HTMLAttributes<HTMLElement> {
  tight?: boolean;
  children: ReactNode;
}

export function PageSection({ tight = false, className, children, ...rest }: PageSectionProps) {
  return (
    <section className={cx('section', tight && 'section--tight', className)} {...rest}>
      {children}
    </section>
  );
}
