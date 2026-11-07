export const runtime = "nodejs";
export const dynamic = "force-dynamic";
type RouteContext = { params: Promise<{ segments: string[] }> };
const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const versionPattern = /^[A-Za-z0-9][A-Za-z0-9.+-]{0,79}$/;
function allowed(segments: string[], method: string) {
  if (method !== "POST" || segments[0] !== "products") return false;
  if (segments.length === 3 && idPattern.test(segments[1]) && segments[2] === "versions") return true;
  if (segments.length === 5 && idPattern.test(segments[1]) && segments[2] === "versions" && versionPattern.test(segments[3]) && segments[4] === "publish") return true;
  return false;
}
async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  if (!allowed(segments, request.method)) return Response.json({ error: "Product Factory route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });
  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  let body: BodyInit | undefined;
  if (segments.length === 3) {
    const form = await request.formData();
    const forward = new FormData();
    for (const [key, value] of form.entries()) forward.append(key, value);
    body = forward;
  } else {
    headers.set("content-type", "application/json");
  }
  try {
    const upstream = await fetch(apiBase + "/api/product-factory/" + segments.join("/"), {
      method: request.method, headers, body: body ?? await request.text(),
      cache: "no-store", signal: AbortSignal.timeout(120_000)
    });
    const responseHeaders = new Headers({ "content-type": upstream.headers.get("content-type") || "application/json", "cache-control": "no-store" });
    if (upstream.status === 204) return new Response(null, { status: 204, headers: responseHeaders });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Product Factory API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
