import { platformApiBase } from "@/lib/platform-api";

import { MarketplaceProductCard } from "@/components/product-presentation";

export const dynamic = "force-dynamic";

type Product = {
  slug: string; name: string; description: string; summary: string; category: string;
  version: string; publishedAtUtc: string; priceMinorUnits: number; currency: string; artifactSha256: string;
};
type SearchResult = { items: Product[]; page: number; pageSize: number; totalCount: number; totalPages: number };

class CatalogueApiError extends Error {
  constructor(readonly status: number, message: string) { super(message); }
}

async function getJson<T>(path: string): Promise<T> {
  const api = platformApiBase();
  const response = await fetch(`${api}${path}`, { cache: "no-store" });
  if (!response.ok) {
    const body = await response.json().catch(() => ({})) as { title?: string; errors?: Record<string, string[]> };
    const validation = Object.values(body.errors ?? {}).flat()[0];
    throw new CatalogueApiError(response.status, validation || body.title || `Catalogue API returned HTTP ${response.status}`);
  }
  return response.json() as Promise<T>;
}

export default async function CataloguePage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const params = await searchParams;
  const q = typeof params.q === "string" ? params.q.slice(0, 100) : "";
  const category = typeof params.category === "string" ? params.category : "";
  const currency = typeof params.currency === "string" ? params.currency.toUpperCase().slice(0, 3) : "";
  const sort = typeof params.sort === "string" ? params.sort : "relevance";
  const requestedPage = Number(typeof params.page === "string" ? params.page : "1");
  const page = Number.isInteger(requestedPage) && requestedPage > 0 ? requestedPage : 1;
  const query = new URLSearchParams({ page: String(page), pageSize: "12", sort });
  if (q) query.set("q", q);
  if (category) query.set("category", category);
  if (currency) query.set("currency", currency);

  let result: SearchResult | null = null;
  let categories: string[] = [];
  let unavailable = false;
  let filterError = "";
  try {
    [result, categories] = await Promise.all([
      getJson<SearchResult>(`/api/catalogue/products/search?${query.toString()}`),
      getJson<string[]>("/api/catalogue/products/categories"),
    ]);
  } catch (error) {
    console.error("[storefront] Catalogue search request failed", error);
    if (error instanceof CatalogueApiError && error.status === 400) filterError = error.message;
    else unavailable = true;
  }
  const pageUrl = (nextPage: number) => {
    const next = new URLSearchParams();
    if (q) next.set("q", q);
    if (category) next.set("category", category);
    if (currency) next.set("currency", currency);
    if (sort) next.set("sort", sort);
    next.set("page", String(nextPage));
    return `/catalogue?${next.toString()}`;
  };

  return <main data-catalogue-state={result ? "ready" : unavailable ? "unavailable" : "invalid-filter"}>
    <header className="site-header">
      <a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a>
      <nav aria-label="Main navigation"><a href="/catalogue">Catalogue</a><a href="/products">Products</a><a href="/console">Console</a><a href="/account">Account</a></nav>
    </header>
    <section className="catalogue-page-heading"><span className="eyebrow">PUBLISHED ENGINEERING PRODUCTS</span><h1>Find your next foundation.</h1><p>Search versioned products from the published catalogue.</p></section>
    <form className="catalogue-filters" role="search" method="get" action="/catalogue">
      <label className="catalogue-search-field">Search<input type="search" name="q" maxLength={100} defaultValue={q} placeholder="Name, description, or capability" /></label>
      <label>Category<select name="category" defaultValue={category}><option value="">All categories</option>{categories.map(value => <option key={value} value={value}>{value.replaceAll("-", " ")}</option>)}</select></label>
      <label>Currency<input name="currency" pattern="[A-Za-z]{3}" maxLength={3} defaultValue={currency} placeholder="USD" aria-describedby="catalogue-currency-help" /><small id="catalogue-currency-help">Required to sort by price.</small></label>
      <label>Sort<select name="sort" defaultValue={sort}><option value="relevance">Relevance</option><option value="name">Name</option><option value="newest">Newest release</option><option value="price-low">Price: low to high</option><option value="price-high">Price: high to low</option></select></label>
      <button className="primary-link" type="submit">Search catalogue <span aria-hidden="true">⌕</span></button>
    </form>
    {filterError && <section className="state-panel" role="alert"><strong>Check your search options.</strong><p>{filterError}</p></section>}
    {unavailable ? <section className="state-panel" role="alert"><strong>Catalogue search is temporarily unavailable.</strong><p>The catalogue service did not respond. Try again later.</p></section> : result?.items.length ? <>
      <div className="catalogue-result-summary"><span>{result.totalCount} published {result.totalCount === 1 ? "product" : "products"}</span><span>Page {result.page} of {result.totalPages}</span></div>
      <div className="product-grid">{result.items.map(product => <MarketplaceProductCard key={product.slug} product={product} />)}</div>
      <nav className="catalogue-pagination" aria-label="Catalogue pages"><a aria-disabled={result.page <= 1} href={result.page > 1 ? pageUrl(result.page - 1) : undefined}>← Previous</a><span>Page {result.page} / {result.totalPages}</span><a aria-disabled={result.page >= result.totalPages} href={result.page < result.totalPages ? pageUrl(result.page + 1) : undefined}>Next →</a></nav>
    </> : <section className="state-panel"><strong>No published products match these filters.</strong><p>Clear a filter or try a broader search.</p><a href="/catalogue">Clear filters ↗</a></section>}
    <footer><span>© 2026 Engineering Products Platform</span><span>Published catalogue · Development checkout is simulated</span></footer>
  </main>;
}
