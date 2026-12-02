import { notFound } from "next/navigation";
import SandboxTransactions from "@/components/sandbox-transactions";

export const dynamic = "force-dynamic";

export default function MarketplaceTransactionsPage() {
  if (process.env.MARKETPLACE_SANDBOX_ENABLED !== "true") notFound();
  return <SandboxTransactions />;
}
