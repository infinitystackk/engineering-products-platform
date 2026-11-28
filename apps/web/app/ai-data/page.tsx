import AIDataCatalogue from "@/components/ai-data-catalogue";
import manifest from "../../../../products/ai-data/engineering-ai-data/PRODUCT.json";

export default function AIDataPage() {
  return <AIDataCatalogue name={manifest.name} domains={Object.keys(manifest.domains)} />;
}
