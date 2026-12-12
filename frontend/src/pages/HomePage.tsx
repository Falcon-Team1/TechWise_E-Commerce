import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Badge, Button, ButtonLink, Container, EmptyState, ErrorState, LoadingState } from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { ShieldMark } from '../components/ui/ShieldMark';
import { ProductCard } from '../features/shop/ProductCard';
import styles from '../features/shop/shop.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { getCategories, getProducts } from '../lib/api/techwise';

const samplePrompts = [
  'Lightweight laptop for programming and Photoshop',
  'Gaming laptop with RTX graphics under 1500',
  'Headphones for commuting',
  'Monitor under 300',
];

export function HomePage() {
  useDocumentTitle('TechWise — Shop smarter');
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const [featuredSize, setFeaturedSize] = useState(8);
  const [featuredView, setFeaturedView] = useState<'recommended' | 'top-rated' | 'all'>('recommended');

  const categories = useApiResource((signal) => getCategories(signal));
  const featuredSort = featuredView === 'top-rated' ? 'rating' : featuredView === 'all' ? 'relevance' : 'relevance';
  const effectivePageSize = featuredView === 'all' ? Math.max(featuredSize, 16) : featuredSize;
  const featured = useApiResource(
    (signal) => getProducts({ page: 1, pageSize: effectivePageSize, sort: featuredSort }, signal),
    { key: `featured-${featuredView}-${effectivePageSize}` },
  );
  const affordable = useApiResource((signal) => getProducts({ page: 1, pageSize: 4, sort: 'price' }, signal));

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = query.trim();
    navigate(trimmed ? `/search-results?q=${encodeURIComponent(trimmed)}` : '/hardware');
  };

  const totalProducts = featured.data?.total;
  const categoryCount = categories.data ? categories.data.filter((category) => category.productCount > 0).length : undefined;
  const currentCategory = categories.data?.find((category) => category.productCount > 0);

  return (
    <>
      <Container>
        <section className={styles.homeHero} aria-labelledby="home-title">
          <div className={styles.heroInner}>
            <div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 10 }}>
                <ShieldMark size={38} />
                <Badge tone="neutral" dot>Retailer-sourced catalogue · source per fact</Badge>
              </div>
              <h1 id="home-title" className={styles.heroTitle}>
                Find the product that fits the way you actually work.
              </h1>
              <p className={styles.heroLede}>
                Search in plain language: a budget, a workload, a size. TechWise reads the recorded
                specifications and keeps the source of each fact visible, so you can judge what is
                known and what is not.
              </p>

              <form className={styles.heroSearch} role="search" onSubmit={submit}>
                <Icon name="search" size={18} />
                <input
                  className={styles.heroSearchInput}
                  type="search"
                  value={query}
                  onChange={(event) => setQuery(event.target.value)}
                  placeholder="Try “lightweight laptop for programming with good battery life”"
                  aria-label="Search products"
                />
                <Button type="submit" size="sm" iconRight={<Icon name="arrow-right" size={14} />}>
                  Search
                </Button>
              </form>

              <div className={styles.heroChips}>
                {samplePrompts.map((prompt) => (
                  <Link key={prompt} to={`/search-results?q=${encodeURIComponent(prompt)}`}>
                    {prompt}
                  </Link>
                ))}
                <Link to="/hardware">Browse everything</Link>
              </div>
            </div>

            <aside className={styles.heroAside} aria-label="Catalogue summary">
              <div className={styles.heroStat}><span>Products in catalogue</span><b>{totalProducts ?? '—'}</b></div>
              <div className={styles.heroStat}><span>Categories</span><b>{categoryCount ?? '—'}</b></div>
              <div className={styles.heroStat}><span>Data policy</span><b>Source per fact</b></div>
              <div className={styles.heroStat}><span>Payment</span><b>Simulated checkout</b></div>
              {currentCategory ? (
                <Link className={styles.heroAsideLink} to={`/hardware?category=${currentCategory.categoryCode}`}>
                  Explore {currentCategory.name} <Icon name="arrow-right" size={13} />
                </Link>
              ) : null}
            </aside>
          </div>
        </section>
      </Container>

      <Container>
        <section className={styles.section} aria-labelledby="featured-title">
          <div className={styles.sectionHead}>
            <div>
              <span className={styles.sectionKicker}>
                {featuredView === 'all' ? 'Catalogue browsing' : 'Featured'}
              </span>
              <h2 id="featured-title" className={styles.sectionTitle}>
                {featuredView === 'all' ? 'All Products' : 'Catalogue picks'}
              </h2>
              <p className={styles.sectionSubtext}>
                {featuredView === 'all'
                  ? `Browsing full catalogue (${featured.data?.total ?? 0} total products) backed by the deterministic product API.`
                  : 'Sorted directly by the product API. No popularity signal is invented on the client.'}
              </p>
            </div>
            <div className={styles.viewToggle} role="group" aria-label="Product feed filter">
              <button
                type="button"
                className={`${styles.viewToggleButton} ${featuredView === 'recommended' ? styles.viewToggleActive : ''}`}
                aria-pressed={featuredView === 'recommended'}
                onClick={() => {
                  setFeaturedView('recommended');
                  setFeaturedSize(8);
                }}
              >
                <Icon name="sparkles" size={13} /> Recommended
              </button>
              <button
                type="button"
                className={`${styles.viewToggleButton} ${featuredView === 'top-rated' ? styles.viewToggleActive : ''}`}
                aria-pressed={featuredView === 'top-rated'}
                onClick={() => {
                  setFeaturedView('top-rated');
                  setFeaturedSize(8);
                }}
              >
                <Icon name="chart" size={13} /> Top rated
              </button>
              <button
                type="button"
                className={`${styles.viewToggleButton} ${featuredView === 'all' ? styles.viewToggleActive : ''}`}
                aria-pressed={featuredView === 'all'}
                onClick={() => {
                  setFeaturedView('all');
                  setFeaturedSize(16);
                }}
              >
                <Icon name="box" size={13} /> All Products
              </button>
            </div>
          </div>

          {featured.isLoading ? <LoadingState label="Loading products…" /> : null}
          {featured.error ? <ErrorState error={featured.error} onRetry={() => void featured.reload()} /> : null}
          {featured.data && featured.data.items.length === 0 ? (
            <EmptyState title="The catalogue is empty" description="Start the API with --seed-demo to load the demonstration catalogue." />
          ) : null}
          {featured.data && featured.data.items.length > 0 ? (
            <>
              <div className={styles.productGrid}>
                {featured.data.items.map((item) => <ProductCard key={item.product.productId} item={item} />)}
              </div>
              {effectivePageSize < featured.data.total ? (
                <div className={styles.pager}>
                  <Button
                    variant="secondary"
                    onClick={() => setFeaturedSize((current) => current + 12)}
                  >
                    Load more products ({featured.data.items.length} of {featured.data.total})
                  </Button>
                  {featuredView === 'all' ? (
                    <ButtonLink to="/hardware" variant="ghost" size="sm" iconRight={<Icon name="arrow-right" size={14} />}>
                      Open filters and search in Shop
                    </ButtonLink>
                  ) : null}
                </div>
              ) : (
                featuredView === 'all' && featured.data.total > 0 ? (
                  <p className={styles.hintText} style={{ textAlign: 'center', marginTop: 24 }}>
                    Showing all {featured.data.total} products from the catalogue.
                  </p>
                ) : null
              )}
            </>
          ) : null}
        </section>
      </Container>

      <Container>
        <section className={styles.section} aria-labelledby="value-title">
          <div className={styles.sectionHead}>
            <div>
              <span className={styles.sectionKicker}>Good value</span>
              <h2 id="value-title" className={styles.sectionTitle}>Accessible picks</h2>
            </div>
            <Link className={styles.sectionLink} to="/hardware?sort=price">
              Browse by price <Icon name="arrow-right" size={13} />
            </Link>
          </div>

          {affordable.isLoading ? <LoadingState label="Loading products…" /> : null}
          {affordable.error ? <ErrorState error={affordable.error} onRetry={() => void affordable.reload()} /> : null}
          {affordable.data ? (
            <div className={styles.productGrid}>
              {affordable.data.items.map((item) => <ProductCard key={item.product.productId} item={item} />)}
            </div>
          ) : null}
        </section>
      </Container>

      <Container>
        <section className={styles.section} aria-labelledby="second-life-title">
          <div className={styles.ctaPanel}>
            <div>
              <span className={styles.assistantKicker} style={{ color: 'var(--on-dark-muted)' }}>Second life</span>
              <h2 id="second-life-title" className={styles.ctaTitle}>A used product with a past you can read</h2>
              <p className={styles.ctaText}>
                Second-life listings show ownership history, condition and evidence as separate
                facts. Never presented as a physical inspection.
              </p>
            </div>
            <Button variant="secondary" size="lg" onClick={() => navigate('/market')}>
              Explore the market
            </Button>
          </div>
        </section>
      </Container>
    </>
  );
}
