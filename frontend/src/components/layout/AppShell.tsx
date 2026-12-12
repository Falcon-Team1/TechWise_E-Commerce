import { useState } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { environment } from '../../config/env';
import { Callout } from '../ui/Callout';
import { Container } from '../ui/Layout';
import { CompareTray } from '../../features/shop/CompareTray';
import { EnvBanner } from './EnvBanner';
import { Footer } from './Footer';
import { MobileDock } from './MobileDock';
import { NavDrawer } from './NavDrawer';
import { ScrollToTop } from './ScrollToTop';
import { TopBar } from './TopBar';

interface DrawerState {
  open: boolean;
  path: string;
}

export function AppShell() {
  const { pathname } = useLocation();
  const [drawer, setDrawer] = useState<DrawerState>({ open: false, path: pathname });

  // A navigation change closes the drawer by derivation, without an effect
  // that would trigger a cascading render.
  const drawerOpen = drawer.open && drawer.path === pathname;

  return (
    <>
      <a className="skip-link" href="#main-content">
        Skip to main content
      </a>

      <ScrollToTop />
      <EnvBanner />
      <TopBar onOpenMenu={() => setDrawer({ open: true, path: pathname })} />

      {environment.configurationError ? (
        <Container className="mt-4">
          <Callout tone="danger" title="Frontend configuration error">
            {environment.configurationError} The safe default API origin is being used.
          </Callout>
        </Container>
      ) : null}

      <main id="main-content" className="app-main" tabIndex={-1}>
        <div key={pathname} className="route-enter">
          <Outlet />
        </div>
      </main>

      <Footer />
      <CompareTray />
      <MobileDock />
      <NavDrawer
        open={drawerOpen}
        onClose={() => setDrawer({ open: false, path: pathname })}
      />
    </>
  );
}
