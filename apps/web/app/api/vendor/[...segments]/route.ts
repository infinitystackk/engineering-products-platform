export const runtime = "nodejs";
export const dynamic = "force-dynamic";
type RouteContext = { params: Promise<{ segments: string[] }> };
const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
function allowed(segments: string[], method: string) {
  if (segments.length === 1 && segments[0] === "profile") return method === "GET" || method === "PUT";
  if (segments.length === 1 && segments[0] === "listings") return method === "GET" || method === "POST";
  if (segments.length === 2 && segments[0] === "listings" && idPattern.test(segments[1])) return method === "PUT";
  if (segments.length === 3 && segments[0] === "listings" && idPattern.test(segments[1]) && segments[2] === "submit") return method === "POST";
  return false;
}
async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!allowed(segments, request.method)) return Response.json({ error: "Vendor route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });
  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method !== "GET") headers.set("content-type", "application/json");
  const query = new URL(request.url).search;
  try {
    const upstream = await fetch(apiBase + "/api/vendor/" + segments.join("/") + query, {
      method: request.method, headers,
      body: request.method === "GET" ? undefined : await request.text(),
      cache: "no-store", signal: AbortSignal.timeout(12_000)
    });
    const responseHeaders = new Headers({ "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" });
    if (upstream.status === 204) return new Response(null, { status: 204, headers: responseHeaders });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Vendor API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}
export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
export async function PUT(request: Request, context: RouteContext) { return proxy(request, context); }
