export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function isAllowed(segments: string[], method: string) {
  if (segments[0] !== "clusters") return false;
  if (segments.length === 1) return method === "GET" || method === "POST";
  if (segments.length !== 3 || !idPattern.test(segments[1])) return false;
  if (segments[2] === "connection-test" || segments[2] === "disable" || segments[2] === "credentials") return method === "POST";
  if (segments[2] === "inventory" || segments[2] === "snapshots") return method === "GET";
  return false;
}

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!isAllowed(segments, request.method))
    return Response.json({ error: "Kubernetes route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });

  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method !== "GET") headers.set("content-type", "application/json");

  try {
    const upstream = await fetch(`${apiBase}/api/kubernetes/${segments.join("/")}`, {
      method: request.method,
      headers,
      body: request.method === "GET" ? undefined : await request.text(),
      cache: "no-store",
      redirect: "error",
      signal: AbortSignal.timeout(65_000),
    });
    const responseHeaders = { "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" };
    if (upstream.status === 204) return new Response(null, { status: 204, headers: responseHeaders });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Kubernetes API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
