export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
function isAllowed(segments: string[], method: string) {
  if (segments[0] === "deployment-targets") return segments.length === 1 && (method === "GET" || method === "POST");
  if (segments[0] === "runs" && segments.length === 2 && /^[0-9a-f-]{36}$/i.test(segments[1])) return method === "GET";
  if (segments[0] === "runs" && segments.length === 3 && /^[0-9a-f-]{36}$/i.test(segments[1]))
    return (segments[2] === "cancel" || segments[2] === "retry") && method === "POST";
  if (segments[0] !== "pipelines") return false;
  if (segments.length === 1) return method === "GET" || method === "POST";
  if (segments.length === 2 && segments[1] === "validate") return method === "POST";
  if (segments.length === 2 && /^[0-9a-f-]{36}$/i.test(segments[1])) return method === "GET";
  return segments.length === 3 && /^[0-9a-f-]{36}$/i.test(segments[1]) && segments[2] === "runs" && (method === "GET" || method === "POST");
}
async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!isAllowed(segments, request.method))
    return Response.json({ error: "DataOps route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });
  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method !== "GET") headers.set("content-type", "application/json");
  const query = new URL(request.url).search;
  try {
    const upstream = await fetch(`${apiBase}/api/dataops/${segments.join("/")}${query}`, {
      method: request.method, headers,
      body: request.method === "GET" ? undefined : await request.text(),
      cache: "no-store", redirect: "error", signal: AbortSignal.timeout(12_000)
    });
    const responseHeaders = { "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" };
    if (upstream.status === 204) return new Response(null, { status: 204, headers: responseHeaders });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "DataOps API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}
export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
