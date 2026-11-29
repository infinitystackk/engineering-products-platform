import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type Probe = { status: "available" | "unavailable"; httpStatus: number | null };

async function probe(url: string): Promise<Probe> {
  try {
    const response = await fetch(url, { cache: "no-store", signal: AbortSignal.timeout(4_000) });
    return { status: response.ok ? "available" : "unavailable", httpStatus: response.status };
  } catch {
    return { status: "unavailable", httpStatus: null };
  }
}

export async function GET() {
  let apiBase: string;
  try {
    apiBase = platformApiBase();
  } catch {
    return Response.json({ error: "Platform API is unavailable." }, {
      status: 503, headers: { "cache-control": "no-store" },
    });
  }
  const [live, ready, catalogueResponse] = await Promise.all([
    probe(`${apiBase}/health/live`),
    probe(`${apiBase}/health/ready`),
    fetch(`${apiBase}/api/catalogue/products/search?page=1&pageSize=1&sort=relevance`, {
      cache: "no-store", signal: AbortSignal.timeout(4_000),
    })
      .catch(() => null),
  ]);
  let publishedProductCount: number | null = null;
  if (catalogueResponse?.ok) {
    try {
      const body = await catalogueResponse.json() as { items?: unknown; totalCount?: unknown } | null;
      if (body && Array.isArray(body.items) && typeof body.totalCount === "number"
        && Number.isSafeInteger(body.totalCount) && body.totalCount >= body.items.length) {
        publishedProductCount = body.totalCount;
      }
    } catch {
      // An invalid search response leaves the catalogue unavailable.
    }
  }
  const catalogue: Probe = {
    status: publishedProductCount === null ? "unavailable" : "available",
    httpStatus: catalogueResponse?.status ?? null,
  };
  return Response.json({ checkedAt: new Date().toISOString(), live, ready, catalogue, publishedProductCount }, {
    headers: { "cache-control": "no-store" },
  });
}
