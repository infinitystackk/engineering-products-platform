export const dynamic = "force-dynamic";

type CatalogueProduct = {
  slug: string;
  name: string;
  summary: string;
  category: string;
  version: string;
  publishedAtUtc: string;
  priceMinorUnits: number;
  currency: string;
};

function formatPrice(minorUnits: number, currency: string) {
  try {
    const digits = new Intl.NumberFormat("en", { style: "currency", currency }).resolvedOptions().maximumFractionDigits ?? 2;
    return new Intl.NumberFormat("en-IN", { style: "currency", currency }).format(minorUnits / (10 ** digits));
  } catch {
    return `${currency} ${(minorUnits / 100).toFixed(2)}`;
  }
}

async function getProducts(): Promise<CatalogueProduct[]> {
  const baseUrl = process.env.PLATFORM_API_URL ?? "http://localhost:8080";
  const response = await fetch(`${baseUrl}/api/catalogue/products`, { cache: "no-store" });
  if (!response.ok) throw new Error(`Catalogue API returned HTTP ${response.status}`);
  return response.json() as Promise<CatalogueProduct[]>;
}

function ProductCard({ product }: { product: CatalogueProduct }) {
  return (
    <article className="product-card">
      <div className="card-topline">
        <span className="category">{product.category.replaceAll("-", " ")}</span>
        <span className="version">v{product.version}</span>
      </div>
      <div className="product-icon" aria-hidden="true">⌘</div>
      <h2>{product.name}</h2>
      <p>{product.summary}</p>
      <div className="store-price">{formatPrice(product.priceMinorUnits, product.currency)} <span>per release</span></div>
      <div className="card-footer">
        <span>Published {new Date(product.publishedAtUtc).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" })}</span>
        <a className="included" href={`/products/${encodeURIComponent(product.slug)}`}>View product details ↗</a>
      </div>
    </article>
  );
}

export default async function Home() {
  let products: CatalogueProduct[] = [];
  let apiError = false;
  try {
    products = await getProducts();
  } catch (error) {
    console.error("[storefront] Catalogue API request failed", error);
    apiError = true;
  }

  return (
    <main>
      <header className="site-header">
        <a className="brand" href="/">
          <span className="brand-mark">EP</span>
          <span>Engineering Products<span className="brand-muted"> Platform</span></span>
        </a>
        <nav aria-label="Main navigation">
          <a href="#catalogue">Catalogue</a>
          <a href="/about">About</a>
          <a href="/account">Account</a>
          <a href="/products">Products</a>
          <a href="/console">Console</a>
          <a href="#how-it-works">How it works</a>
          <span className="demo-pill">DEMO</span>
        </nav>
      </header>

      <section className="hero">
        <div className="hero-copy">
          <span className="eyebrow"><span className="eyebrow-dot" /> BUILT FOR ENGINEERING TEAMS</span>
          <h1>Engineering work,<br /><em>ready to build on.</em></h1>
          <p className="hero-description">
            Practical blueprints, automation kits, and implementation guides for cloud,
            platform, DevOps, and AI engineering.
          </p>
          <div className="hero-links"><a className="primary-link" href="#catalogue">Explore the catalogue <span aria-hidden="true">↘</span></a><a className="console-link" href="/console">Open engineering console ↗</a></div>
          <div className="hero-proof">
            <span>Curated engineering assets</span><span className="proof-divider" /><span>Versioned releases</span><span className="proof-divider" /><span>Validated packages</span>
          </div>
        </div>
        <div className="hero-art" aria-hidden="true">
          <div className="orbit orbit-one" /><div className="orbit orbit-two" />
          <div className="art-core"><span>EP</span><small>PRODUCT<br />FACTORY</small></div>
          <div className="float-chip chip-one">01 / DESIGN</div>
          <div className="float-chip chip-two">02 / BUILD</div>
          <div className="float-chip chip-three">03 / VERIFY</div>
        </div>
      </section>

      <section className="catalogue-section" id="catalogue">
        <div className="section-heading">
          <div><span className="eyebrow">THE CATALOGUE</span><h2>Tools for the work ahead.</h2></div>
          <a className="result-count" href="/catalogue">SEARCH ALL PRODUCTS ↗</a>
        </div>

        {apiError ? (
          <div className="state-panel">
            <strong>Catalogue is not connected yet.</strong>
            <p>Start the demo stack and its sample-data seed process, then refresh this page.</p>
          </div>
        ) : products.length === 0 ? (
          <div className="state-panel"><strong>The catalogue is ready for its first release.</strong><p>No published products were returned by the API.</p></div>
        ) : (
          <div className="product-grid">{products.map(product => <ProductCard key={product.slug} product={product} />)}</div>
        )}
      </section>

      <section className="workflow-section" id="how-it-works">
        <div className="workflow-intro"><span className="eyebrow">FROM SOURCE TO CATALOGUE</span><h2>A clear path from<br /><em>idea to release.</em></h2></div>
        <div className="workflow-steps">
          <div><span>01</span><strong>Define</strong><p>Start with a structured product source and a versioned manifest.</p></div>
          <div><span>02</span><strong>Package</strong><p>Build a repeatable archive with stable paths and metadata.</p></div>
          <div><span>03</span><strong>Validate</strong><p>Verify the digest and inspect archive entries before acceptance.</p></div>
          <div><span>04</span><strong>Publish</strong><p>Expose approved release metadata in the read-only catalogue.</p></div>
        </div>
      </section>

      <footer><span>© 2026 Engineering Products Platform</span><span>DEMO ENVIRONMENT · NO PAYMENTS OR CUSTOMER DOWNLOADS</span></footer>
    </main>
  );
}
