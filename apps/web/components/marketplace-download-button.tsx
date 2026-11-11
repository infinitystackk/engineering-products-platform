"use client";

import { useState } from "react";

export default function MarketplaceDownloadButton({ releaseId, fileName }: { releaseId: string; fileName: string }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function download() {
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/marketplace/releases/" + releaseId + "/download", { cache: "no-store" });
      if (response.status === 401) {
        window.location.assign("/account?returnTo=" + encodeURIComponent("/library"));
        return;
      }
      if (!response.ok) {
        const payload = await response.json().catch(() => ({}));
        throw new Error(payload.error || (response.status === 404
          ? "This release is unavailable or your access has been revoked."
          : "The release could not be downloaded. Please try again."));
      }
      const blob = await response.blob();
      const objectUrl = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = objectUrl;
      anchor.download = fileName;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "The release could not be downloaded.");
    } finally {
      setBusy(false);
    }
  }

  return <div className="marketplace-download">
    <button type="button" onClick={download} disabled={busy}>{busy ? "Preparing ZIP…" : "Download ZIP ↓"}</button>
    {error && <p role="alert">{error}</p>}
  </div>;
}
