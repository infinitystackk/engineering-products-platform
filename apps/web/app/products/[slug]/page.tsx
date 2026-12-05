import { platformApiBase } from "@/lib/platform-api";

import { DevelopmentPurchase } from "@/components/development-purchase";
import { ProductVisual } from "@/components/product-presentation";
import { ProductAbout } from "@/components/product-about";

export const dynamic = "force-dynamic";

type CatalogueProduct = {
  slug: string;
  name: string;
  description: string;
  summary: string;
  category: string;
  version: string;
  publishedAtUtc: string;
  priceMinorUnits: number;
  currency: string;
  artifactSha256: string;
};

function formatPrice(minorUnits: number, currency: string) {
  try {
    const digits = new Intl.NumberFormat("en", { style: "currency", currency }).resolvedOptions().maximumFractionDigits ?? 2;
    return new Intl.NumberFormat("en-IN", { style: "currency", currency }).format(minorUnits / (10 ** digits));
  } catch {
    return `${currency} ${(minorUnits / 100).toFixed(2)}`;
  }
}

async function getProduct(slug: string): Promise<CatalogueProduct | null> {
  const baseUrl = platformApiBase();
  const response = await fetch(`${baseUrl}/api/catalogue/products/${encodeURIComponent(slug)}`, { cache: "no-store" });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error(`Catalogue API returned HTTP ${response.status}`);
  return response.json() as Promise<CatalogueProduct>;
}

export default async function ProductDetails({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const sandbox = process.env.MARKETPLACE_SANDBOX_ENABLED === "true";
  let product: CatalogueProduct | null = null;
  let unavailable = false;
  try {
    product = await getProduct(slug);
  } catch (error) {
    console.error("[storefront] Product detail request failed", error);
    unavailable = true;
  }

  return (
    <main className="detail-main">
      <header className="site-header">
        <a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a>
        <nav aria-label="Main navigation"><a href="/#catalogue">Catalogue</a><a href="/products">Products</a><a href="/console">Console</a></nav>
      </header>
      <a className="detail-back" href="/#catalogue">← Back to catalogue</a>
      {unavailable ? (
        <section className="detail-state" role="alert"><h1>Product details are temporarily unavailable.</h1><p>The catalogue service did not respond. Please try again later.</p></section>
      ) : product ? (
        <article className="product-detail">
          <span className="eyebrow">{product.category.replaceAll("-", " ")}</span>
          <h1>{product.name}</h1>
          <ProductVisual slug={product.slug} name={product.name} />
          <p className="detail-summary">{product.summary}</p>
          <ProductAbout content={product.description} />
          <div className="detail-facts">
            <div><span>Current release</span><strong>v{product.version}</strong></div>
            <div><span>Published</span><strong>{new Date(product.publishedAtUtc).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" })}</strong></div>
            <div><span>Listed price</span><strong>{formatPrice(product.priceMinorUnits, product.currency)}</strong></div>
          </div>
          <section className="detail-note"><h2>Release information</h2><p>This is the latest published catalogue release. Compatibility, license terms, and release notes are not yet provided. {sandbox
            ? "Sandbox downloads require an active entitlement from a verified Stripe test payment."
            : "Local Development downloads require a simulated purchase and active entitlement. Production checkout and downloads are unavailable."}</p><div className="detail-integrity"><span>Published artifact SHA-256</span><code>{product.artifactSha256}</code></div></section>
          {sandbox || process.env.MARKETPLACE_LOCAL_DEMO === "true" || process.env.NODE_ENV === "development"
            ? <DevelopmentPurchase sandbox={sandbox} slug={product.slug} formattedPrice={formatPrice(product.priceMinorUnits, product.currency)} />
            : <p className="detail-demo">Product access is not enabled in this environment.</p>}
        </article>
      ) : (
        <section className="detail-state"><h1>Product not found</h1><p>This product is not currently available in the published catalogue.</p><a className="primary-link" href="/#catalogue">Browse catalogue <span aria-hidden="true">↗</span></a></section>
      )}
      <footer><span>© 2026 Engineering Products Platform</span><span>{sandbox ? "STRIPE SANDBOX · TEST PAYMENTS ONLY" : "DEVELOPMENT DEMO · SIMULATED CHECKOUT ONLY · NO REAL PAYMENTS"}</span></footer>
    </main>
  );
}
