import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';

/**
 * Route changes scroll to the top and move focus to the main landmark, as
 * required by the frontend accessibility specification.
 */
export function ScrollToTop() {
  const { pathname, hash } = useLocation();

  useEffect(() => {
    if (hash) {
      return;
    }

    window.scrollTo({ top: 0, left: 0, behavior: 'auto' });

    const main = document.getElementById('main-content');

    if (main) {
      main.focus({ preventScroll: true });
    }
  }, [pathname, hash]);

  return null;
}
