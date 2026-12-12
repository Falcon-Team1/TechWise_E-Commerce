import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button, ButtonLink, Container } from '../components/ui';
import { Icon, type IconName } from '../components/ui/Icon';
import { ShieldMark } from '../components/ui/ShieldMark';
import { ProductImage } from '../features/shop/ProductImage';
import { selectPrimaryImage } from '../features/shop/productImageSelection';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { formatMoney, getProducts, type ProductSummary } from '../lib/api/techwise';
import styles from './landing.module.css';

const capabilities: { icon: IconName; title: string; text: string }[] = [
  {
    icon: 'search',
    title: 'Search in your words',
    text: 'Describe the job, budget or constraint. TechWise turns it into structured requirements and ranks recorded facts.',
  },
  {
    icon: 'columns',
    title: 'Compare what matters',
    text: 'Line up products from one category. Differences are highlighted; missing facts stay visibly missing.',
  },
  {
    icon: 'scale',
    title: 'Decide with reasons',
    text: 'A short interview weights your priorities. Scores and trade-offs come from the deterministic engine, not the chatbot.',
  },
  {
    icon: 'box',
    title: 'Own the whole history',
    text: 'Purchases become owned assets with ownership, evidence and a second life through the marketplace.',
  },
];

/** The four trust tiers the interface never merges. */
const trustTiers: { label: string; text: string; icon: IconName }[] = [
  {
    label: 'Seller reported',
    text: 'What the seller states, kept as a claim — never labelled verified.',
    icon: 'user',
  },
  {
    label: 'Evidence submitted',
    text: 'Receipts and photographs stored against the listing, with review status.',
    icon: 'book',
  },
  {
    label: 'Platform assessment',
    text: 'A reviewer’s condition assessment, recorded separately from the claim.',
    icon: 'shield-check',
  },
  {
    label: 'Eligibility decision',
    text: 'Computed from ownership, evidence and open conditions before listing.',
    icon: 'check-circle',
  },
];

const lifecycle: { n: string; title: string; text: string; icon: IconName }[] = [
  {
    n: '01',
    title: 'Discover',
    text: 'Start with plain language: a workload, a budget, a size. Search becomes structured requirements you can inspect.',
    icon: 'search',
  },
  {
    n: '02',
    title: 'Understand',
    text: 'Read the recorded specification, its verification status and its source. An unrecorded fact is shown as a gap.',
    icon: 'book',
  },
  {
    n: '03',
    title: 'Compare',
    text: 'Align two to four products from the same category, including differences, price context and compatibility.',
    icon: 'columns',
  },
  {
    n: '04',
    title: 'Decide & buy',
    text: 'Help me choose applies your priorities in the deterministic engine. Checkout is simulated and server-authoritative.',
    icon: 'scale',
  },
  {
    n: '05',
    title: 'Own & upgrade',
    text: 'A completed purchase creates an asset with ownership, usage, evidence and upgrade history.',
    icon: 'box',
  },
  {
    n: '06',
    title: 'Resell',
    text: 'A second-life listing draws eligibility from ownership and evidence, not from an unchecked seller claim.',
    icon: 'store',
  },
  {
    n: '07',
    title: 'Transfer',
    text: 'Transfers keep the chain of custody visible. The product’s history stays attached to the asset.',
    icon: 'refresh',
  },
];

const examples = [
  'Lightweight laptop for programming with good battery life',
  'Headphones for commuting',
  'Monitor under 300',
];

function ratingLabel(product: ProductSummary): string | null {
  const { count, averageRating } = product.reviews;

  if (!count || averageRating === null) {
    return null;
  }

  return `${averageRating.toFixed(1)} · ${count} review${count === 1 ? '' : 's'}`;
}

function ShowcaseProduct({ product, compact = false }: { product: ProductSummary; compact?: boolean }) {
  return (
    <Link className={compact ? styles.tileCompact : styles.tileMain} to={`/product/${product.productId}`}>
      <div className={styles.tileMedia}>
        <ProductImage
          categoryCode={product.categoryCode}
          categoryName={product.categoryName}
          brand={product.brand}
          name={product.name}
          image={selectPrimaryImage(product.images)}
          showProvenance={false}
        />
      </div>
      <div className={styles.tileBody}>
        <span className={styles.tileMeta}>{product.brand}</span>
        <span className={styles.tileName}>{product.name}</span>
        <div className={styles.tileFoot}>
          <b>{formatMoney(product.referencePrice, product.currencyCode)}</b>
          {ratingLabel(product) ? <span>{ratingLabel(product)}</span> : null}
        </div>
      </div>
    </Link>
  );
}

