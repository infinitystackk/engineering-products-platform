import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments?: string[] }> };
const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function allowed(parts: string[], method: string) {
  if (parts.length === 1 && parts[0] === "csrf-token") return method === "GET";
  if (parts.length === 0) return method === "GET" || method === "POST";
  if (parts.length === 1 && id.test(parts[0])) return method === "GET" || method === "PUT";
  if (parts.length === 2 && id.test(parts[0]) && parts[1] === "releases") return method === "POST";
  return parts.length === 4 && id.test(parts[0]) && parts[1] === "releases" && id.test(parts[2]) && parts[3] === "submit" && method === "POST";
}

async function proxy(request: Request, context: RouteContext) {
  const { segments = [] } = await context.params;
  if (!allowed(segments, request.method)) return Response.json({ error: "Marketplace owner route not found or method not allowed." }, { status: 404 });
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  const contentType = request.headers.get("content-type");
  if (contentType) headers.set("content-type", contentType);
  const csrf = request.headers.get("x-csrf-token");
  if (csrf) headers.set("x-csrf-token", csrf);
  try {
    const apiBase = platformApiBase();
    const init: RequestInit & { duplex?: "half" } = {
      method: request.method,
      headers,
      body: request.method === "GET" ? undefined : request.body,
      cache: "no-store",
      signal: AbortSignal.timeout(120_000),
      duplex: "half",
    };
    const upstream = await fetch(`${apiBase}/api/marketplace/owner/products${segments.length ? `/${segments.join("/")}` : ""}`, init);
    const responseHeaders = new Headers({
      "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store",
    });
    const setCookie = upstream.headers.get("set-cookie");
    if (setCookie) responseHeaders.set("set-cookie", setCookie);
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Marketplace API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
export async function PUT(request: Request, context: RouteContext) { return proxy(request, context); }
