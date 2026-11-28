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
    fetch(`${apiBase}/api/catalogue/products`, { cache: "no-store", signal: AbortSignal.timeout(4_000) })
      .then((response) => response)
      .catch(() => null),
  ]);
  const catalogue: Probe = catalogueResponse
    ? { status: catalogueResponse.ok ? "available" : "unavailable", httpStatus: catalogueResponse.status }
    : { status: "unavailable", httpStatus: null };
  let publishedProductCount: number | null = null;
  if (catalogueResponse?.ok) {
    try {
      const body: unknown = await catalogueResponse.json();
      if (Array.isArray(body)) publishedProductCount = body.length;
    } catch {
      // Availability is already represented by the probe; omit an unknown count.
    }
  }
  return Response.json({ checkedAt: new Date().toISOString(), live, ready, catalogue, publishedProductCount }, {
    headers: { "cache-control": "no-store" },
  });
}
