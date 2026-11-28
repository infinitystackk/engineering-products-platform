import { platformApiBase } from "@/lib/platform-api";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

export async function GET() {

  try {
    const apiBase = platformApiBase();
    const response = await fetch(`${apiBase}/api/iac/catalogue`, {
      cache: "no-store",
      signal: AbortSignal.timeout(5_000),
    });
    return new Response(await response.text(), {
      status: response.status,
      headers: { "content-type": "application/json", "cache-control": "no-store" },
    });
  } catch {
    return Response.json({ error: "Infrastructure API is unavailable." }, { status: 503 });
  }
}
