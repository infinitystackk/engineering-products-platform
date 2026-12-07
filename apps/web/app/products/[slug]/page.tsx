import { platformApiBase } from "@/lib/platform-api";

import { DevelopmentPurchase } from "@/components/development-purchase";
import { ProductVisual } from "@/components/product-presentation";
import { ProductAbout } from "@/components/product-about";
import packageMetadata from "@/lib/demo-package-metadata.json";
import infrastructureRelease from "@/lib/azure-infrastructure-release.json";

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
  const preview = !sandbox && process.env.MARKETPLACE_HOSTED_PREVIEW === "true";
  let product: CatalogueProduct | null = null;
  let unavailable = false;
  try {
    product = await getProduct(slug);
  } catch (error) {
    console.error("[storefront] Product detail request failed", error);
    unavailable = true;
  }

  const infrastructureInfo = product
    && product.slug === infrastructureRelease.slug
    && product.version === infrastructureRelease.version
    && product.artifactSha256.toLowerCase() === infrastructureRelease.sha256
    ? infrastructureRelease : null;
  const packageInfo = product && packageMetadata.find(item =>
    item.slug === product.slug && item.version === product.version &&
    item.sha256 === product.artifactSha256.toLowerCase());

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
          {infrastructureInfo && <section className="detail-note" aria-labelledby="infrastructure-release-title">
            <h2 id="infrastructure-release-title">Azure Infrastructure Automation</h2>
            <dl>
              <dt>Cloud provider</dt><dd>{infrastructureInfo.provider}</dd>
              <dt>Delivery</dt><dd>One ZIP with Dev, Test, Staging, and Production profiles.</dd>
              <dt>Included deployment paths</dt><dd>{infrastructureInfo.stacks.join(", ")}</dd>
              <dt>Start here</dt><dd><code>README.md</code> and <code>OPERATIONS.md</code> inside the ZIP.</dd>
              <dt>Acceptance</dt><dd>{infrastructureInfo.limitations}</dd>
            </dl>
          </section>}
          {packageInfo && <section className="detail-note package-release" aria-labelledby="package-release-title">
            <span className="eyebrow">DEMO · READ-ONLY TOOLKIT</span>
            <h2 id="package-release-title">What’s in the package</h2>
            <dl><dt>Supported tools</dt><dd>{packageInfo.platform}</dd>
              <dt>Use case</dt><dd>{packageInfo.summary}</dd>
              <dt>Input and configuration</dt><dd>{packageInfo.input}</dd>
              <dt>Release notes</dt><dd>v{packageInfo.version} adds an executable checker and positive and rejection fixtures.</dd>
            </dl>
            <h3>Installation and validation</h3>
            <p>Extract the ZIP and use Python 3.10 or newer. Run the included acceptance test before using your own redacted snapshot.</p>
            <pre><code>python3 test_package.py{"\n"}python3 check.py examples/pass.json</code></pre>
            <p>The checker reads local inputs only. Keep credentials out of input snapshots. Apply corrections and rollback through your existing approved deployment tooling.</p>
            <details><summary>Inspect the {packageInfo.files.length} packaged files</summary>
              <ul>{packageInfo.files.map(file => <li key={file}><code>{file}</code></li>)}</ul>
            </details>
          </section>}
          <section className="detail-note"><h2>Release information</h2><p>This is the latest published catalogue release. {packageInfo || infrastructureInfo ? "" : "Compatibility and release notes are not yet provided. "}{sandbox
            ? "Sandbox downloads require an active entitlement from a verified Stripe test payment."
            : preview ? "Preview downloads require a simulated purchase and active entitlement. No payment is collected."
            : "Local Development downloads require a simulated purchase and active entitlement. Production checkout and downloads are unavailable."}</p><div className="detail-integrity"><span>Published artifact SHA-256</span><code>{product.artifactSha256}</code></div></section>
          {sandbox || preview || process.env.MARKETPLACE_LOCAL_DEMO === "true" || process.env.NODE_ENV === "development"
            ? <DevelopmentPurchase sandbox={sandbox} preview={preview} slug={product.slug} formattedPrice={formatPrice(product.priceMinorUnits, product.currency)} />
            : <p className="detail-demo">Product access is not enabled in this environment.</p>}
        </article>
      ) : (
        <section className="detail-state"><h1>Product not found</h1><p>This product is not currently available in the published catalogue.</p><a className="primary-link" href="/#catalogue">Browse catalogue <span aria-hidden="true">↗</span></a></section>
      )}
      <footer><span>© 2026 Engineering Products Platform</span><span>{sandbox ? "STRIPE SANDBOX · TEST PAYMENTS ONLY" : preview ? "HOSTED PREVIEW · SIMULATED CHECKOUT ONLY · NO REAL PAYMENTS" : "DEVELOPMENT DEMO · SIMULATED CHECKOUT ONLY · NO REAL PAYMENTS"}</span></footer>
    </main>
  );
}
