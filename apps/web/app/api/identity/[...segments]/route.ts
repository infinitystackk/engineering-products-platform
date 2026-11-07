export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const allowed = new Map<string, string[]>([
  ["register", ["POST"]],
  ["login", ["POST"]],
  ["logout", ["POST"]],
  ["me", ["GET"]],
  ["tenant", ["GET"]],
  ["profile", ["PUT"]],
  ["vendor-onboarding", ["GET", "POST"]],
]);

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  const path = segments.join("/");
  const methods = allowed.get(path);
  if (!methods || !methods.includes(request.method))
    return Response.json({ error: "Identity route not found or method not allowed." }, { status: 404, headers: { "cache-control": "no-store" } });

  const apiBase = (process.env.PLATFORM_API_URL || "http://localhost:8080").replace(/\/$/, "");
  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (request.method !== "GET") headers.set("content-type", "application/json");

  try {
    const upstream = await fetch(`${apiBase}/api/identity/${path}`, {
      method: request.method,
      headers,
      body: request.method === "GET" ? undefined : await request.text(),
      cache: "no-store",
      signal: AbortSignal.timeout(8_000),
    });
    const responseHeaders = new Headers({
      "content-type": upstream.headers.get("content-type") || "application/json",
      "cache-control": "no-store",
    });
    const setCookie = upstream.headers.get("set-cookie");
    if (setCookie) responseHeaders.set("set-cookie", setCookie);
    if (upstream.status === 204) return new Response(null, { status: 204, headers: responseHeaders });
    return new Response(await upstream.arrayBuffer(), { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Identity API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
export async function PUT(request: Request, context: RouteContext) { return proxy(request, context); }
