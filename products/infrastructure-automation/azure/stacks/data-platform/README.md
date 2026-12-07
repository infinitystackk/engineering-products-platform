# Private Azure data platform

Use this optional root to deploy Azure SQL Database and PostgreSQL Flexible Server 16 in a customer-owned Azure environment. Public access and database-password authentication are disabled. The stack provisions the database control plane and assigns the specified Entra administrators. No connection strings, database passwords, or Entra access tokens enter Terraform state through these inputs.

## Dependencies and ownership

- Use a distinct `data-platform` backend key in the selected environment. The resource group and shared network are inputs, and this root does not take ownership of either.
- SQL needs an existing endpoint-capable subnet and the `privatelink.database.windows.net` private DNS zone linked to every consuming VNet. This root owns the logical server, application database, private endpoint, and its zone group.
- PostgreSQL needs an existing subnet delegated to `Microsoft.DBforPostgreSQL/flexibleServers` and an existing linked private DNS zone ending in `.postgres.database.azure.com`. Check service reachability and DNS before reviewing the plan. This root owns the server, application database, and Entra administrator association.
- Register the relevant providers first. Scope the deployment identity to the selected environment resource group, subnet write/join and private DNS permissions at approved scopes, and provisioning permissions for the services. Allow cross-group network and DNS access only when the reviewed resource IDs require it. The Entra administrator principal must already exist in the tenant.

## Configure and validate

Copy `optional-services.tfvars.json.example` to a private configuration file and replace every placeholder. Include only the `sql` and/or `postgres` sections that you intend to deploy. Without these sections, no databases are provisioned. Azure SQL and PostgreSQL Flexible Server both incur ongoing compute, storage and backup costs. Validate Azure regions, SKU availability and budget before reviewing any apply.

The example targets a test environment. Production requires fourteen or more days of retention, geo-redundant backup, and for PostgreSQL a zonal non-Burstable configuration with zone-redundant HA. Confirm the selected region has the desired features. Following the top-level reviewed-plan procedure prevents production apply from using a test backend or unreviewed configuration. The package’s local evidence comes from mocked plans, not an Azure creation or restore.

## Workload authentication

Configure the database client to acquire short-lived Entra tokens using its own managed identity. Use the output FQDN, TLS, the database name `application`, and a private network route. The Terraform Entra administrator is for provisioning database authorization; never reuse it as the application's runtime principal.

Database schema and role permissions are intentionally separate from ARM provisioning. Connect as the approved Entra administrator from a private runner. In Azure SQL, create a contained user from the service principal and grant only the object/schema privileges the workload needs. Prefer the documented object-ID disambiguation if display names collide. In PostgreSQL, create the role from the Entra object ID using `pgaadauth_create_principal_with_oid` in the server's `postgres` database, then connect to `application` to grant only CONNECT and the needed schema/object privileges. Treat migration privileges as a different role. Review these data-plane grants with the customer DBA. This root does not execute data-plane SQL or claim to have configured SQL client authentication end to end.

## Recovery

Record restore regions, eligible timestamp, and data-plane principal bindings before rollout. Restore to a separately named server/database and verify application queries and authorization before switching traffic. Keep the original until recovery is accepted. Import approved restored resources only after mapping exact IDs to a separate checkout and reviewing state and plan effects. Turning off an already provisioned service represents deletion rather than deactivation.
