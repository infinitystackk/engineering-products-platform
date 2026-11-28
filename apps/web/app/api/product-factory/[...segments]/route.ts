import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function allowed(parts: string[], method: string) {
  if (parts.length === 1 && ["dashboard", "opportunities", "score-weights", "drafts"].includes(parts[0])) return method === "GET";
  if (parts.length === 1 && parts[0] === "research") return method === "POST";
  if (parts.length === 2 && parts[0] === "drafts" && parts[1] === "build") return method === "POST";
  if (parts.length === 3 && parts[0] === "drafts" && id.test(parts[1]) && parts[2] === "submit-for-approval") return method === "POST";
  if (parts.length === 3 && parts[0] === "opportunities" && id.test(parts[1]) && ["validate", "score", "solutions"].includes(parts[2])) return parts[2] === "solutions" ? method === "GET" || method === "POST" : method === "POST";
  return parts.length === 3 && parts[0] === "drafts" && id.test(parts[1]) && parts[2] === "artifact" && method === "GET";
}

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!allowed(segments, request.method)) return Response.json({ error: "Product Factory route not found or method not allowed." }, { status: 404 });
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method !== "GET") headers.set("content-type", "application/json");
  try {
    const apiBase = platformApiBase();
    const upstream = await fetch(`${apiBase}/api/product-factory/${segments.join("/")}`, {
      method: request.method, headers, body: request.method === "GET" ? undefined : await request.text(),
      cache: "no-store", signal: AbortSignal.timeout(45_000),
    });
    const responseHeaders = new Headers({ "cache-control": "no-store", "content-type": upstream.headers.get("content-type") || "application/json" });
    const disposition = upstream.headers.get("content-disposition");
    if (disposition) responseHeaders.set("content-disposition", disposition);
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Product Factory API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