export function LandingPage() {
  useDocumentTitle('TechWise — Know what you buy');
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const { session } = useSession();
  const [lifecycleVisible, setLifecycleVisible] = useState(false);
  const lifecycleSectionRef = useRef<HTMLElement | null>(null);

  useEffect(() => {
    if ('scrollRestoration' in window.history) {
      window.history.scrollRestoration = 'manual';
    }
    window.scrollTo({ top: 0, left: 0, behavior: 'instant' });
  }, []);

  useEffect(() => {
    const target = lifecycleSectionRef.current;
    if (!target) return;

    if (typeof IntersectionObserver === 'undefined') {
      setLifecycleVisible(true);
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            setLifecycleVisible(true);
            observer.unobserve(entry.target);
          }
        }
      },
      { threshold: 0.18 },
    );

    observer.observe(target);
    return () => observer.disconnect();
  }, []);

  const catalogue = useApiResource(
    (signal) => getProducts({ page: 1, pageSize: 8, sort: 'rating' }, signal),
    { key: 'landing-showcase' },
  );
  const products = catalogue.data?.items.map((item) => item.product).slice(0, 5) ?? [];
  const lead = products[0];
  const gridProducts = products.slice(1, 5);

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = query.trim();

    if (trimmed) {
      navigate(`/search-results?q=${encodeURIComponent(trimmed)}`);
      return;
    }

    navigate('/home');
  };

  return (
    <main className={styles.page}>
      <header className={styles.header}>
        <Container className={styles.headerInner}>
          <Link to="/" className={styles.brand}>
            <ShieldMark size={30} />
            <span className={styles.brandWords}>
              TechWise
              <small>Product intelligence</small>
            </span>
          </Link>
          <nav aria-label="Landing navigation" className={styles.nav}>
            <Link to="/market">Second life</Link>
            {session ? (
              <Link to="/account">{session.user.displayName || 'Account'}</Link>
            ) : (
              <Link to="/sign-in">Sign in</Link>
            )}
            <ButtonLink to="/hardware" size="sm" className={styles.navCta}>Browse shop</ButtonLink>
          </nav>
        </Container>
      </header>

      <Container>
        <section className={styles.hero} data-section="hero" aria-labelledby="landing-title">
          <div className={styles.heroCopy}>
            <div className={styles.heroShieldRow}>
              <ShieldMark size={46} />
            </div>
            <span className={styles.eyebrow}>
              <span className={styles.eyebrowRule} aria-hidden="true" />
              Evidence before the checkout button
            </span>
            <h1 id="landing-title" className={styles.title}>
              <span className={styles.titleWord} style={{ animationDelay: '0.08s' }}>Know</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '0.24s' }}>what</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '0.4s' }}>you</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '0.56s' }}>buy.</span>
              <br />
              <span className={styles.titleWord} style={{ animationDelay: '0.78s' }}>Prove</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '0.94s' }}>what</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '1.1s' }}>you</span>{' '}
              <span className={styles.titleWord} style={{ animationDelay: '1.26s' }}>own.</span>
            </h1>
            <p className={styles.lede}>
              TechWise is a product-intelligence storefront. Every specification keeps its source,
              every second-life listing separates the seller’s claim from the platform’s assessment,
              and every owned product keeps its history.
            </p>

            <form className={styles.searchForm} role="search" onSubmit={submit}>
              <Icon name="search" size={18} />
              <input
                className={styles.searchInput}
                type="search"
                value={query}
                onChange={(event) => setQuery(event.target.value)}
                placeholder="Describe what you need — for example, a quiet laptop for study"
                aria-label="Search products in plain language"
              />
              <Button type="submit" size="sm" iconRight={<Icon name="arrow-right" size={14} />}>
                Search
              </Button>
            </form>

            <div className={styles.examples} aria-label="Example searches">
              <span>Try</span>
              {examples.map((example) => (
                <Link key={example} to={`/search-results?q=${encodeURIComponent(example)}`}>
                  {example}
                </Link>
              ))}
            </div>

            <div className={styles.actions}>
              <ButtonLink to="/hardware" size="lg" iconRight={<Icon name="arrow-right" size={15} />}>
                Browse shop
              </ButtonLink>
              <ButtonLink to="/market" size="lg" variant="ghost">
                Second life market
              </ButtonLink>
            </div>
            <p className={styles.fineprint}>
              Demonstration catalogue and simulated checkout. No card data is collected.
            </p>
          </div>

          <div className={styles.showcase} aria-label="Products from the live catalogue">
            {lead ? (
              <>
                <ShowcaseProduct product={lead} />
                <p className={styles.showcaseNote}>
                  <Icon name="database" size={13} />
                  Products, prices and ratings are read from the live catalogue.
                </p>
              </>
            ) : catalogue.status === 'error' ? (
              <div className={styles.showcaseFallback}>
                <Icon name="database" size={20} />
                <p>The live catalogue could not be reached just now.</p>
                <span>Nothing is shown rather than a product that may not exist.</span>
                <div className={styles.actions}>
                  <Button size="sm" variant="secondary" onClick={() => void catalogue.reload()}>
                    Try again
                  </Button>
                  <Link className={styles.textLink} to="/hardware">
                    Open the storefront <Icon name="arrow-right" size={14} />
                  </Link>
                </div>
              </div>
            ) : (
              <div className={styles.showcaseSkeleton} aria-hidden="true">
                <span />
                <span />
                <span />
              </div>
            )}
          </div>
        </section>

        <section className={styles.trust} data-section="trust" aria-labelledby="trust-title">
          <div className={styles.sectionLead}>
            <span className={styles.kicker}>Why it is different</span>
            <h2 id="trust-title" className={styles.sectionTitle}>
              A storefront that keeps the receipts.
            </h2>
            <p className={styles.sectionText}>
              Conventional listings collapse everything into one reassuring badge. TechWise shows
              four separate records, so you can see what is claimed, what was submitted, what was
              assessed and what the platform decided.
            </p>
          </div>
          <ol className={styles.trustGrid}>
            {trustTiers.map((tier, index) => (
              <li key={tier.label}>
                <span className={styles.trustIndex}>{String(index + 1).padStart(2, '0')}</span>
                <span className={styles.trustIcon}><Icon name={tier.icon} size={17} /></span>
                <b>{tier.label}</b>
                <p>{tier.text}</p>
              </li>
            ))}
          </ol>
        </section>

        {gridProducts.length > 0 ? (
          <section className={styles.section} data-section="catalogue" aria-labelledby="catalogue-title">
            <div className={styles.sectionHead}>
              <div>
                <span className={styles.kicker}>Live catalogue</span>
                <h2 id="catalogue-title" className={styles.sectionTitle}>Real products, real images.</h2>
              </div>
              <Link className={styles.textLink} to="/hardware">
                Browse everything <Icon name="arrow-right" size={14} />
              </Link>
            </div>
            <div className={styles.productGrid}>
              {gridProducts.map((product) => (
                <ShowcaseProduct key={product.productId} product={product} compact />
              ))}
            </div>
          </section>
        ) : null}

        <section className={styles.section} data-section="capabilities" aria-labelledby="capabilities-title">
          <div className={styles.sectionHead}>
            <div>
              <span className={styles.kicker}>What you can do</span>
              <h2 id="capabilities-title" className={styles.sectionTitle}>
                One product intelligence journey
              </h2>
            </div>
          </div>
          <div className={styles.grid}>
            {capabilities.map((item) => (
              <article key={item.title} className={styles.card}>
                <span className={styles.cardIcon}><Icon name={item.icon} size={19} /></span>
                <h3>{item.title}</h3>
                <p>{item.text}</p>
              </article>
            ))}
          </div>
        </section>

        <section
          ref={lifecycleSectionRef}
          className={styles.section}
          data-section="lifecycle"
          id="lifecycle"
          aria-labelledby="lifecycle-title"
        >
          <div className={styles.sectionHead}>
            <div>
              <span className={styles.kicker}>The full journey</span>
              <h2 id="lifecycle-title" className={styles.sectionTitle}>
                Seven stages, one continuous record
              </h2>
            </div>
          </div>
          <ol className={styles.lifecycle}>
            {lifecycle.map((stage, index) => (
              <li
                key={stage.n}
                className={lifecycleVisible ? styles.stageVisible : styles.stageHidden}
                style={{ animationDelay: lifecycleVisible ? `${index * 0.3}s` : '0s' }}
              >
                <span className={styles.stageNumber}>{stage.n}</span>
                <div>
                  <b>{stage.title}</b>
                  <p>{stage.text}</p>
                </div>
                <span className={styles.stageIcon}><Icon name={stage.icon} size={16} /></span>
              </li>
            ))}
          </ol>
        </section>

        <section className={styles.cta} data-section="cta" aria-labelledby="cta-title">
          <div>
            <span className={styles.kicker}>Ready when you are</span>
            <h2 id="cta-title">Bring your next decision into focus</h2>
            <p>Explore the catalogue, or follow an asset’s recorded history into the second-life market.</p>
          </div>
          <div className={styles.actions}>
            <ButtonLink to="/home" size="lg">Open the storefront</ButtonLink>
            <ButtonLink to="/market" size="lg" variant="secondary">View second-life market</ButtonLink>
          </div>
        </section>
      </Container>

      <footer className={styles.footer}>
        <Container className={styles.footerInner}>
          <p>TechWise · product intelligence with evidence, not guesswork.</p>
          <div className={styles.footerLinks}>
            <Link to="/home">Storefront</Link>
            <Link to="/market">Second life</Link>
            <Link to="/credits">Image credits</Link>
          </div>
        </Container>
      </footer>
    </main>
  );
}