import { useMemo } from "react";
import {
  Badge,
  ErrorState,
  LoadingState,
  SectionHeader,
} from "../../components/ui";
import { useApiResource } from "../../hooks/useApiResource";
import {
  evaluateCompatibility,
  getCompatibilityAssertions,
  type CompatibilityVerdict,
} from "../../lib/api/techwise";
import styles from "./compatibility.module.css";

export interface CompatibilityProductRef {
  productId: string;
  name: string;
  brand: string;
}

function toneFor(outcome: string): "success" | "danger" | "warning" | "info" {
  switch (outcome) {
    case "Compatible":
      return "success";
    case "Incompatible":
      return "danger";
    case "Conditional":
      return "warning";
    default:
      return "info";
  }
}

/** Shared badge so every surface labels a non-applicable category the same honest way. */
export function CompatibilityOutcomeBadge({
  verdict,
}: {
  verdict: CompatibilityVerdict;
}) {
  return (
    <Badge tone={toneFor(verdict.outcome)}>
      {verdict.isNotApplicable ? "Not applicable" : verdict.outcome}
    </Badge>
  );
}

/** A normal informational message, not an error and not an "unknown" assertion. */
export function CompatibilityNotApplicableNotice() {
  return (
    <p className="text-sm" role="status">
      Compatibility is not applicable to this category. It is only evaluated for
      categories that declare compatibility support; this is not an unknown
      result and must not be read as compatible or incompatible.
    </p>
  );
}

function Direction({ verdict }: { verdict: CompatibilityVerdict }) {
  return (
    <span>
      {verdict.subjectProductName} <span aria-hidden="true">→</span>{" "}
      {verdict.targetProductName}
    </span>
  );
}

function Conditions({ verdict }: { verdict: CompatibilityVerdict }) {
  if (verdict.conditions.length === 0) {
    return <span className="text-xs dim">{verdict.explanation}</span>;
  }

  return (
    <ul className={styles.conditions}>
      {verdict.conditions.map((condition) => (
        <li key={condition} className="text-xs dim">
          {condition}
        </li>
      ))}
    </ul>
  );
}

/** Pairwise, directional verdicts for every ordered pair in a comparison. */
export function CompatibilityMatrix({
  products,
}: {
  products: CompatibilityProductRef[];
}) {
  const pairs = useMemo(
    () =>
      products.flatMap((subject) =>
        products
          .filter((target) => target.productId !== subject.productId)
          .map((target) => ({ subject, target })),
      ),
    [products],
  );
  const key = pairs
    .map((pair) => `${pair.subject.productId}>${pair.target.productId}`)
    .join("|");

  const verdicts = useApiResource(
    (signal) =>
      Promise.all(
        pairs.map((pair) =>
          evaluateCompatibility(
            pair.subject.productId,
            pair.target.productId,
            undefined,
            signal,
          ),
        ),
      ),
    { enabled: pairs.length > 0, key },
  );

  if (pairs.length < 2) {
    return null;
  }

  return (
    <div className={styles.wrap}>
      <SectionHeader
        kicker="Directional evidence"
        title="Compatibility between these products"
        description="Every row is a stored assertion for that exact direction. Unknown means no assertion exists."
      />
      {verdicts.isLoading ? <LoadingState label="Evaluating pairs…" /> : null}
      {verdicts.error ? (
        <ErrorState
          error={verdicts.error}
          onRetry={() => void verdicts.reload()}
        />
      ) : null}
      {verdicts.data ? (
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th scope="col">Direction</th>
                <th scope="col">Relationship</th>
                <th scope="col">Outcome</th>
                <th scope="col">Conditions / explanation</th>
              </tr>
            </thead>
            <tbody>
              {verdicts.data.map((verdict, index) => (
                <tr
                  key={`${verdict.subjectProductId}-${verdict.targetProductId}-${index}`}
                >
                  <td>
                    <Direction verdict={verdict} />
                  </td>
                  <td>{verdict.relationshipType}</td>
                  <td>
                    <CompatibilityOutcomeBadge verdict={verdict} />
                  </td>
                  <td>
                    <Conditions verdict={verdict} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
    </div>
  );
}

/** Stored compatibility rows involving one product, with direction preserved. */
export function ProductCompatibilityPanel({
  productId,
  supportsCompatibility = true,
}: {
  productId: string;
  supportsCompatibility?: boolean;
}) {
  const assertions = useApiResource(
    (signal) => getCompatibilityAssertions(productId, signal),
    {
      enabled: Boolean(productId) && supportsCompatibility,
      key: `${productId}|${supportsCompatibility}`,
    },
  );

  if (!supportsCompatibility) {
    return (
      <div className={styles.wrap}>
        <SectionHeader
          kicker="Not applicable"
          title="Compatibility"
          description="This category does not declare compatibility support."
        />
        <CompatibilityNotApplicableNotice />
      </div>
    );
  }

  return (
    <div className={styles.wrap} style={{ display: "none" }}>
      <SectionHeader
        kicker={`${assertions.data?.length ?? 0} recorded`}
        title="Compatibility assertions"
        description="Only recorded directions are shown. Absence is Unknown, never incompatible."
      />
      {assertions.isLoading ? (
        <LoadingState label="Loading compatibility…" />
      ) : null}
      {assertions.error ? (
        <ErrorState
          error={assertions.error}
          onRetry={() => void assertions.reload()}
        />
      ) : null}
      {assertions.data?.length === 0 ? (
        <p className="text-sm dim">
          No compatibility assertion has been recorded for this product.
        </p>
      ) : null}
      {assertions.data?.map((verdict, index) => (
        <div
          className={styles.item}
          key={`${verdict.subjectProductId}-${verdict.targetProductId}-${index}`}
        >
          <div className={styles.itemHead}>
            <Direction verdict={verdict} />
            <CompatibilityOutcomeBadge verdict={verdict} />
          </div>
          <p className="text-xs dim">{verdict.relationshipType}</p>
          <Conditions verdict={verdict} />
        </div>
      ))}
    </div>
  );
}
