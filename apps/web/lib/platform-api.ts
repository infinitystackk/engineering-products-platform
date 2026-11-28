/** Resolve the server-side upstream at request time, including in standalone builds. */
export function platformApiBase(): string {
  const value = process.env.PLATFORM_API_URL?.trim();
  const url = value ? URL.parse(value) : null;
  if (!url || !["http:", "https:"].includes(url.protocol) || url.username || url.password ||
      url.pathname !== "/" || url.search || url.hash) {
    throw new Error("PLATFORM_API_URL must be configured as an HTTP(S) origin.");
  }
  return url.origin;
}
