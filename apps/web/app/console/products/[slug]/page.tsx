import EngineeringConsole from "@/components/engineering-console";
import { notFound, redirect } from "next/navigation";
import { products } from "@/lib/demo-data";

export default async function ProductConsolePage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params;
  if (["aiops", "mlops", "llmops"].includes(slug)) redirect("/ai-data");
  if (!products.some((product) => product.id === slug)) notFound();
  return <EngineeringConsole />;
}
