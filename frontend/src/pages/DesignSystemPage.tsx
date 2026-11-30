import { useState } from 'react';
import {
  Badge,
  Button,
  ButtonLink,
  Callout,
  Card,
  CardFooter,
  CardHeader,
  CheckboxField,
  Container,
  DataTable,
  Dialog,
  EmptyState,
  ErrorState,
  Grid,
  IconButton,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
  SelectField,
  Skeleton,
  Stat,
  StatGrid,
  TabLinks,
  TextField,
  TextareaField,
  type Column,
} from '../components/ui';
import { Icon, type IconName } from '../components/ui/Icon';
import { ApiError } from '../lib/api/errors';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import styles from './pages.module.css';

interface ColorToken {
  name: string;
  token: string;
  value: string;
}

const colors: ColorToken[] = [
  { name: 'Background', token: '--bg', value: '#f7f7f8' },
  { name: 'Surface', token: '--surface', value: '#ffffff' },
  { name: 'Surface 2', token: '--surface-2', value: '#f0f0f2' },
  { name: 'Ink', token: '--ink', value: '#0a0a0a' },
  { name: 'Ink 2', token: '--ink-2', value: '#52525b' },
  { name: 'Ink 3', token: '--ink-3', value: '#71717a' },
  { name: 'Line', token: '--line', value: '#e4e4e7' },
  { name: 'Dark', token: '--dark', value: '#141416' },
  { name: 'Success', token: '--success', value: '#15803d' },
  { name: 'Warning', token: '--warning', value: '#b45309' },
  { name: 'Danger', token: '--danger', value: '#dc2626' },
  { name: 'Info', token: '--info', value: '#2563eb' },
];

interface DemoRow {
  id: string;
  name: string;
  status: 'ok' | 'pending' | 'blocked';
  owner: string;
  updated: string;
}

const demoRows: DemoRow[] = [
  { id: 'row-1', name: 'Alpha', status: 'ok', owner: 'System', updated: 'Today' },
  { id: 'row-2', name: 'Beta', status: 'pending', owner: 'Unassigned', updated: 'Yesterday' },
  { id: 'row-3', name: 'Gamma', status: 'blocked', owner: 'Review', updated: '2 days ago' },
];

const demoColumns: Array<Column<DemoRow>> = [
  { key: 'name', header: 'Component', render: (row) => <b>{row.name}</b> },
  {
    key: 'status',
    header: 'State',
    render: (row) => (
      <Badge tone={row.status === 'ok' ? 'success' : row.status === 'pending' ? 'warning' : 'danger'} dot>
        {row.status}
      </Badge>
    ),
  },
  { key: 'owner', header: 'Owner' },
  { key: 'updated', header: 'Updated', align: 'right' },
];

const iconNames: IconName[] = [
  'activity',
  'alert-triangle',
  'arrow-right',
  'book',
  'box',
  'chart',
  'check-circle',
  'columns',
  'compass',
  'cpu',
  'database',
  'external-link',
  'filter',
  'globe',
  'home',
  'info',
  'layers',
  'lock',
  'refresh',
  'scale',
  'search',
  'server',
  'shield-check',
  'sparkles',
  'store',
  'user',
  'wallet',
  'wrench',
];

const syntheticError = new ApiError({
  kind: 'http',
  status: 503,
  code: 'not_ready',
  title: 'The service is not ready yet.',
  detail: 'Persistence is not configured. This is expected until UD-01 is resolved.',
  message: 'Persistence is not configured. This is expected until UD-01 is resolved.',
  requestId: 'demo-request-id',
  traceId: '00-demo-trace-id',
});

