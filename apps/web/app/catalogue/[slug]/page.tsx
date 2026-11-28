import MarketplaceAcquireButton from "@/components/marketplace-acquire-button";
import MarketplaceReportButton from "@/components/marketplace-report-button";

export const dynamic = "force-dynamic";

type ProductDetail = {
  slug: string;
  name: string;
  summary: string;
  category: string;
  version: string;
  publishedAtUtc: string;
  productReleaseId: string;
  artifactSha256: string;
  artifactBytes: number;
  packageValidationStatus: string;
  packageValidationEvidence: string[];
  securityScanStatus: string;
  pricingModel: string;
  listingType: string;
  description: string;
  tags: string[];
  screenshots: string[];
  documentationUrls: string[];
  supportedPlatforms: string[];
  dependencies: string[];
  prerequisites: string[];
  compatibility: string[];
  evidenceUrls: string[];
  requiredPermissions: string[];
  thirdPartyDependencies: string[];
  deliverables: string[];
  exclusions: string[];
  supportPolicy: string;
  testScope: string;
  requiredCosts: string;
  rollbackSteps: string;
  riskClassification: string;
  sellerRightsConfirmed: boolean;
  contentSafetyConfirmed: boolean;
  licenseName: string;
  licenseTermsUrl: string | null;
  releaseNotes: string;
  vendorSlug: string | null;
  vendorName: string | null;
};

async function getProduct(slug: string): Promise<ProductDetail | null> {
  const baseUrl = process.env.PLATFORM_API_URL ?? "http://localhost:8080";
  const response = await fetch(`${baseUrl}/api/catalogue/products/${encodeURIComponent(slug)}`, { cache: "no-store" });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error(`Catalogue API returned HTTP ${response.status}`);
  return response.json() as Promise<ProductDetail>;
}

export default async function CatalogueProductPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  const product = await getProduct(slug);

  if (!product) {
    return (
      <main className="catalogue-detail-shell">
        <section className="state-panel" style={{ maxWidth: 780, margin: "4rem auto" }}>
          <strong>Product not found.</strong>
          <p>The requested catalogue item does not exist or is not yet published.</p>
        </section>
      </main>
    );
  }

  const publishedDate = new Date(product.publishedAtUtc).toLocaleDateString("en-IN", {
    day: "numeric",
    month: "short",
    year: "numeric",
  });

  return (
    <main className="catalogue-detail-shell">
      <header className="site-header">
        <a className="brand" href="/">
          <span className="brand-mark">EX</span>
          <span>Enginexa<span className="brand-muted"> Engineering the next generation.</span></span>
        </a>
        <nav aria-label="Breadcrumb navigation">
          <a href="/">Storefront</a>
          <a href="/products">Products</a>
          <a href="/console">Console</a>
        </nav>
      </header>

      <section className="catalogue-detail" aria-label={`${product.name} product details`}>
        <div className="detail-header">
          <span className="eyebrow"><span className="eyebrow-dot" /> {product.category.replaceAll("-", " ")}</span>
          <h1>{product.name}</h1>
          <p>{product.summary}</p>
        </div>

        <div className="detail-summary">
          <div className="summary-card">
            <span>Version</span>
            <strong>v{product.version}</strong>
          </div>
          <div className="summary-card">
            <span>Published</span>
            <strong>{publishedDate}</strong>
          </div>
          <div className="summary-card">
            <span>Access</span>
            <strong>Free</strong>
          </div>
        </div>

        <div className="detail-panel">
          <h2>Acquire this solution</h2>
          <p>This MVP is free-only. Acquiring adds the exact published release to your buyer library.</p>
          <MarketplaceAcquireButton slug={product.slug} />
        </div>
        <div className="detail-panel">
          <h2>Report a listing concern</h2>
          <p>Tell Enginexa moderators about suspected security, privacy, infringement or misleading-content issues.</p>
          <MarketplaceReportButton slug={product.slug} />
        </div>
        <div className="detail-panel">
          <h2>What you receive</h2>
          <p>{product.description}</p>
          <h3>Deliverables</h3><ul>{product.deliverables.map(value => <li key={value}>{value}</li>)}</ul>
          <h3>Not included</h3><ul>{product.exclusions.map(value => <li key={value}>{value}</li>)}</ul>
        </div>
        <div className="detail-panel">
          <h2>Prerequisites and compatibility</h2>
          <h3>Prerequisites</h3><ul>{product.prerequisites.map(value => <li key={value}>{value}</li>)}</ul>
          <h3>Supported platforms</h3><ul>{product.supportedPlatforms.map(value => <li key={value}>{value}</li>)}</ul>
          <h3>Compatibility</h3><ul>{product.compatibility.map(value => <li key={value}>{value}</li>)}</ul>
          <h3>Dependencies</h3><ul>{[...product.dependencies, ...product.thirdPartyDependencies].map(value => <li key={value}>{value}</li>)}</ul>
        </div>
        <div className="detail-panel">
          <h2>Trust and operating requirements</h2>
          <h3>Seller-supplied evidence</h3><p>Evidence links and product claims are supplied by the publisher; they are not an Enginexa security certification.</p><ul>{product.evidenceUrls.map(url => <li key={url}><a href={url} target="_blank" rel="noreferrer">Open evidence</a></li>)}</ul>
          <h3>Package integrity</h3>
          <p><strong>Package validation:</strong> {product.packageValidationStatus === "published" ? "Published after package validation" : product.packageValidationStatus}</p>
          <p><strong>Security scan:</strong> {product.securityScanStatus === "not-run" ? "Not run — no malware/secret scanner is integrated yet" : product.securityScanStatus}</p>
          <p><strong>SHA-256:</strong> <code>{product.artifactSha256}</code></p>
          <p><strong>Package size:</strong> {product.artifactBytes.toLocaleString()} bytes</p>
          <p><strong>Immutable release ID:</strong> <code>{product.productReleaseId}</code></p>
          {product.packageValidationEvidence.length > 0 && <ul>{product.packageValidationEvidence.map(item => <li key={item}>{item}</li>)}</ul>}
          <h3>Risk / impact classification</h3><p>{product.riskClassification.replaceAll("-", " ")}</p>
          <h3>Test scope</h3><p>{product.testScope}</p>
          <h3>Required permissions</h3><ul>{product.requiredPermissions.map(value => <li key={value}>{value}</li>)}</ul>
          <h3>Estimated external costs</h3><p>{product.requiredCosts}</p>
          <h3>Rollback steps</h3><p>{product.rollbackSteps}</p>
        </div>
        <div className="detail-panel">
          <h2>License and support</h2>
          <p><strong>License:</strong> {product.licenseName}</p>
          {product.licenseTermsUrl && <p><a href={product.licenseTermsUrl} target="_blank" rel="noreferrer">Read license terms</a></p>}
          <p><strong>Support policy:</strong> {product.supportPolicy}</p>
          {product.listingType === "third-party" && <p><strong>Publisher declarations:</strong> {product.sellerRightsConfirmed && product.contentSafetyConfirmed ? "Rights and content-safety declarations supplied" : "Declarations unavailable"}</p>}
          <p><strong>Release notes:</strong> {product.releaseNotes || "No release notes supplied."}</p>
          <p><strong>Publisher:</strong> {product.vendorName || "Enginexa catalogue"}</p>
          {product.vendorSlug && <a href={"/vendors/" + product.vendorSlug}>View publisher profile</a>}
          {product.documentationUrls.map(url => <p key={url}><a href={url} target="_blank" rel="noreferrer">Documentation</a></p>)}
        </div>
      </section>
    </main>
  );
}
