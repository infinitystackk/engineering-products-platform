"use client";

import { useState } from "react";

export default function MarketplaceReportButton({ slug }: { slug: string }) {
  const [open, setOpen] = useState(false);
  const [category, setCategory] = useState("security");
  const [details, setDetails] = useState("");
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState("");

  async function submit() {
    setBusy(true); setMessage("");
    try {
      const response = await fetch("/api/marketplace/products/" + encodeURIComponent(slug) + "/reports", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ category, details }), cache: "no-store"
      });
      if (response.status === 401) {
        window.location.assign("/account?returnTo=" + encodeURIComponent("/catalogue/" + slug));
        return;
      }
      const payload = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(payload.error || "Report could not be submitted.");
      setMessage("Report received. A moderator will review it.");
      setDetails(""); setOpen(false);
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "Report could not be submitted.");
    } finally { setBusy(false); }
  }

  return <div className="marketplace-report">
    {!open
      ? <button type="button" className="btn" onClick={() => setOpen(true)}>Report a concern</button>
      : <section aria-label="Report listing concern">
          <label htmlFor="report-category">Concern type</label>
          <select id="report-category" value={category} onChange={event => setCategory(event.target.value)}>
            <option value="security">Security or exposed secrets</option>
            <option value="infringement">Intellectual property / infringement</option>
            <option value="misleading">Misleading product information</option>
            <option value="privacy">Privacy or personal data</option>
            <option value="other">Other</option>
          </select>
          <label htmlFor="report-details">Details</label>
          <textarea id="report-details" maxLength={2000} rows={4} value={details} onChange={event => setDetails(event.target.value)} placeholder="Describe the issue. Do not include credentials or private customer data." />
          <button type="button" disabled={busy || details.trim().length === 0} onClick={submit}>{busy ? "Submitting…" : "Submit report"}</button>
          <button type="button" className="btn" disabled={busy} onClick={() => setOpen(false)}>Cancel</button>
        </section>}
    {message && <p role="status">{message}</p>}
  </div>;
}
