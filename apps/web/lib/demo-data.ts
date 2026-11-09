export type ProductId = "mlops" | "aiops" | "dbops" | "llmops" | "devops" | "argocd" | "helm" | "monitoring" | "iac" | "kubernetes" | "dataops";

export type ProductDefinition = {
  id: ProductId; name: string; group: string; glyph: string; tagline: string;
  description: string; accent: string; capabilities: string[];
};

export const products: ProductDefinition[] = [
  { id:"dataops",name:"DataOps",group:"AI & Data",glyph:"▥",tagline:"Data pipeline lifecycle",description:"Version batch data pipelines, validate connector and quality contracts, and prepare multi-cloud delivery.",accent:"#78c9b7",capabilities:["Pipeline registry","Data contracts","Quality rules","Azure / AWS / GCP"] },
  { id:"mlops",name:"MLOps",group:"AI & Data",glyph:"⌬",tagline:"Model lifecycle",description:"Track experiments, govern model versions and move evaluated models into deployment.",accent:"#b69cff",capabilities:["Model registry","Experiment tracking","Training pipelines","Drift monitoring"] },
  { id:"aiops",name:"AIOps",group:"Operations",glyph:"✳",tagline:"Intelligent operations",description:"Correlate operational signals, investigate incidents and coordinate safe remediation.",accent:"#f5a66b",capabilities:["Incident correlation","Anomaly detection","Root cause analysis","Remediation"] },
  { id:"dbops",name:"DBOps",group:"Data",glyph:"▤",tagline:"Database operations",description:"Understand database health, query performance, backup posture and capacity.",accent:"#72c9c1",capabilities:["Database inventory","Query insights","Backup operations","Capacity planning"] },
  { id:"llmops",name:"LLMOps",group:"AI & Data",glyph:"✧",tagline:"LLM application lifecycle",description:"Manage model providers, prompt versions, evaluation quality and token economics.",accent:"#d69af4",capabilities:["Provider catalog","Prompt registry","Evaluation runs","Cost analytics"] },
  { id:"devops",name:"DevOps",group:"Delivery",glyph:"⌘",tagline:"Continuous delivery",description:"Orchestrate builds, quality gates, release promotion and deployment history.",accent:"#8eb5ff",capabilities:["Pipeline runs","Build history","Environments","Release promotion"] },
  { id:"argocd",name:"ArgoCD",group:"Delivery",glyph:"⎈",tagline:"GitOps control",description:"Track desired and live state, synchronize applications and recover from drift.",accent:"#f09caa",capabilities:["Application inventory","Sync status","Drift detection","Rollback"] },
  { id:"helm",name:"Helm",group:"Delivery",glyph:"◈",tagline:"Kubernetes packaging",description:"Manage chart versions, configure values and operate release lifecycles.",accent:"#8fc9ee",capabilities:["Chart catalog","Values editor","Release history","Upgrade & rollback"] },
  { id:"monitoring",name:"Monitoring",group:"Operations",glyph:"◉",tagline:"Observability",description:"Explore service signals, logs, alert state and service-level objectives.",accent:"#8dd6a8",capabilities:["Metrics explorer","Logs","Alert management","SLOs"] },
  { id:"kubernetes",name:"Kubernetes Management",group:"Operations",glyph:"⎈",tagline:"Cluster operations",description:"Connect clusters securely and inspect live namespaces, nodes, pods and deployments.",accent:"#8fc9ee",capabilities:["Cluster connections","Live inventory","Node health","Workload visibility"] },
  { id:"iac",name:"Infrastructure as Code",group:"Cloud",glyph:"⌁",tagline:"Cloud foundations",description:"Compose provider-aware infrastructure plans and review resource changes safely.",accent:"#e5c779",capabilities:["Azure / AWS / GCP","Module catalog","Plan review","Drift visibility"] }
];

export const environments = ["Development","Test","Staging","Production"];
export const projects = ["Platform Core","Payments Sandbox","AI Research","Data Services"];

export const initialActivity = [
  { id:"a1",title:"Cloud foundation validation completed",detail:"IaC · Azure · Development",time:"2 min ago",tone:"success" },
  { id:"a2",title:"Model evaluation finished",detail:"MLOps · fraud-detection-v3",time:"8 min ago",tone:"info" },
  { id:"a3",title:"API latency alert acknowledged",detail:"Monitoring · checkout-api",time:"14 min ago",tone:"warning" },
  { id:"a4",title:"Release promoted to staging",detail:"DevOps · platform-api 2.8.0",time:"26 min ago",tone:"success" }
];

export const chartSeries = {
  traffic:[34,42,38,51,47,60,55,64,58,72,68,78,74,83,76,91,84,96],
  latency:[48,43,46,52,45,40,44,37,42,34,38,31,35,28,33,25,30,27],
  quality:[61,65,63,68,72,69,75,78,76,82,79,86,84,89,87,92,90,94],
  usage:[22,28,25,35,31,40,38,48,44,53,50,61,57,66,63,72,69,78]
};
