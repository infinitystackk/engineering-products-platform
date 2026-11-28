export type ProductId = "ai-data" | "dbops" | "devops" | "argocd" | "helm" | "monitoring" | "iac";

export type ProductDefinition = {
  id: ProductId; name: string; group: string; glyph: string; tagline: string;
  description: string; accent: string; capabilities: string[];
};

// These are product destinations and intended scope, not a claim that every capability is implemented.
export const products: ProductDefinition[] = [
  { id:"ai-data",name:"AI & Data",group:"AI & Data",glyph:"✧",tagline:"AIOps · MLOps · LLMOps · DataOps",description:"One engineering product with four solution domains and maturity reported per versioned solution.",accent:"#d69af4",capabilities:["AIOps","MLOps","LLMOps","DataOps"] },
  { id:"dbops",name:"DBOps",group:"Data",glyph:"▤",tagline:"Database operations",description:"Understand database health, query performance, backup posture and capacity.",accent:"#72c9c1",capabilities:["Database inventory","Query insights","Backup operations","Capacity planning"] },
  { id:"devops",name:"DevOps",group:"Delivery",glyph:"⌘",tagline:"Continuous delivery",description:"Orchestrate builds, quality gates, release promotion and deployment history.",accent:"#8eb5ff",capabilities:["Pipeline runs","Build history","Environments","Release promotion"] },
  { id:"argocd",name:"ArgoCD",group:"Delivery",glyph:"⎈",tagline:"GitOps control",description:"Track desired and live state, synchronize applications and recover from drift.",accent:"#f09caa",capabilities:["Application inventory","Sync status","Drift detection","Rollback"] },
  { id:"helm",name:"Helm",group:"Delivery",glyph:"◈",tagline:"Kubernetes packaging",description:"Manage chart versions, configure values and operate release lifecycles.",accent:"#8fc9ee",capabilities:["Chart catalog","Values editor","Release history","Upgrade & rollback"] },
  { id:"monitoring",name:"Monitoring",group:"Operations",glyph:"◉",tagline:"Observability",description:"Explore service signals, logs, alert state and service-level objectives.",accent:"#8dd6a8",capabilities:["Metrics explorer","Logs","Alert management","SLOs"] },
  { id:"iac",name:"Infrastructure as Code",group:"Cloud",glyph:"⌁",tagline:"Cloud foundations",description:"Compose provider-aware infrastructure plans and review resource changes safely.",accent:"#e5c779",capabilities:["Azure / AWS / GCP","Module catalog","Plan review","Drift visibility"] }
];
