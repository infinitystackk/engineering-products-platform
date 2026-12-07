import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ segments: string[] }> };
const allowedPaths = new Set(["register", "login", "logout", "me", "tenant"]);

async function proxy(request: Request, context: RouteContext) {
  const { segments } = await context.params;
  const path = segments.join("/");
  if (!allowedPaths.has(path)) return Response.json({ error: "Identity route not found." }, { status: 404 });

  const method = request.method;
  if ((method === "GET" && !["me", "tenant"].includes(path)) ||
      (method === "POST" && ["me", "tenant"].includes(path)))
    return Response.json({ error: "Method not allowed." }, { status: 405 });

  const headers = new Headers({ "cache-control": "no-store" });
  const cookie = request.headers.get("cookie");
  if (cookie) headers.set("cookie", cookie);
  if (method === "POST") headers.set("content-type", "application/json");
  try {
    const apiBase = platformApiBase();
    const upstream = await fetch(`${apiBase}/api/identity/${path}`, {
      method,
      headers,
      body: method === "POST" ? await request.text() : undefined,
      cache: "no-store",
      signal: AbortSignal.timeout(8_000),
    });
    const responseHeaders = new Headers({ "cache-control": "no-store" });
    const contentType = upstream.headers.get("content-type");
    if (contentType) responseHeaders.set("content-type", contentType);
    const setCookie = upstream.headers.get("set-cookie");
    if (setCookie) responseHeaders.set("set-cookie", setCookie);
    return new Response(upstream.body, { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ error: "Identity API is unavailable." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}

export async function GET(request: Request, context: RouteContext) { return proxy(request, context); }
export async function POST(request: Request, context: RouteContext) { return proxy(request, context); }
