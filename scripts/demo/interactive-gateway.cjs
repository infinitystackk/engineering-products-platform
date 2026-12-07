/* Public entry point for the isolated simulated marketplace. Never point this at production. */
const http = require("node:http");
const fs = require("node:fs");

const slug = "[a-z0-9]+(?:-[a-z0-9]+)*";
const id = "[a-fA-F0-9-]{36}";
const pages = new RegExp(`^/(?:catalogue|products(?:/${slug})?|about|account|console/marketplace/(?:products|reviews|publication))?$`);
const assets = /^\/(?:_next\/static\/[A-Za-z0-9_./-]+|products\/[a-z0-9-]+\.svg|favicon\.ico)$/;
const reads = new RegExp(`^/api/(?:platform/status|health/live|identity/me|commerce/(?:purchases(?:/${id})?|downloads/${slug})|marketplace/(?:owner/products(?:/csrf-token|/${id})?|reviews(?:/approved-for-publication|/${id}/history)?))$`);
const writes = new RegExp(`^/api/(?:identity/(?:login|logout)|commerce/purchases/${slug}|marketplace/(?:owner/products(?:/${id}(?:/releases(?:/${id}/submit)?)?)?|reviews/${id}/(?:approve|reject|request-changes|publish)))$`);
const edit = new RegExp(`^/api/marketplace/owner/products/${id}$`);

function createGateway(webPort, hostname) {
  return http.createServer((request, response) => {
    function deny(status) {
      response.writeHead(status, { "cache-control": "no-store" });
      response.end("Unavailable in this demo");
    }
    const host = hostname();
    if (!/^[a-z0-9-]+\.trycloudflare\.com$/.test(host) || request.headers.host !== host) return deny(421);
    const target = request.url ?? "";
    if (!target.startsWith("/") || target.startsWith("//") || /[\\%]/.test(target.split("?")[0])) return deny(400);
    const path = target.split("?")[0];
    if (path.split("/").some(part => part === "." || part === "..")) return deny(400);
    const method = request.method;
    const read = method === "GET" || method === "HEAD";
    const write = method === "POST" ? writes.test(path) : method === "PUT" && edit.test(path);
    if (!(read && (pages.test(path) || assets.test(path) || reads.test(path))) && !write) return deny(404);
    if (write && request.headers.origin !== `https://${host}`) return deny(403);
    if (read && (request.headers["transfer-encoding"] || Number(request.headers["content-length"] ?? 0))) return deny(400);
    if (write && (request.headers["transfer-encoding"] ||
        !/^\d{1,7}$/.test(request.headers["content-length"] ?? "0") ||
        Number(request.headers["content-length"] ?? 0) > 2 * 1024 * 1024)) return deny(413);

    const headers = {};
    for (const key of ["cookie", "content-type", "content-length", "x-csrf-token"]) {
      if (request.headers[key]) headers[key] = request.headers[key];
    }
    const upstream = http.request({
      hostname: "127.0.0.1", port: webPort, path: target, method, headers, timeout: 20_000,
    }, incoming => {
      const outgoing = { "x-robots-tag": "noindex, nofollow", "x-content-type-options": "nosniff",
        "cache-control": assets.test(path) ? "public, max-age=3600" : "no-store" };
      for (const key of ["content-type", "content-length", "content-disposition"]) {
        if (incoming.headers[key]) outgoing[key] = incoming.headers[key];
      }
      if (incoming.headers["set-cookie"])
        outgoing["set-cookie"] = incoming.headers["set-cookie"].map(cookie =>
          /;\s*secure(?:;|$)/i.test(cookie) ? cookie : `${cookie}; Secure`);
      response.writeHead(incoming.statusCode, outgoing);
      incoming.pipe(response);
    });
    upstream.on("timeout", () => upstream.destroy());
    upstream.on("error", () => { if (!response.headersSent) deny(502); else response.destroy(); });
    request.on("aborted", () => upstream.destroy());
    request.pipe(upstream);
  });
}

if (require.main === module) {
  const [webPort, gatewayPort, hostFile] = process.argv.slice(2);
  if (![webPort, gatewayPort].every(port => /^\d{4,5}$/.test(port ?? "")) || !hostFile)
    throw new Error("Usage: node interactive-gateway.cjs WEB_PORT GATEWAY_PORT APPROVED_HOST_FILE");
  createGateway(webPort, () => {
    try { return fs.readFileSync(hostFile, "utf8").trim(); }
    catch { return ""; }
  }).listen(Number(gatewayPort), "127.0.0.1");
}
module.exports = { createGateway };
