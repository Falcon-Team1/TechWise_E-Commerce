# Landing Page Overrides

> **PROJECT:** TechWise
> **Generated:** 2026-11-27 15:57:49
> **Page Type:** Landing / Marketing

> ⚠️ **IMPORTANT:** Rules in this file **override** the Master file (`design-system/MASTER.md`).
> Only deviations from the Master are documented here. For all other rules, refer to the Master.

---

## Page-Specific Rules

### Layout Overrides

- **Max Width:** 1200px (standard)
- **Layout:** Full-width sections, centered content
- **Sections:** Hero (Search focused) > Categories > Featured Listings > Trust/Safety > CTA (Become a host/seller)

### Spacing Overrides

- No overrides — use Master spacing

### Typography Overrides

- No overrides — use Master typography

### Color Overrides

- **Strategy:** Deep navy hero and text, teal interactive/search accent, warm gold reserved for the lifecycle emphasis. Neutral surfaces keep the page calm and trustworthy; no rainbow or random accent colours.
- **Focus:** Teal/navy focus indicator with at least 3:1 contrast against adjacent surfaces; never remove the indicator.

### Component Overrides

- Sections: Hero with natural-language search > lifecycle journey > discover/compare/decide value props > CTA to Home.
- Product proof must use catalogue-backed data only; no fabricated testimonials, counts, listings or prices.
- Avoid: Blank screen or '0 results'
- Avoid: Require full type and enter
- Avoid: Decorative typing effects, parallax, auto-rotating carousels and random motion. Use subtle transitions and a reduced-motion static final state.

---

## Page-Specific Components

- No unique components for this page

---

## Recommendations

- Effects: restrained hover/focus transitions; optional small IntersectionObserver reveal capped at 350ms and disabled under `prefers-reduced-motion`; no typing, split-text, parallax or auto-rotation
- Search: Show 'No results' with suggestions
- Search: Show predictions as user types
- CTA Placement: Hero Search Bar + Navbar 'List your item'
