"use client";

import { useEffect, useState } from "react";

type Purchase = {
  purchaseId: string;
  productSlug: string;
  productName: string;
  version: string;
  priceMinorUnits: number;
  currency: string;
  paymentStatus: string;
  hasActiveEntitlement: boolean;
  expiresAtUtc: string | null;
};

type PurchaseResult = {
  productSlug: string;
  paymentStatus: string;
  isSimulation: boolean;
  notice: string;
};

async function responseError(response: Response) {
  const body = await response.json().catch(() => ({})) as { error?: string; title?: string };
  return body.error || body.title || `Request failed with HTTP ${response.status}.`;
}

export function DevelopmentPurchase({ slug, formattedPrice, sandbox = false, preview = false }: { slug: string; formattedPrice: string; sandbox?: boolean; preview?: boolean }) {
  const [hasEntitlement, setHasEntitlement] = useState(false);
  const [signedIn, setSignedIn] = useState<boolean | null>(null);
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    fetch("/api/commerce/purchases", { cache: "no-store" })
      .then(async response => {
        if (response.status === 401) { if (active) setSignedIn(false); return [] as Purchase[]; }
        if (!response.ok) throw new Error(await responseError(response));
        if (active) setSignedIn(true);
        return await response.json() as Purchase[];
      })
      .then(purchases => {
        if (active) setHasEntitlement(purchases.some(item => item.productSlug === slug && item.hasActiveEntitlement));
      })
      .catch(() => undefined);
    return () => { active = false; };
  }, [slug]);

  const purchase = async () => {
    setBusy(true);
    setMessage("");
    try {
      const path = sandbox ? "sandbox/checkout" : "purchases";
      const response = await fetch(`/api/commerce/${path}/${encodeURIComponent(slug)}`, {
        method: "POST",
        headers: sandbox ? { "x-marketplace-action": "sandbox" } : undefined,
        cache: "no-store",
      });
      if (!response.ok) throw new Error(await responseError(response));
      if (sandbox) {
        const { checkoutUrl } = await response.json() as { checkoutUrl: string };
        const url = new URL(checkoutUrl);
        if (url.origin !== "https://checkout.stripe.com") throw new Error("Unexpected checkout URL.");
        window.location.assign(url.href);
        return;
      }
      const result = await response.json() as PurchaseResult;
      if (!result.isSimulation || result.paymentStatus !== "simulation-only")
        throw new Error("The server did not return the required simulation-only payment status.");
      setHasEntitlement(true);
      setMessage(result.notice);
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "The development purchase could not be completed.");
    } finally {
      setBusy(false);
    }
  };

  return <section className="development-purchase" aria-label="Development checkout">
    <strong>{sandbox ? "Stripe sandbox checkout" : preview ? "Hosted preview · simulation" : "Development checkout · simulation"}</strong>
    <p>{hasEntitlement ? "This account has an active release entitlement." : sandbox ? `Listed price ${formattedPrice}. Use a Stripe test card.` : `Listed price ${formattedPrice}. This simulation collects no money.`}</p>
    {signedIn === false ? <a className="primary-link" href="/account">Sign in to continue <span aria-hidden="true">↗</span></a> : hasEntitlement
      ? <a className="primary-link" href={`/api/commerce/downloads/${encodeURIComponent(slug)}`}>Download entitled release <span aria-hidden="true">↓</span></a>
      : <button className="primary-link" type="button" onClick={() => void purchase()} disabled={busy || signedIn === null}>{busy ? "Preparing checkout…" : signedIn === null ? "Checking account…" : sandbox ? "Open sandbox checkout" : "Create simulated purchase"}</button>}
    <a className="development-purchase-history" href="/account#purchase-history">Purchase history ↗</a>
    {message && <p role="status">{message}</p>}
    <p className="development-purchase-note">{sandbox ? "Payment status is updated only after Stripe confirms the payment." : "No card details are requested. The API records a simulated purchase."}</p>
  </section>;
}

export function PurchaseHistory() {
  const [items, setItems] = useState<Purchase[] | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    fetch("/api/commerce/purchases", { cache: "no-store" })
      .then(async response => {
        if (response.status === 401) return [] as Purchase[];
        if (!response.ok) throw new Error(await responseError(response));
        return await response.json() as Purchase[];
      })
      .then(value => { if (active) setItems(value); })
      .catch(value => { if (active) setError(value instanceof Error ? value.message : "Purchase history is unavailable."); });
    return () => { active = false; };
  }, []);

  if (items === null && !error) return <section id="purchase-history" className="purchase-history"><h2>Purchase history</h2><p>Loading purchase history…</p></section>;
  return <section id="purchase-history" className="purchase-history">
    <h2>Purchase history</h2>
    {error ? <p role="alert">{error}</p> : items?.length ? <ul>{items.map(item => <li key={item.purchaseId}>
      <div><strong>{item.productName} · v{item.version}</strong><span>{item.paymentStatus === "simulation-only" ? "Development simulation · no payment collected" : item.paymentStatus}</span></div>
      <a href={item.hasActiveEntitlement ? `/api/commerce/downloads/${encodeURIComponent(item.productSlug)}` : undefined} aria-disabled={!item.hasActiveEntitlement}>
        {item.hasActiveEntitlement ? "Download release ↓" : "Entitlement inactive"}
      </a>
    </li>)}</ul> : <p>No purchases yet.</p>}
  </section>;
}
