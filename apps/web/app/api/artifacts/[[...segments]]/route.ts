export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments?: string[] }> };
function isAllowed(segments: string[], method: string) {
  if (segments.length === 0) return method === "GET" || method === "POST";
  return segments.length === 2 && /^[0-9a-f-]{36}$/i.test(segments[0]) && segments[1] === "download" && method === "GET";
}
async function proxy(request: Request, context: RouteContext) {
  const { segments = [] } = await context.params;
  if (!isAllowed(segments, request.method))
    return Response.json({ error: "Artifact route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });
  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  let body: FormData | undefined;
  if (request.method === "POST") body = await request.formData();
  const query = new URL(request.url).search;
  try {
    const upstream = await fetch(`${apiBase}/api/artifacts/${segments.join("/")}${query}`, {
      method: request.method, headers, body,
      cache: "no-store", redirect: "error", signal: AbortSignal.timeout(120_000)
    });
    const responseHeaders = new Headers({ "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" });
    const disposition = upstream.headers.get("content-disposition");
    if (disposition) responseHeaders.set("content-disposition", disposition);
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Artifact API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}
export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
