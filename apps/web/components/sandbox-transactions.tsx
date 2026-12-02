"use client";

import { useEffect, useState } from "react";

type Order = { id: string; priceMinorUnits: number; currency: string; paymentStatus: string };
type Fee = { purchaseId: string; kind: string; amountMinorUnits: number; currency: string };
type Transactions = { orders: Order[]; ledger: Fee[] };
const endpoint = "/api/commerce/sandbox/admin/orders";

export default function SandboxTransactions() {
  const [data, setData] = useState<Transactions>();
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);

  async function refresh() {
    const response = await fetch(endpoint, { cache: "no-store" });
    if (!response.ok) throw new Error(`Transaction review is unavailable (HTTP ${response.status}).`);
    setData(await response.json() as Transactions);
  }

  useEffect(() => { void refresh().catch(error => setNotice(error.message)); }, []);

  async function refund(id: string) {
    if (!window.confirm("Request a full Stripe sandbox refund for this order?")) return;
    setBusy(true);
    try {
      const response = await fetch(`${endpoint}/${id}/refund`, {
        method: "POST", headers: { "x-marketplace-action": "sandbox" }, cache: "no-store",
      });
      if (!response.ok) throw new Error(`Refund request failed (HTTP ${response.status}).`);
      setNotice("Refund requested. Completion awaits a verified Stripe callback.");
      await refresh();
    } catch (error) {
      setNotice(error instanceof Error ? error.message : "Refund request failed.");
    } finally {
      setBusy(false);
    }
  }

  return <main className="account-page">
    <section className="account-card">
      <h1>Sandbox transactions</h1>
      <button type="button" onClick={() => void refresh().catch(error => setNotice(error.message))}>Refresh transactions</button>
      {notice && <p role="status">{notice}</p>}
      {data?.orders.length === 0 && <p>No sandbox orders.</p>}
      <ul>{data?.orders.map(order => <li key={order.id}>
        <p><strong>{order.id}</strong> · {order.currency} {order.priceMinorUnits} minor units · {order.paymentStatus}</p>
        <ul>{data.ledger.filter(fee => fee.purchaseId === order.id).map(fee =>
          <li key={fee.kind}>{fee.kind} · {fee.currency} {fee.amountMinorUnits} minor units</li>)}</ul>
        {order.paymentStatus === "sandbox-completed" &&
          <button type="button" disabled={busy} onClick={() => void refund(order.id)}>Request full refund</button>}
      </li>)}</ul>
    </section>
  </main>;
}
