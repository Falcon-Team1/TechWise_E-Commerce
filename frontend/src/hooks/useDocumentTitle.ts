import { useEffect } from 'react';

/** Sets a per-route document title without mutating anything on unmount. */
export function useDocumentTitle(title: string): void {
  useEffect(() => {
    document.title = `${title} · TechWise`;
  }, [title]);
}
