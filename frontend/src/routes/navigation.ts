import type { IconName } from '../components/ui/Icon';

export interface NavItem {
  to: string;
  label: string;
  icon: IconName;
  end?: boolean;
}

export const primaryNav: NavItem[] = [
  { to: '/home', label: 'Home', icon: 'home' },
  { to: '/hardware', label: 'Shop', icon: 'compass' },
  { to: '/compare', label: 'Compare', icon: 'columns' },
  { to: '/market', label: 'Market', icon: 'store' },
  { to: '/own', label: 'My products', icon: 'box' },
];

export const dockNav: NavItem[] = [
  { to: '/home', label: 'Home', icon: 'home' },
  { to: '/hardware', label: 'Shop', icon: 'compass' },
  { to: '/compare', label: 'Compare', icon: 'columns' },
  { to: '/market', label: 'Market', icon: 'store' },
  { to: '/own', label: 'Products', icon: 'box' },
];

export interface FooterLink {
  to: string;
  label: string;
}

export interface FooterColumn {
  heading: string;
  links: FooterLink[];
}

export const footerColumns: FooterColumn[] = [
  {
    heading: 'Shop',
    links: [
      { to: '/home', label: 'Home' },
      { to: '/hardware', label: 'All products' },
      { to: '/search', label: 'Search by intent' },
      { to: '/market', label: 'Second-life market' },
    ],
  },
  {
    heading: 'Account',
    links: [
      { to: '/sign-in', label: 'Sign in' },
      { to: '/account', label: 'Preferences and saved work' },
      { to: '/cart', label: 'Cart' },
      { to: '/orders', label: 'Orders and receipts' },
      { to: '/own', label: 'My products' },
      { to: '/sell/manage', label: 'Seller listings' },
    ],
  },
  {
    heading: 'Learn',
    links: [
      { to: '/hardware', label: 'Browse the catalogue' },
      { to: '/compare', label: 'How comparison works' },
      { to: '/credits', label: 'Data sources' },
    ],
  },
];
