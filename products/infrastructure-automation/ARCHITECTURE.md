# Azure deployment architecture

Each workload root has its own state and consumes approved foundation IDs as explicit inputs. No root reads another root's remote state or takes ownership of the customer resource group. Independent roots avoid coupling upgrades to unrelated services.

```mermaid
flowchart TD
    identities["Exact-subject CI identities"] --> backend["Private Azure Blob state"]
    identities --> foundation["Environment foundation"]
    foundation --> containers["Optional private AKS and ACR"]
    foundation --> app["Optional private App Service"]
    foundation --> data["Optional private SQL and PostgreSQL"]
    foundation --> messaging["Optional private Service Bus and Event Hubs"]
    foundation --> logs["Central Log Analytics"]
```

The separate bootstrap state must be managed by a customer administrator. Dev, Test, Staging and Production use dedicated containers and distinct state keys. Review access, address space, names and quotas before planning. App Service, AKS and data services have distinct subnet requirements. Private endpoints need linked DNS zones and routing to private runners. See the stack guides for resource ownership and approved identities.

Missing service families are listed in [OPERATIONS.md](OPERATIONS.md). A validated provider schema is not proof of availability, live RBAC or network access.
