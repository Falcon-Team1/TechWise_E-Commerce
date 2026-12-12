import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import {
  Badge,
  Button,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
} from "../components/ui";
import { Icon } from "../components/ui/Icon";
import { FactTable, SpecGrid } from "../features/techwise/components";
import { ProductCompatibilityPanel } from "../features/shop/CompatibilityPanel";
import { ProductFitPanel } from "../features/shop/ProductFitPanel";
import { ProductOffersPanel } from "../features/shop/ProductOffersPanel";
import { ProductImage } from "../features/shop/ProductImage";
import { selectPrimaryImage } from "../features/shop/productImageSelection";
import { useCompare } from "../features/shop/compareStore";
import styles from "../features/techwise/techwise.module.css";
import shop from "../features/shop/shop.module.css";
import { useApiResource } from "../hooks/useApiResource";
import { useDocumentTitle } from "../hooks/useDocumentTitle";
import { useSession } from "../hooks/useSession";
import {
  addCartItem,
  formatMoney,
  getMyAssets,
  getProduct,
  getProductReviews,
  getProductTruth,
  submitReview,
} from "../lib/api/techwise";

export function ProductPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const { session } = useSession();
  const compare = useCompare();
  const [adding, setAdding] = useState(false);
  const [cartMessage, setCartMessage] = useState<string | null>(null);
  const [chosenImageUrl, setChosenImageUrl] = useState<string | null>(null);
  const [fitOpen, setFitOpen] = useState(false);

  useDocumentTitle("Product");

  const product = useApiResource((signal) => getProduct(id, signal), {
    key: id,
  });
  const truth = useApiResource((signal) => getProductTruth(id, signal), {
    key: id,
  });
  const reviews = useApiResource((signal) => getProductReviews(id, signal), {
    key: id,
  });

  if (product.isLoading) {
    return (
      <Container>
        <LoadingState label="Loading product…" />
      </Container>
    );
  }

  if (product.error) {
    return (
      <Container>
        <ErrorState
          error={product.error}
          title="This product could not be loaded"
          onRetry={() => void product.reload()}
        />
      </Container>
    );
  }

  if (!product.data) {
    return (
      <Container>
        <EmptyState title="Product not found" />
      </Container>
    );
  }

  const item = product.data;
  const selected = compare.isSelected(item.productId);
  const gallery = (item.images ?? []).filter(
    (image) => image.imageUrl && !image.isIllustrative,
  );
  const primaryImage =
    gallery.find((image) => image.imageUrl === chosenImageUrl) ??
    gallery[0] ??
    selectPrimaryImage(item.images);

  const buy = async () => {
    setCartMessage(null);

    if (!session) {
      navigate("/sign-in");
      return;
    }

    setAdding(true);

    try {
      await addCartItem(item.productId);
      navigate("/cart");
    } catch {
      setCartMessage(
        "This product could not be added to the cart. Please try again.",
      );
    } finally {
      setAdding(false);
    }
  };

  const toggleCompare = () => {
    if (selected) {
      compare.remove(item.productId);
      return;
    }

    const outcome = compare.add({
      productId: item.productId,
      name: item.name,
      brand: item.brand,
      categoryCode: item.categoryCode,
    });

    setCartMessage(
      outcome === "full"
        ? `You can compare up to ${compare.limit} products. Remove one first.`
        : null,
    );
  };

  return (
    <>
      <PageHeader
        eyebrow={`${item.brand} · ${item.categoryName}`}
        title={item.name}
        lede={
          item.description ??
          `${item.brand} ${item.modelNumber} in the ${item.categoryName.toLowerCase()} catalogue.`
        }
        breadcrumbs={[
          { label: "Home", to: "/home" },
          { label: "Shop", to: "/hardware" },
          {
            label: item.categoryName,
            to: `/hardware?category=${encodeURIComponent(item.categoryCode)}`,
          },
          { label: item.name },
        ]}
      />

      <Container>
        <div className={shop.detailGrid}>
          <div className={styles.stack}>
            <ProductImage
              categoryCode={item.categoryCode}
              categoryName={item.categoryName}
              brand={item.brand}
              name={item.name}
              image={primaryImage}
              className={shop.detailMedia}
              showProvenance
            />

            {gallery.length > 1 ? (
              <div
                className={shop.thumbRow}
                role="group"
                aria-label="Product photographs"
              >
                {gallery.map((image) => (
                  <button
                    key={image.imageUrl}
                    type="button"
                    className={`${shop.thumb} ${
                      primaryImage?.imageUrl === image.imageUrl
                        ? shop.thumbActive
                        : ""
                    }`}
                    onClick={() => setChosenImageUrl(image.imageUrl)}
                    aria-pressed={primaryImage?.imageUrl === image.imageUrl}
                    aria-label={`Show photograph: ${image.altText ?? item.name}`}
                  >
                    <img
                      src={image.imageUrl}
                      alt=""
                      loading="lazy"
                      decoding="async"
                    />
                  </button>
                ))}
              </div>
            ) : null}

            <Card>
              <CardHeader
                kicker="Product truth"
                title="Specifications"
                description="Values come from stored product facts. A value that was not verified is flagged instead of being presented as certain."
                action={
                  <Link
                    className="text-link"
                    to={`/product/${item.productId}/truth`}
                  >
                    Provenance <Icon name="arrow-right" size={13} />
                  </Link>
                }
              />
              <SpecGrid specs={item.specifications} />
            </Card>
            <Card>
              <CardHeader
                kicker="Reviews"
                title={
                  item.reviews.averageRating === null
                    ? "No rating yet"
                    : `${item.reviews.averageRating.toFixed(1)} of 5`
                }
                description={
                  item.reviews.count === 0
                    ? "No owner has recorded a review yet."
                    : `${item.reviews.count} review${item.reviews.count === 1 ? "" : "s"} from verified owners · average computed from stored reviews.`
                }
              />
              {reviews.isLoading ? (
                <LoadingState label="Loading reviews…" />
              ) : null}
              {reviews.data && reviews.data.length === 0 ? (
                <div className={shop.reviewEmpty}>
                  <p className={shop.reviewEmptyTitle}>No owner reviews yet</p>
                  <p className={shop.reviewEmptyText}>
                    A rating appears only after a verified owner records a
                    review. Sample or invented review text is never shown here.
                  </p>
                </div>
              ) : null}
              <ReviewComposer
                productId={item.productId}
                onSubmitted={async () => {
                  await Promise.all([reviews.reload(), product.reload()]);
                }}
              />
            </Card>
          </div>

          <aside className={styles.stack}>
            <div className={shop.buyPanel}>
              <div>
                <div className={shop.buyPrice}>
                  {formatMoney(item.referencePrice, item.currencyCode)}
                </div>
                <p className={shop.buyNote}>
                  Reference price recorded in the catalogue, not a live retailer
                  quote.
                </p>
              </div>

              <div className={shop.buyActions}>
                <Button
                  loading={adding}
                  onClick={() => void buy()}
                  iconLeft={<Icon name="wallet" size={16} />}
                >
                  Add to cart
                </Button>
                <Button
                  variant={selected ? "secondary" : "ghost"}
                  onClick={toggleCompare}
                  iconLeft={
                    <Icon name={selected ? "check" : "columns"} size={16} />
                  }
                >
                  {selected ? "In compare" : "Add to compare"}
                </Button>
              </div>

              <Button
                block
                variant="secondary"
                onClick={() => setFitOpen((current) => !current)}
                aria-expanded={fitOpen}
                aria-controls="product-fit"
                iconLeft={<Icon name="sparkles" size={16} />}
              >
                {fitOpen ? "Hide the fit check" : "Is this right for me?"}
              </Button>

              <p className={shop.hintText}>
                Asks a few questions tied to this product. The backend checks
                each answer against recorded facts and shows what fits, what
                does not, and what the source does not say.
              </p>

              {cartMessage ? (
                <p className={shop.errorText} role="status">
                  {cartMessage}
                </p>
              ) : null}

              <div className={shop.trustRow}>
                <Badge
                  tone={
                    item.facts.length > 0 &&
                    item.facts.every((fact) => fact.isDemoData)
                      ? "warning"
                      : "success"
                  }
                  dot
                >
                  {item.facts.length > 0 &&
                  item.facts.every((fact) => fact.isDemoData)
                    ? "Demo dataset facts"
                    : "Source recorded per fact"}
                </Badge>
                {item.reviews.count > 0 ? (
                  <Badge tone="neutral">
                    {item.reviews.count} owner reviews
                  </Badge>
                ) : null}
              </div>

              <ul className={styles.list}>
                <li>
                  <span className="text-xs dim">Brand</span>
                  <br />
                  {item.brand}
                </li>
                <li>
                  <span className="text-xs dim">Model</span>
                  <br />
                  {item.modelNumber}
                </li>
                <li>
                  <span className="text-xs dim">Category</span>
                  <br />
                  {item.categoryName}
                </li>
              </ul>
            </div>

            <ProductOffersPanel productId={item.productId} />

            <ProductFitPanel
              key={item.productId}
              id="product-fit"
              productId={item.productId}
              open={fitOpen}
              onOpenChange={setFitOpen}
            />

            <Card>
              <CardHeader
                kicker="Data quality"
                title={truth.data?.dataQualityNotice ?? "Loading notice…"}
              />
              {item.conflicts.length > 0 ? (
                <ul className={styles.list}>
                  {item.conflicts.map((conflict) => {
                    const subject = item.facts.find(
                      (fact) => fact.productFactId === conflict.productFactId,
                    );

                    return (
                      <li
                        key={conflict.informationConflictId}
                        className={styles.optionRow}
                      >
                        <div className={styles.optionHead}>
                          <span>
                            {subject?.displayName ??
                              subject?.factName ??
                              conflict.otherFactName}
                          </span>
                          <Badge
                            tone={
                              conflict.resolutionStatusCode
                                ? "success"
                                : "warning"
                            }
                          >
                            {conflict.resolutionStatusCode ?? "Unresolved"}
                          </Badge>
                        </div>
                        <p className="text-xs dim">
                          Recorded: {subject?.value ?? "—"} · Conflicting:{" "}
                          {conflict.otherValue ?? "—"}
                        </p>
                      </li>
                    );
                  })}
                </ul>
              ) : (
                <p className="text-sm dim">
                  No conflicting fact pairs are recorded for this product.
                </p>
              )}
            </Card>
          </aside>
        </div>
      </Container>

      <PageSection style={{ display: "none" }}>
        <Container>
          <SectionHeader
            kicker="Evidence"
            title="Where these facts come from"
            description="Every fact records who produced it and how it was verified. Seller-reported claims are never mixed with platform confidence."
          />
          {truth.data ? (
            <FactTable facts={truth.data.facts} />
          ) : (
            <LoadingState label="Loading provenance…" />
          )}
        </Container>
      </PageSection>

      {reviews.data && reviews.data.length > 0 ? (
        <PageSection tight>
          <Container>
            <SectionHeader
              kicker="Owner reviews"
              title="What owners recorded"
              description={`${item.reviews.count} review${item.reviews.count === 1 ? "" : "s"}${
                item.reviews.averageRating === null
                  ? ""
                  : ` · ${item.reviews.averageRating.toFixed(1)} of 5 average from stored reviews`
              }. Only owners of this product can record one.`}
            />
            <ul className={shop.reviewList}>
              {reviews.data.map((review) => (
                <li key={review.reviewId} className={shop.reviewItem}>
                  <div className={shop.reviewHead}>
                    <div>
                      <p className={shop.reviewTitle}>
                        {review.title ?? "Owner review"}
                      </p>
                      <p className={shop.reviewMeta}>
                        <span className={shop.reviewStars} aria-hidden="true">
                          {"★".repeat(review.rating)}
                          {"☆".repeat(Math.max(0, 5 - review.rating))}
                        </span>
                        <span>{review.rating} of 5</span>
                      </p>
                    </div>
                    {review.isVerifiedOwnership ? (
                      <Badge tone="success">Verified owner</Badge>
                    ) : (
                      <Badge tone="warning">Unverified</Badge>
                    )}
                  </div>
                  <p className={shop.reviewBody}>{review.body}</p>
                  <p className={shop.reviewAuthor}>
                    <b>{review.authorDisplayName}</b>
                    <span aria-hidden="true">·</span>
                    <time dateTime={review.createdAt}>
                      {new Date(review.createdAt).toLocaleDateString()}
                    </time>
                  </p>

                  
                  <span className="text-xs dim" aria-label={`Rated ${review.rating} of 5`}>
  <span className={styles.reviewStars}>
    {'★'.repeat(review.rating)}
    {'☆'.repeat(Math.max(0, 5 - review.rating))}
  </span>
  {' '}· {review.rating} of 5
</span>
                  <p className="text-sm">{review.body}</p>
                  <span className="text-xs dim">
                    {review.authorDisplayName} · {new Date(review.createdAt).toLocaleDateString()}
                  </span>
                </li>
              ))}
            </ul>
          </Container>
        </PageSection>
      ) : null}

      <PageSection>
        <Container>
          <ProductCompatibilityPanel
            productId={item.productId}
            supportsCompatibility={
              item.capabilities?.supportsCompatibility ?? true
            }
          />
        </Container>
      </PageSection>

      <PageSection tight>
        <Container>
          <SectionHeader
            kicker="Next"
            title="Continue the journey"
            description="Ownership, resale, and second-life purchase all attach to this product."
          />
          <div className={styles.grid3}>
            <Card>
              <CardHeader
                kicker="Own"
                title="Register an owned asset"
                description="Create the asset that ownership, usage and resale attach to."
                action={
                  <Link className="text-link" to="/own">
                    My products
                  </Link>
                }
              />
            </Card>
            <Card>
              <CardHeader
                kicker="Resell"
                title="List a second life"
                description="Only the current owner can list, and eligibility is assessed by the platform."
                action={
                  <Link className="text-link" to="/sell/manage">
                    Sell
                  </Link>
                }
              />
            </Card>
            <Card>
              <CardHeader
                kicker="Second life"
                title="Buy a used asset"
                description="Ownership moves; the product identity and first acquisition date stay."
                action={
                  <Link className="text-link" to="/market">
                    Market
                  </Link>
                }
              />
            </Card>
          </div>
        </Container>
      </PageSection>
    </>
  );
}

