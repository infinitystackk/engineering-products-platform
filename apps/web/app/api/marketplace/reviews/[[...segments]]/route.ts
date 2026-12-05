import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments?: string[] }> };
const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function allowed(parts: string[], method: string) {
  if (parts.length === 1 && parts[0] === "approved-for-publication") return method === "GET";
  if (parts.length === 2 && id.test(parts[0]) && parts[1] === "publish") return method === "POST";
  if (parts.length === 0) return method === "GET";
  if (parts.length === 1 && id.test(parts[0])) return method === "GET";
  if (parts.length === 2 && id.test(parts[0]) && parts[1] === "history") return method === "GET";
  return parts.length === 2 && id.test(parts[0]) && ["approve", "reject", "request-changes"].includes(parts[1]) && method === "POST";
}

async function proxy(request: Request, context: RouteContext) {
  const { segments: routeSegments = [] } = await context.params;
  const segments = routeSegments;
  if (!allowed(segments, request.method)) return Response.json({ error: "Marketplace review route not found or method not allowed." }, { status: 404 });
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method === "POST") headers.set("content-type", "application/json");
  try {
    const apiBase = platformApiBase();
    const path = segments[0] === "approved-for-publication"
      ? "/api/marketplace/releases/approved"
      : segments[1] === "publish"
        ? `/api/marketplace/releases/${segments[0]}/publish`
        : `/api/marketplace/reviews${segments.length ? `/${segments.join("/")}` : ""}`;
    const url = new URL(`${apiBase}${path}`);
    if (request.method === "GET") url.search = new URL(request.url).search;
    const upstream = await fetch(url, { method: request.method, headers, body: request.method === "POST" ? await request.text() : undefined, cache: "no-store", signal: AbortSignal.timeout(10_000) });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: { "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" } });
  } catch {
    return Response.json({ error: "Marketplace API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
