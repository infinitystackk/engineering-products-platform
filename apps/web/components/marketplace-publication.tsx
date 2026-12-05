"use client";
import { useEffect, useState } from "react";

type Release = { releaseId: string; name: string; version: string; sha256: string; malwareScanStatus: string };
const endpoint = "/api/marketplace/reviews";

export default function MarketplacePublication() {
  const [releases, setReleases] = useState<Release[]>([]);
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  async function refresh() {
    const response = await fetch(`${endpoint}/approved-for-publication`, { cache: "no-store" });
    if (!response.ok) throw new Error(`Publisher queue unavailable (HTTP ${response.status}).`);
    setReleases(await response.json() as Release[]);
  }
  useEffect(() => { void refresh().catch(error => setNotice(error.message)); }, []);
  async function publish(release: Release) {
    if (!window.confirm(`Publish ${release.name} version ${release.version}?`)) return;
    setBusy(true);
    try {
      const response = await fetch(`${endpoint}/${release.releaseId}/publish`, { method: "POST" });
      const result = await response.json();
      if (!response.ok) throw new Error(result.error || result.title || `Publication failed (HTTP ${response.status}).`);
      setNotice("Release published.");
      await refresh();
    } catch (error) {
      setNotice(error instanceof Error ? error.message : "Publication failed.");
    } finally { setBusy(false); }
  }
  return <main className="review-page"><section className="review-shell">
    <h1>Release publication</h1>
    <p>Only approved releases can be published by a separate publisher.</p>
    {notice && <p role="status">{notice}</p>}
    <ul>{releases.map(release => <li key={release.releaseId}>
      <h2>{release.name} · v{release.version}</h2>
      <p>SHA-256 <code>{release.sha256}</code></p>
      <p>Malware evidence: {release.malwareScanStatus}</p>
      <button type="button" disabled={busy} onClick={() => void publish(release)}>Publish approved release</button>
    </li>)}</ul>
  </section></main>;
}
