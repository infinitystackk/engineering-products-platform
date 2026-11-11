"use client";

import { useEffect, useState } from "react";

export default function MarketplaceAcquireButton({ slug }: { slug: string }) {
  const [busy, setBusy] = useState(false);
  const [acquired, setAcquired] = useState(false);
  const [revoked, setRevoked] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    fetch("/api/marketplace/library", { cache: "no-store" })
      .then(async response => response.ok ? await response.json() as Array<{ slug: string; status: string }> : [])
      .then(items => { if (!active) return; if (items.some(item => item.slug === slug && item.status === "active")) setAcquired(true); else if (items.some(item => item.slug === slug && item.status === "revoked")) setRevoked(true); })
      .catch(() => undefined);
    return () => { active = false; };
  }, [slug]);

  async function acquire() {
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/marketplace/products/" + encodeURIComponent(slug) + "/acquire", {
        method: "POST",
        cache: "no-store"
      });
      if (response.status === 401) {
        window.location.assign("/account?returnTo=" + encodeURIComponent("/catalogue/" + slug));
        return;
      }
      if (!response.ok) {
        const body = await response.json().catch(() => ({}));
        throw new Error(body.error || "Free acquisition could not be completed.");
      }
      setAcquired(true);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "Free acquisition could not be completed.");
    } finally {
      setBusy(false);
    }
  }

  return <div className="marketplace-acquire">
    {acquired
      ? <><strong role="status">Already in your library.</strong><a href="/library">Open buyer library ↗</a></>
      : revoked
        ? <strong role="status">Access to this release has been revoked. Contact support for assistance.</strong>
        : <button type="button" onClick={acquire} disabled={busy}>{busy ? "Adding…" : "Get for free"}</button>}
    {error && <p role="alert">{error}</p>}
  </div>;
}
