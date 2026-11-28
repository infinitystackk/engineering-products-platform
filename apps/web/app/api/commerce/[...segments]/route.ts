import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const slug = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function isAllowed(parts: string[], method: string) {
  if (parts.length === 1 && parts[0] === "purchases") return method === "GET";
  if (parts.length === 2 && parts[0] === "purchases" && id.test(parts[1])) return method === "GET";
  if (parts.length === 2 && parts[0] === "purchases" && slug.test(parts[1])) return method === "POST";
  return parts.length === 2 && parts[0] === "downloads" && slug.test(parts[1]) && method === "GET";
}

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!isAllowed(segments, request.method)) return Response.json({ error: "Commerce route not found or method not allowed." }, { status: 404 });

  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  try {
    const apiBase = platformApiBase();
    const upstream = await fetch(`${apiBase}/api/commerce/${segments.join("/")}`, {
      method: request.method,
      headers,
      cache: "no-store",
      signal: AbortSignal.timeout(15_000),
    });
    const responseHeaders = new Headers({
      "cache-control": "no-store",
      "content-type": upstream.headers.get("content-type") || "application/octet-stream",
    });
    const disposition = upstream.headers.get("content-disposition");
    if (disposition) responseHeaders.set("content-disposition", disposition);
    return new Response(upstream.body, { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Commerce API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
