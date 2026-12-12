import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CheckboxField,
  Container,
  Dialog,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  SelectField,
  TextField,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { AuthGate } from '../features/techwise/components';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { isApiError } from '../lib/api/errors';
import {
  deleteSavedComparison,
  formatMoney,
  getCategories,
  getDecisionHistory,
  getDecisionHistoryDetail,
  getSavedComparisons,
  getUserPreferences,
  renameSavedComparison,
  updateUserPreferences,
  type CategorySummary,
  type DecisionHistoryDetail,
  type FilterPreset,
  type SavedComparisonSummary,
  type UserPreferencesView,
} from '../lib/api/techwise';

const currencyOptions = ['EGP', 'USD', 'EUR', 'GBP', 'SAR', 'AED'];

function formatDateTime(value: string): string {
  return new Date(value).toLocaleString(undefined, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

interface PresetDraft {
  categoryCode: string;
  query: string;
}

/**
 * Editable copy of the stored preference document. The component is remounted with
 * <c>key={preferences.updatedAt}</c>, so its local drafts start from exactly what the backend
 * returned after each save instead of being patched inside an effect.
 */
function PreferencesForm({
  preferences,
  categories,
  onSaved,
}: {
  preferences: UserPreferencesView;
  categories: CategorySummary[];
  onSaved: () => Promise<void>;
}) {
  const [defaultCategory, setDefaultCategory] = useState(preferences.defaultCategoryCode ?? '');
  const [currency, setCurrency] = useState(preferences.preferredCurrencyCode ?? '');
  const [theme, setTheme] = useState(preferences.theme);
  const [locale, setLocale] = useState(preferences.locale ?? '');
  const [emailNotifications, setEmailNotifications] = useState(preferences.emailNotificationsEnabled);
  const [presets, setPresets] = useState<PresetDraft[]>(
    preferences.filterPresets.map((preset) => ({ ...preset })),
  );
  const [saving, setSaving] = useState(false);
  const [errors, setErrors] = useState<Record<string, string[]>>({});
  const [message, setMessage] = useState<{ tone: 'good' | 'error'; text: string } | null>(null);

  const updatePreset = (index: number, patch: Partial<PresetDraft>) => {
    setPresets((current) =>
      current.map((preset, position) => (position === index ? { ...preset, ...patch } : preset)),
    );
  };

  const save = async () => {
    setSaving(true);
    setErrors({});
    setMessage(null);

    try {
      await updateUserPreferences({
        defaultCategoryCode: defaultCategory || null,
        preferredCurrencyCode: currency || null,
        theme,
        locale: locale.trim() || null,
        emailNotificationsEnabled: emailNotifications,
        filterPresets: presets
          .map((preset) => ({ categoryCode: preset.categoryCode, query: preset.query.trim() }))
          .filter((preset): preset is FilterPreset => preset.categoryCode !== '' && preset.query !== ''),
      });

      setMessage({
        tone: 'good',
        text: 'Preferences saved. The catalogue uses them the next time you open it without filters.',
      });
      await onSaved();
    } catch (error) {
      if (isApiError(error) && error.fieldErrors) {
        setErrors(error.fieldErrors);
      }

      setMessage({
        tone: 'error',
        text: isApiError(error) ? error.userMessage : 'Preferences could not be saved.',
      });
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className={styles.stack}>
      <div className={styles.twoCol}>
        <SelectField
          label="Default category"
          hint="Applied on /hardware when you arrive without a category."
          value={defaultCategory}
          onChange={(event) => setDefaultCategory(event.target.value)}
        >
          <option value="">No default</option>
          {categories.map((category) => (
            <option key={category.categoryCode} value={category.categoryCode}>
              {category.name}
            </option>
          ))}
        </SelectField>

        <SelectField
          label="Preferred currency"
          hint="Applied as a currency filter. Prices are never converted; products recorded in another currency are hidden by the filter."
          value={currency}
          onChange={(event) => setCurrency(event.target.value)}
        >
          <option value="">Any recorded currency</option>
          {currencyOptions.map((code) => (
            <option key={code} value={code}>
              {code}
            </option>
          ))}
        </SelectField>

        <SelectField
          label="Theme"
          hint="This build renders the light theme only. “System” records your intent honestly without pretending a dark theme exists."
          value={theme}
          onChange={(event) => setTheme(event.target.value)}
        >
          <option value="light">Light</option>
          <option value="system">Follow system</option>
        </SelectField>

        <TextField
          label="Locale"
          hint="A BCP 47 tag such as en-GB. Leave empty to use the browser default."
          value={locale}
          onChange={(event) => setLocale(event.target.value)}
          maxLength={24}
          placeholder="en-GB"
        />
      </div>

      <CheckboxField
        label="Email notifications"
        hint="Stored with your account. Phase 7 wires the delivery channel; until then nothing is sent."
        checked={emailNotifications}
        onChange={(event) => setEmailNotifications(event.target.checked)}
      />

      <div>
        <p
          className="text-xs dim"
          style={{ fontWeight: 700, textTransform: 'uppercase', letterSpacing: '0.04em' }}
        >
          Saved filter presets
        </p>
        <p className="text-xs dim">
          One preset per category. The raw query is re-applied unchanged (for example
          <code> brand=Lenovo&amp;attr=ram_gb:min:16</code>). It is never re-interpreted as prose.
        </p>

        {presets.map((preset, index) => (
          <div key={`preset-${index}`} className={styles.inlineForm} style={{ marginTop: 10 }}>
            <SelectField
              label={index === 0 ? 'Category' : ' '}
              value={preset.categoryCode}
              onChange={(event) => updatePreset(index, { categoryCode: event.target.value })}
              containerClassName={styles.field}
            >
              <option value="">Choose…</option>
              {categories.map((category) => (
                <option key={category.categoryCode} value={category.categoryCode}>
                  {category.name}
                </option>
              ))}
            </SelectField>
            <TextField
              label={index === 0 ? 'Query' : ' '}
              value={preset.query}
              onChange={(event) => updatePreset(index, { query: event.target.value })}
              placeholder="brand=Lenovo&attr=ram_gb:min:16"
              maxLength={1000}
              containerClassName={styles.field}
            />
            <Button
              size="sm"
              variant="ghost"
              onClick={() => setPresets((current) => current.filter((_, position) => position !== index))}
            >
              Remove
            </Button>
          </div>
        ))}

        <Button
          size="sm"
          variant="secondary"
          iconLeft={<Icon name="plus" size={13} />}
          disabled={presets.length >= 10}
          onClick={() => setPresets((current) => [...current, { categoryCode: defaultCategory, query: '' }])}
        >
          Add preset
        </Button>
      </div>

      {message ? (
        <p className={styles.note} data-tone={message.tone === 'good' ? undefined : 'warn'}>
          {message.text}
        </p>
      ) : null}

      {Object.keys(errors).length > 0 ? (
        <ul className={styles.optionReasons} role="alert">
          {Object.entries(errors).flatMap(([field, messages]) =>
            messages.map((text) => <li key={`${field}-${text}`}>{text}</li>),
          )}
        </ul>
      ) : null}

      <div className={styles.inlineForm}>
        <Button loading={saving} onClick={() => void save()}>
          Save preferences
        </Button>
      </div>
    </div>
  );
}

function SavedComparisonRow({
  comparison,
  busy,
  onRename,
  onDelete,
}: {
  comparison: SavedComparisonSummary;
  busy: boolean;
  onRename: (next: string) => Promise<void>;
  onDelete: () => void;
}) {
  const [name, setName] = useState(comparison.name);
  const trimmed = name.trim();

  return (
    <li className={styles.optionRow}>
      <div className={styles.optionHead}>
        <div>
          <strong>{comparison.name}</strong>
          <p className="text-xs dim">
            {comparison.products.map((product) => `${product.brand} ${product.name}`).join(' · ')}
          </p>
          <p className="text-xs dim">Saved {formatDateTime(comparison.createdAt)}</p>
        </div>
        <Badge tone="neutral">{comparison.products.length} products</Badge>
      </div>

      <div className={styles.inlineForm}>
        <label className={styles.field} style={{ minWidth: 220 }}>
          Rename
          <input
            value={name}
            onChange={(event) => setName(event.target.value)}
            maxLength={200}
            aria-label={`Rename ${comparison.name}`}
          />
        </label>
        <Button
          size="sm"
          variant="secondary"
          loading={busy}
          onClick={() => void onRename(trimmed)}
          disabled={trimmed === '' || trimmed === comparison.name}
        >
          Save name
        </Button>
        <Link
          className="text-link"
          to={`/compare?ids=${comparison.products.map((product) => product.productId).join(',')}`}
        >
          Open
        </Link>
        <Button size="sm" variant="ghost" onClick={onDelete} disabled={busy}>
          Delete
        </Button>
      </div>
    </li>
  );
}

/**
 * Signed-in account surface for the three Phase 6 features: saved comparisons, stored preferences,
 * and past decision sessions. Every value shown here was written by the backend for this user; the
 * page never invents a preference or a recommendation.
 */
export function AccountPage() {
  useDocumentTitle('Your account');
  const { session } = useSession();
  const enabled = Boolean(session);
  const sessionKey = session?.user.userId ?? '';

  const categories = useApiResource((signal) => getCategories(signal), { enabled, key: sessionKey });
  const preferences = useApiResource((signal) => getUserPreferences(signal), { enabled, key: sessionKey });
  const saved = useApiResource((signal) => getSavedComparisons(signal), { enabled, key: sessionKey });
  const history = useApiResource((signal) => getDecisionHistory(signal), { enabled, key: sessionKey });

  const [busyComparisonId, setBusyComparisonId] = useState<string | null>(null);
  const [pendingDelete, setPendingDelete] = useState<SavedComparisonSummary | null>(null);
  const [savedMessage, setSavedMessage] = useState<{ tone: 'good' | 'error'; text: string } | null>(null);

  const [openDecisionId, setOpenDecisionId] = useState<string | null>(null);
  const decisionDetail = useApiResource(
    (signal) =>
      openDecisionId
        ? getDecisionHistoryDetail(openDecisionId, signal)
        : Promise.resolve(null as DecisionHistoryDetail | null),
    { enabled, key: openDecisionId ?? 'none' },
  );

  const savedComparisons = saved.data ?? [];
  const decisions = history.data ?? [];

  const renameComparison = async (comparison: SavedComparisonSummary, nextName: string) => {
    setBusyComparisonId(comparison.savedComparisonId);
    setSavedMessage(null);

    try {
      await renameSavedComparison(comparison.savedComparisonId, nextName);
      setSavedMessage({ tone: 'good', text: `Renamed to “${nextName}”.` });
      await saved.reload();
    } catch (error) {
      setSavedMessage({
        tone: 'error',
        text: isApiError(error) ? error.userMessage : 'The comparison could not be renamed.',
      });
    } finally {
      setBusyComparisonId(null);
    }
  };

  const confirmDelete = async () => {
    if (!pendingDelete) {
      return;
    }

    const target = pendingDelete;
    setPendingDelete(null);
    setBusyComparisonId(target.savedComparisonId);
    setSavedMessage(null);

    try {
      await deleteSavedComparison(target.savedComparisonId);
      setSavedMessage({ tone: 'good', text: `Deleted “${target.name}”.` });
      await saved.reload();
    } catch (error) {
      setSavedMessage({
        tone: 'error',
        text: isApiError(error) ? error.userMessage : 'The comparison could not be deleted.',
      });
    } finally {
      setBusyComparisonId(null);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Account"
        title="Saved work and preferences"
        lede="Saved comparisons, stored preferences and past recommendations belong to your account. Ownership is checked by the backend on every read and write; another account cannot open them."
      />

      <Container>
        <AuthGate
          signedIn={enabled}
          title="Sign in to open your account"
          description="Saved comparisons, preferences and decision history are stored per account."
        >
          {/* -------------------------------------------------- saved comparisons */}
          <section className={styles.stack} aria-labelledby="saved-comparisons-heading">
            <Card>
              <CardHeader
                kicker="Saved comparisons"
                title="Your shortlists"
                description="A saved comparison stores which products you were weighing. Open it to rebuild the matrix from current recorded facts."
                action={
                  <Link className="text-link" to="/compare">
                    Open Compare
                  </Link>
                }
              />

              {saved.isLoading ? <LoadingState label="Loading saved comparisons…" /> : null}
              {saved.error ? <ErrorState error={saved.error} onRetry={() => void saved.reload()} /> : null}
              {savedMessage ? (
                <p className={styles.note} data-tone={savedMessage.tone === 'good' ? undefined : 'warn'}>
                  {savedMessage.text}
                </p>
              ) : null}

              {saved.data && savedComparisons.length === 0 ? (
                <EmptyState
                  icon="columns"
                  title="No saved comparisons yet"
                  description="Select two to four products in Compare, then choose Save comparison. Anonymous comparisons stay in the browser and are never silently uploaded."
                  action={
                    <Link className="text-link" to="/compare">
                      Go to Compare
                    </Link>
                  }
                />
              ) : null}

              {savedComparisons.length > 0 ? (
                <ul className={styles.list}>
                  {savedComparisons.map((comparison) => (
                    <SavedComparisonRow
                      key={comparison.savedComparisonId}
                      comparison={comparison}
                      busy={busyComparisonId === comparison.savedComparisonId}
                      onRename={(next) => renameComparison(comparison, next)}
                      onDelete={() => setPendingDelete(comparison)}
                    />
                  ))}
                </ul>
              ) : null}
            </Card>
          </section>

          {/* ---------------------------------------------------------- preferences */}
          <section className={styles.stack} aria-labelledby="preferences-heading">
            <Card>
              <CardHeader
                kicker="Preferences"
                title="Defaults that follow your account"
                description="Preferences are stored on the server. The catalogue applies them when you open it without an explicit category or filter."
              />

              {preferences.isLoading ? <LoadingState label="Loading preferences…" /> : null}
              {preferences.error ? (
                <ErrorState error={preferences.error} onRetry={() => void preferences.reload()} />
              ) : null}

              {preferences.data ? (
                <PreferencesForm
                  key={`${preferences.data.updatedAt}-${preferences.data.filterPresets.length}`}
                  preferences={preferences.data}
                  categories={categories.data ?? []}
                  onSaved={() => preferences.reload()}
                />
              ) : null}
            </Card>
          </section>

          {/* ------------------------------------------------------- decision history */}
          <section className={styles.stack} aria-labelledby="decision-history-heading">
            <Card>
              <CardHeader
                kicker="Past recommendations"
                title="Help me choose sessions"
                description="Every decision run is stored with its candidates, score and explanation, so a past recommendation can be reopened instead of retyped."
                action={
                  <Link className="text-link" to="/compare">
                    Start a new comparison
                  </Link>
                }
              />

              {history.isLoading ? <LoadingState label="Loading decision history…" /> : null}
              {history.error ? <ErrorState error={history.error} onRetry={() => void history.reload()} /> : null}

              {history.data && decisions.length === 0 ? (
                <EmptyState
                  icon="sparkles"
                  title="No decision sessions yet"
                  description="Open Compare, select at least two products and use Help me choose. The run is stored for this account."
                />
              ) : null}

              {decisions.length > 0 ? (
                <ul className={styles.list}>
                  {decisions.map((decision) => (
                    <li key={decision.decisionRequestId} className={styles.optionRow}>
                      <div className={styles.optionHead}>
                        <div>
                          <strong>{decision.recommendedProductName ?? 'No recommendation recorded'}</strong>
                          <p className="text-xs dim">
                            {decision.intentText ?? 'No prompt recorded'} · {decision.candidateCount} candidates
                            {decision.topScore !== null ? ` · top score ${decision.topScore.toFixed(3)}` : ''}
                          </p>
                          <p className="text-xs dim">
                            {formatDateTime(decision.createdAt)}
                            {decision.budgetMaximum !== null
                              ? ` · budget ${formatMoney(decision.budgetMaximum, decision.currencyCode)}`
                              : ''}
                          </p>
                        </div>
                        <Button
                          size="sm"
                          variant="secondary"
                          onClick={() =>
                            setOpenDecisionId((current) =>
                              current === decision.decisionRequestId ? null : decision.decisionRequestId,
                            )
                          }
                        >
                          {openDecisionId === decision.decisionRequestId ? 'Hide' : 'Open'}
                        </Button>
                      </div>

                      {openDecisionId === decision.decisionRequestId ? (
                        <div style={{ marginTop: 12 }}>
                          {decisionDetail.isLoading ? <LoadingState label="Opening decision session…" /> : null}
                          {decisionDetail.error ? (
                            <ErrorState
                              error={decisionDetail.error}
                              onRetry={() => void decisionDetail.reload()}
                            />
                          ) : null}
                          {decisionDetail.data ? (
                            <div className={styles.stack}>
                              <p className="text-xs dim">
                                Rule {decisionDetail.data.ruleCode} · version {decisionDetail.data.ruleVersionLabel}
                              </p>
                              {decisionDetail.data.summary ? (
                                <p className={styles.note}>{decisionDetail.data.summary}</p>
                              ) : null}

                              <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                                <caption className="text-xs dim" style={{ textAlign: 'left', paddingBottom: 6 }}>
                                  Stored ranking with the score breakdown used at the time
                                </caption>
                                <thead>
                                  <tr>
                                    <th scope="col" style={{ textAlign: 'left', padding: '6px 0' }}>Rank</th>
                                    <th scope="col" style={{ textAlign: 'left', padding: '6px 0' }}>Product</th>
                                    <th scope="col" style={{ textAlign: 'right', padding: '6px 0' }}>Score</th>
                                  </tr>
                                </thead>
                                <tbody>
                                  {decisionDetail.data.ranking.map((row) => (
                                    <tr key={row.productId} style={{ borderTop: '1px solid var(--border-subtle)' }}>
                                      <td style={{ padding: '8px 0' }}>{row.rank}</td>
                                      <td style={{ padding: '8px 0' }}>
                                        <Link className="text-link" to={`/product/${row.productId}`}>
                                          {row.name}
                                        </Link>
                                        {row.breakdown.length > 0 ? (
                                          <ul className={styles.optionReasons} style={{ marginTop: 4 }}>
                                            {row.breakdown.map((contribution) => (
                                              <li key={`${row.productId}-${contribution.criterionCode}`}>
                                                {contribution.displayName}: {contribution.contribution.toFixed(3)}
                                                {contribution.note ? ` — ${contribution.note}` : ''}
                                              </li>
                                            ))}
                                          </ul>
                                        ) : null}
                                      </td>
                                      <td style={{ padding: '8px 0', textAlign: 'right' }}>{row.score.toFixed(3)}</td>
                                    </tr>
                                  ))}
                                </tbody>
                              </table>

                              {decisionDetail.data.candidates.some(
                                (candidate) => candidate.productAssetIds.length > 0,
                              ) ? (
                                <p className="text-xs dim">
                                  Owned units considered:{' '}
                                  {decisionDetail.data.candidates
                                    .filter((candidate) => candidate.productAssetIds.length > 0)
                                    .map((candidate) => `${candidate.name} (${candidate.productAssetIds.length})`)
                                    .join(', ')}
                                </p>
                              ) : null}
                            </div>
                          ) : null}
                        </div>
                      ) : null}
                    </li>
                  ))}
                </ul>
              ) : null}
            </Card>
          </section>
        </AuthGate>
      </Container>

      <Dialog
        open={pendingDelete !== null}
        onClose={() => setPendingDelete(null)}
        title="Delete this saved comparison?"
        description={
          pendingDelete
            ? `“${pendingDelete.name}” will be removed from your account. The products themselves are untouched.`
            : undefined
        }
      >
        <div className={styles.inlineForm}>
          <Button variant="ghost" onClick={() => setPendingDelete(null)}>
            Cancel
          </Button>
          <Button onClick={() => void confirmDelete()}>Delete comparison</Button>
        </div>
      </Dialog>
    </>
  );
}