/**
 * Review submission is owner-gated by the backend. The form only offers assets the signed-in user
 * actually owns; the server re-checks the ownership period and rejects anything else.
 */
function ReviewComposer({
  productId,
  onSubmitted,
}: {
  productId: string;
  onSubmitted: () => Promise<void>;
}) {
  const { session } = useSession();
  const owned = useApiResource((signal) => getMyAssets(signal), {
    enabled: Boolean(session),
    key: `${session?.user.userId ?? ""}:${productId}`,
  });
  const [assetId, setAssetId] = useState("");
  const [rating, setRating] = useState("5");
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState<{
    tone: "good" | "error";
    text: string;
  } | null>(null);

  if (!session) {
    return (
      <p className="text-sm dim" style={{ marginTop: 12 }}>
        <Link className="text-link" to="/sign-in">
          Sign in
        </Link>{" "}
        to record a review of a product you own.
      </p>
    );
  }

  if (owned.isLoading) {
    return <LoadingState label="Checking your owned assets…" />;
  }

  const assets = (owned.data ?? []).filter(
    (asset) => asset.productId === productId,
  );
  const selectedAsset = assetId || assets[0]?.productAssetId || "";

  if (assets.length === 0) {
    return (
      <p className="text-sm dim" style={{ marginTop: 12 }}>
        A review can be recorded only for an asset you own. Register this
        product in{" "}
        <Link className="text-link" to="/own">
          My products
        </Link>{" "}
        first.
      </p>
    );
  }

  const submit = async () => {
    setBusy(true);
    setNote(null);

    try {
      await submitReview({
        productAssetId: selectedAsset,
        rating: Number(rating),
        title,
        body: body.trim(),
      });
      setTitle("");
      setBody("");
      setNote({
        tone: "good",
        text: "Your review is stored and visible to other signed-in shoppers.",
      });
      await onSubmitted();
    } catch (error) {
      setNote({
        tone: "error",
        text:
          error instanceof Error
            ? error.message
            : "The review could not be recorded.",
      });
    } finally {
      setBusy(false);
    }
  };

  return (
    <form
      className={styles.stack}
      style={{ marginTop: 14 }}
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      <label className={styles.field}>
        Owned asset
        <select
          value={selectedAsset}
          onChange={(event) => setAssetId(event.target.value)}
        >
          {assets.map((asset) => (
            <option key={asset.productAssetId} value={asset.productAssetId}>
              {asset.productName} · owned since{" "}
              {new Date(asset.ownedSince).toLocaleDateString()}
            </option>
          ))}
        </select>
      </label>
      <label className={styles.field}>
        Rating
        <select
          value={rating}
          onChange={(event) => setRating(event.target.value)}
        >
          <option value="5">5 — excellent</option>
          <option value="4">4 — good</option>
          <option value="3">3 — acceptable</option>
          <option value="2">2 — disappointing</option>
          <option value="1">1 — poor</option>
        </select>
      </label>
      <label className={styles.field}>
        Title (optional)
        <input
          value={title}
          onChange={(event) => setTitle(event.target.value)}
          maxLength={200}
          placeholder="Short summary of your experience"
        />
      </label>
      <label className={styles.field}>
        Review
        <textarea
          value={body}
          onChange={(event) => setBody(event.target.value)}
          rows={4}
          maxLength={4000}
          minLength={10}
          placeholder="What did you use it for, and how has it held up?"
        />
      </label>
      <Button type="submit" loading={busy} disabled={body.trim().length < 10}>
        Publish review
      </Button>
      {note ? (
        <p className={styles.note} data-tone={note.tone}>
          {note.text}
        </p>
      ) : null}
    </form>
  );
}
