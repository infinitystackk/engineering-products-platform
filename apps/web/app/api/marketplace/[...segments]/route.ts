export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
function allowed(segments: string[], method: string) {
  if (segments.length === 1 && segments[0] === "library") return method === "GET";
  if (segments.length === 1 && segments[0] === "download-history") return method === "GET";
  if (segments.length === 3 && segments[0] === "products" &&
      /^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(segments[1]) && segments[2] === "acquire") return method === "POST";
  if (segments.length === 3 && segments[0] === "products" &&
      /^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(segments[1]) && segments[2] === "reports") return method === "POST";
  if (segments.length === 3 && segments[0] === "releases" &&
      idPattern.test(segments[1]) && segments[2] === "download") return method === "GET";
  return false;
}

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!allowed(segments, request.method))
    return Response.json({ error: "Marketplace route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });

  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  const query = new URL(request.url).search;

  try {
    const body = request.method === "GET" ? undefined : await request.text();
    const upstream = await fetch(apiBase + "/api/marketplace/" + segments.join("/") + query, {
      method: request.method, headers, body: body || undefined,
      cache: "no-store", signal: AbortSignal.timeout(15_000)
    });
    const responseHeaders = new Headers({
      "content-type": upstream.headers.get("content-type") || "application/json",
      "cache-control": upstream.headers.get("cache-control") || "no-store"
    });
    const disposition = upstream.headers.get("content-disposition");
    if (disposition) responseHeaders.set("content-disposition", disposition);
    const pragma = upstream.headers.get("pragma");
    if (pragma) responseHeaders.set("pragma", pragma);
    return new Response(upstream.body, { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Marketplace API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