export function DesignSystemPage() {
  useDocumentTitle('Design system');
  const [dialogOpen, setDialogOpen] = useState(false);

  return (
    <>
      <PageHeader
        eyebrow="Foundation · Design system"
        title="The TechWise design language, rebuilt as React"
        lede="Tokens, primitives, and state components are real React code with CSS Modules. The Takeaways Viewer is the visual reference; this page is the implementation."
        breadcrumbs={[{ label: 'Home', to: '/home' }, { label: 'Design system' }]}
        actions={
          <>
            <ButtonLink to="/diagnostics" variant="secondary" iconLeft={<Icon name="activity" size={16} />}>
              API diagnostics
            </ButtonLink>
            <ButtonLink to="/home" variant="ghost" iconLeft={<Icon name="home" size={16} />}>
              Home
            </ButtonLink>
          </>
        }
      />

      <Container>
        <div className="stack stack--7">
          <section>
            <SectionHeader
              kicker="01 · Tokens"
              title="Colour and surfaces"
              description="Monochrome rationalism with restrained semantic colour. Every value is a CSS custom property; no component hard-codes a hex value."
            />
            <div className={styles.swatchGrid}>
              {colors.map((color) => (
                <div className={styles.swatch} key={color.token}>
                  <div className={styles.swatchColor} style={{ background: color.value }} />
                  <div className={styles.swatchLabel}>
                    <b>{color.name}</b>
                    <code>{color.token}</code>
                    <br />
                    <code>{color.value}</code>
                  </div>
                </div>
              ))}
            </div>
          </section>

          <section>
            <SectionHeader
              kicker="02 · Typography"
              title="Plus Jakarta Sans, self-hosted"
              description="Display and heading sizes use fluid clamps. Body copy stays at a readable 15px with a 1.55 line height."
            />
            <Card>
              <div className={styles.typeSpecimen}>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Display / 800</span>
                  <div className={styles.typeSample}>
                    <div className="display">Know what you own.</div>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Heading 1</span>
                  <div className={styles.typeSample}>
                    <h1>Product truth, with sources</h1>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Heading 2</span>
                  <div className={styles.typeSample}>
                    <h2>Compatibility is rarely binary</h2>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Heading 3</span>
                  <div className={styles.typeSample}>
                    <h3>Evidence tiers stay distinct</h3>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Body / lede</span>
                  <div className={styles.typeSample}>
                    <p className="lede" style={{ marginTop: 0 }}>
                      The interface should explain what it knows, what it does not know, and why a
                      recommendation exists.
                    </p>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Small / muted</span>
                  <div className={styles.typeSample}>
                    <p className="text-sm muted" style={{ margin: 0 }}>
                      Secondary metadata uses Ink 2. Tertiary metadata uses Ink 3 and never carries
                      the only copy of important information.
                    </p>
                  </div>
                </div>
                <div className={styles.typeRow}>
                  <span className={styles.typeLabel}>Mono</span>
                  <div className={styles.typeSample}>
                    <code className="mono">GET /api/v1/system/health → 200 application/json</code>
                  </div>
                </div>
              </div>
            </Card>
          </section>

          <section>
            <SectionHeader
              kicker="03 · Actions"
              title="Buttons and icon controls"
              description="Primary actions are ink; secondary actions are bordered; ghost actions are quiet. Every icon-only control has a required accessible name."
            />
            <div className={styles.demoGrid}>
              <div className={styles.demoPanel}>
                <div className={styles.demoPanelTitle}>Variants</div>
                <div className={styles.buttonRow}>
                  <Button>Primary</Button>
                  <Button variant="secondary">Secondary</Button>
                  <Button variant="ghost">Ghost</Button>
                  <Button variant="danger">Danger</Button>
                </div>
                <div className={styles.buttonRow} style={{ marginTop: 12 }}>
                  <Button size="sm">Small</Button>
                  <Button size="lg">Large</Button>
                  <Button disabled>Disabled</Button>
                  <Button loading>Saving</Button>
                </div>
              </div>

              <div className={styles.demoPanel}>
                <div className={styles.demoPanelTitle}>Links and icons</div>
                <div className={styles.buttonRow}>
                  <ButtonLink to="/home" iconRight={<Icon name="arrow-right" size={15} />}>
                    Button link
                  </ButtonLink>
                  <ButtonLink to="/docs" variant="secondary">
                    Secondary link
                  </ButtonLink>
                  <IconButton icon="search" label="Search" bordered />
                  <IconButton icon="refresh" label="Refresh" />
                  <IconButton icon="menu" label="Menu" size="sm" bordered />
                </div>
                <p className="text-xs dim" style={{ marginTop: 12, marginBottom: 0 }}>
                  Icon-only controls expose their label through <code>aria-label</code> and a title.
                </p>
              </div>
            </div>
          </section>

          <section>
            <SectionHeader
              kicker="04 · Status"
              title="Badges, pills, and status labels"
              description="Tone is semantic: success, warning, danger, info, neutral. Status labels use a dot plus text so colour is never the only signal."
            />
            <Card>
              <div className={styles.buttonRow}>
                <Badge tone="success" dot>
                  Success
                </Badge>
                <Badge tone="warning" dot>
                  Warning
                </Badge>
                <Badge tone="danger" dot>
                  Danger
                </Badge>
                <Badge tone="info" dot>
                  Info
                </Badge>
                <Badge tone="neutral" dot>
                  Neutral
                </Badge>
                <Badge tone="dark" dot>
                  Dark
                </Badge>
              </div>
              <div className={styles.buttonRow} style={{ marginTop: 14 }}>
                <Badge variant="tag">Tag</Badge>
                <Badge variant="tag" tone="info">
                  Tag info
                </Badge>
                <Badge variant="status" tone="success" dot>
                  status / ok
                </Badge>
                <Badge variant="status" tone="danger" dot>
                  status / blocked
                </Badge>
                <Badge size="lg" tone="neutral">
                  Large pill
                </Badge>
                <Badge outline tone="neutral">
                  Outline
                </Badge>
              </div>
            </Card>
          </section>

          <section>
            <SectionHeader
              kicker="05 · Forms"
              title="Fields, hints, and inline errors"
              description="Labels are always visible. Hints and errors are wired with aria-describedby; errors use role=alert."
            />
            <Grid columns={2}>
              <Card>
                <CardHeader title="Standard fields" kicker="Input primitives" />
                <div className="stack stack--4">
                  <TextField
                    label="Display name"
                    placeholder="e.g. Falcon reviewer"
                    hint="Shown on reviews and evidence records in later phases."
                  />
                  <TextField
                    label="Email"
                    type="email"
                    defaultValue="not-an-email"
                    error="Enter a valid email address."
                    hint="This is a visual demonstration only; no form is submitted."
                  />
                  <SelectField label="Preferred view" defaultValue="grid" hint="Layout preference is not persisted in the foundation.">
                    <option value="grid">Grid</option>
                    <option value="table">Table</option>
                  </SelectField>
                </div>
              </Card>

              <Card>
                <CardHeader title="Long-form and choices" kicker="Composite fields" />
                <div className="stack stack--4">
                  <TextareaField
                    label="Requirement"
                    placeholder="Describe the job the product must do…"
                    hint="Natural-language search arrives in Phase 6."
                  />
                  <CheckboxField
                    label="Send me product-truth updates"
                    hint="Notification delivery is out of scope for the foundation."
                  />
                  <TextField label="Disabled field" defaultValue="Read only" disabled />
                </div>
              </Card>
            </Grid>
          </section>

          <section>
            <SectionHeader
              kicker="06 · Surfaces"
              title="Cards and panels"
              description="Cards hold one idea. Headers carry a kicker, title, and optional action; footers separate secondary actions."
            />
            <Grid columns={3}>
              <Card>
                <CardHeader
                  kicker="Default"
                  title="Evidence before purchase"
                  description="A standard surface with a hairline border and a very light shadow."
                  action={<Badge tone="info">Card</Badge>}
                />
                <p className="text-sm muted">
                  Product truth, compatibility, and decision surfaces will reuse this container.
                </p>
                <CardFooter>
                  <span className="text-xs dim">Footer metadata</span>
                  <Button variant="ghost" size="sm" iconRight={<Icon name="arrow-right" size={14} />}>
                    Open
                  </Button>
                </CardFooter>
              </Card>

              <Card variant="soft">
                <CardHeader
                  kicker="Soft"
                  title="A quieter surface"
                  description="Used for supporting context that should not compete with the primary card."
                />
                <p className="text-sm muted">
                  Soft cards remove the border and shadow, relying on the surface-2 fill.
                </p>
              </Card>

              <Card variant="dark">
                <CardHeader
                  kicker="Dark"
                  title="High-contrast summary"
                  description="Reserved for compact summaries and the mobile dock language."
                />
                <p className="text-sm" style={{ color: '#d4d4d8' }}>
                  Dark surfaces use the same spacing and type scale as light surfaces.
                </p>
              </Card>
            </Grid>
          </section>

          <section>
            <SectionHeader
              kicker="07 · Tables"
              title="Data tables"
              description="Tables scroll horizontally on narrow screens and always keep their caption and header row."
            />
            <DataTable
              columns={demoColumns}
              rows={demoRows}
              rowKey={(row) => row.id}
              caption="Sample rows — not product data. The table is a design-system demonstration."
            />
          </section>

          <section>
            <SectionHeader
              kicker="08 · States"
              title="Loading, empty, and error"
              description="Every async surface must handle all five states: loading, success, empty, error, and retry."
            />
            <Grid columns={2}>
              <div className="stack stack--4">
                <LoadingState label="Loading the next surface…" description="Skeleton and spinner share the same rhythm." />
                <Card>
                  <div className="stack stack--3">
                    <Skeleton width="42%" height={18} />
                    <Skeleton width="100%" height={12} />
                    <Skeleton width="88%" height={12} />
                    <Skeleton width="64%" height={12} />
                  </div>
                </Card>
                <EmptyState
                  icon="search"
                  title="No results yet"
                  description="An empty state explains what happened and offers a recovery path. This one is a design-system example."
                  action={
                    <Button variant="secondary" size="sm" iconLeft={<Icon name="refresh" size={14} />}>
                      Clear filters
                    </Button>
                  }
                />
              </div>

              <div className="stack stack--4">
                <ErrorState
                  error={syntheticError}
                  title="Not ready — expected at this stage"
                  description="This is a synthetic ApiError used to demonstrate the failure state. It is not a live request."
                  onRetry={() => undefined}
                  retryLabel="Retry (demo)"
                />
                <Callout tone="info" title="Info callout">
                  Use callouts for context that changes how the page should be read.
                </Callout>
                <Callout tone="success" title="Success callout">
                  The request completed and the response passed validation.
                </Callout>
                <Callout tone="warning" title="Warning callout">
                  A required platform decision is still pending.
                </Callout>
                <Callout tone="danger" title="Danger callout">
                  The action could not be completed; the page remains usable.
                </Callout>
              </div>
            </Grid>
          </section>

          <section>
            <SectionHeader
              kicker="09 · Overlays and navigation"
              title="Dialog, tabs, and route links"
              description="The dialog traps focus, closes on Escape, locks body scroll, and restores focus to the trigger."
            />
            <Grid columns={2}>
              <Card>
                <CardHeader
                  kicker="Overlay"
                  title="Modal dialog"
                  description="A focus-trapped surface for confirmations and short forms."
                />
                <Button iconLeft={<Icon name="layers" size={15} />} onClick={() => setDialogOpen(true)}>
                  Open dialog
                </Button>
              </Card>

              <Card>
                <CardHeader
                  kicker="Tabs"
                  title="Route-backed tabs"
                  description="Tab links are real routes and set aria-current through NavLink."
                />
                <TabLinks
                  ariaLabel="Foundation sections"
                  items={[
                    { to: '/design-system', label: 'Design system' },
                    { to: '/diagnostics', label: 'Diagnostics' },
                  ]}
                />
                <p className="text-xs dim" style={{ marginTop: 12, marginBottom: 0 }}>
                  Use route tabs for peer surfaces; use in-page anchors for long documentation.
                </p>
              </Card>
            </Grid>
          </section>

          <section>
            <SectionHeader
              kicker="10 · Metrics and icons"
              title="Stats and the icon registry"
              description="Stats are display-only until real backend data exists. The icon set is a typed registry, not ad-hoc SVG."
            />
            <StatGrid>
              <Stat label="Registered routes" value="51" sub="Product surface" />
              <Stat label="Backend projects" value="4" sub="Clean boundaries" />
              <Stat label="Design tokens" value="40+" sub="CSS custom properties" />
              <Stat label="Accessible names" value="100%" sub="Icon-only controls" />
            </StatGrid>

            <Card className="mt-6">
              <CardHeader kicker="Icon registry" title="Typed SVG icons" description="Names are checked by TypeScript; stroke and sizing are shared." />
              <div className={styles.iconGrid}>
                {iconNames.map((name) => (
                  <div className={styles.iconCell} key={name}>
                    <Icon name={name} size={19} />
                    <span>{name}</span>
                  </div>
                ))}
              </div>
            </Card>
          </section>
        </div>
      </Container>

      <PageSection tight>
        <Container>
          <Callout tone="warning" title="What this page is not">
            This is a component reference, not the shop. Working catalogue, decision, ownership and
            marketplace flows live under the primary navigation and use real backend contracts.
            Payment steps remain simulated and never collect card data here.
          </Callout>
        </Container>
      </PageSection>

      <Dialog
        open={dialogOpen}
        onClose={() => setDialogOpen(false)}
        title="Dialog demonstration"
        description="Focus is trapped inside this panel. Press Escape or use the close control to return focus to the trigger."
        footer={
          <>
            <Button variant="secondary" onClick={() => setDialogOpen(false)}>
              Cancel
            </Button>
            <Button onClick={() => setDialogOpen(false)}>Acknowledge</Button>
          </>
        }
      >
        <div className={styles.dialogForm}>
          <TextField
            label="Example field"
            placeholder="Type something"
            hint="Nothing is saved. This is an interaction demonstration."
          />
          <Callout tone="info" title="Focus management">
            The first focusable element receives focus on open, and the trigger receives focus again
            on close.
          </Callout>
        </div>
      </Dialog>
    </>
  );
}
