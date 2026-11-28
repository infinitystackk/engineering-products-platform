import { createServer } from "node:http";

const port = Number(process.env.PLAYWRIGHT_API_PORT);

createServer((request, response) => {
  const path = request.url?.split("?", 1)[0] ?? "";
  if (request.method === "GET" && (path === "/health/live" || path === "/health/ready")) {
    response.writeHead(200).end("Healthy");
    return;
  }
  if (request.method === "GET" && (path === "/api/catalogue/products" || path === "/api/catalogue/products/categories")) {
    response.writeHead(200, { "content-type": "application/json" }).end("[]");
    return;
  }
  if (request.method === "GET" && path === "/api/catalogue/products/search") {
    response.writeHead(200, { "content-type": "application/json" })
      .end(JSON.stringify({ items: [], page: 1, pageSize: 12, totalCount: 0, totalPages: 0 }));
    return;
  }
  if (path === "/api/identity/me" || path.startsWith("/api/commerce/") ||
      path.startsWith("/api/marketplace/") || path.startsWith("/api/product-factory/")) {
    response.writeHead(401).end();
    return;
  }
  response.writeHead(404).end();
}).listen(port, "127.0.0.1");
