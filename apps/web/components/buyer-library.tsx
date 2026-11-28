"use client";

import { useEffect, useState } from "react";
import MarketplaceDownloadButton from "@/components/marketplace-download-button";

type DownloadHistoryItem = { id: string; productReleaseId: string; slug: string; productName: string; version: string; outcome: "succeeded" | "denied"; occurredAtUtc: string };

type LibraryItem = {
  entitlementId: string;
  productReleaseId: string;
  slug: string;
  productName: string;
  version: string;
  acquiredAtUtc: string;
  status: "active" | "revoked";
};

export default function BuyerLibrary() {
  const [items, setItems] = useState<LibraryItem[]>([]);
  const [history, setHistory] = useState<DownloadHistoryItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [signedIn, setSignedIn] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    Promise.all([
      fetch("/api/marketplace/library", { cache: "no-store" }),
      fetch("/api/marketplace/download-history", { cache: "no-store" })
    ])
      .then(async ([response, historyResponse]) => {
        if (response.status === 401) { if (active) setSignedIn(false); return { libraryItems: [], historyItems: [] }; }
        if (!response.ok) throw new Error("Your library could not be loaded.");
        if (!historyResponse.ok) throw new Error("Your download history could not be loaded.");
        const libraryItems = await response.json() as LibraryItem[];
        const historyItems = await historyResponse.json() as DownloadHistoryItem[];
        return { libraryItems, historyItems };
      })
      .then(result => { if (active) { setItems(result.libraryItems); setHistory(result.historyItems); } })
      .catch(cause => { if (active) setError(cause instanceof Error ? cause.message : "Your library could not be loaded."); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  return <main className="buyer-library">
    <header className="site-header">
      <a className="brand" href="/"><span className="brand-mark">EX</span><span>Enginexa<span className="brand-muted"> Engineering the next generation.</span></span></a>
      <nav aria-label="Main navigation"><a href="/products">Catalogue</a><a href="/account">Account</a></nav>
    </header>
    <section className="buyer-library-hero">
      <span className="eyebrow">YOUR ENGINEERING COLLECTION</span>
      <h1>Buyer library<span>.</span></h1>
      <p>Your free acquisitions, tied to the exact published release you received.</p>
    </section>
    {loading ? <p role="status">Loading your library…</p>
      : !signedIn ? <section className="state-panel"><strong>Sign in to view your library.</strong><p>Your acquired engineering solutions are linked to your account.</p><a href="/account?returnTo=%2Flibrary">Sign in ↗</a></section>
      : error ? <p role="alert">{error}</p>
      : items.length === 0 ? <section className="state-panel"><strong>Your library is empty.</strong><p>Browse the catalogue and add a free engineering solution to get started.</p><a href="/products">Explore products ↗</a></section>
      : <section className="buyer-library-list" aria-label="Acquired products">
          {items.map(item => <article className="buyer-library-item" key={item.entitlementId}>
            <div><span className="eyebrow">{item.status === "active" ? "AVAILABLE RELEASE" : "ACCESS REVOKED"}</span>
              <h2>{item.productName}</h2><p>{item.slug} · Version {item.version}</p>
              <small>Acquired {new Date(item.acquiredAtUtc).toLocaleDateString()}</small>
            </div>
            <div>{item.status === "active"
              ? <MarketplaceDownloadButton releaseId={item.productReleaseId} fileName={item.slug + "-" + item.version + ".zip"} />
              : <span>Unavailable</span>}</div>
          </article>)}
        </section>}
    {!loading && signedIn && !error && <section className="buyer-download-history">
      <h2>Download history</h2>
      {history.length === 0 ? <p>No download attempts yet.</p> : <ol>{history.map(item => <li key={item.id}>
        <span>{item.productName} · v{item.version}</span>
        <strong className={item.outcome === "succeeded" ? "download-success" : "download-denied"}>{item.outcome === "succeeded" ? "Downloaded" : "Access denied"}</strong>
        <small>{new Date(item.occurredAtUtc).toLocaleString()}</small>
      </li>)}</ol>}
    </section>}
  </main>;
}
