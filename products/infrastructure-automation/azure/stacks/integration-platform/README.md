# Private Azure messaging

Use this optional root for private Service Bus Premium and/or Event Hubs Standard in the selected environment. Both disable SAS and public access. The local stack owns the enabled namespaces, the `application` queue or event hub, private endpoints, zone groups, and entity-level managed identity data roles. Neither runtime clients nor deployments receive root keys from this package.

## Configure

Use a separate `integration-platform` backend key within the environment. Supply an existing resource group, private endpoint subnet, and a linked `privatelink.servicebus.windows.net` private DNS zone. This root does not create the shared network or own the DNS zone. Register `Microsoft.ServiceBus`, `Microsoft.EventHub`, and `Microsoft.Network` first. The provisioning identity needs rights limited to the intended scopes and may delegate only the approved data sender/receiver roles to the supplied managed identities.

Copy the example tfvars to a private configuration file, replace placeholder values, and omit the service blocks you do not want. Omitting `messaging` provisions nothing. Both enabled services incur ongoing charges. Service Bus private endpoints require Premium and capacity of one messaging unit is still a paid service. Review throughput, Event Hubs partition count, initial retention, region and quotas.

Supply Entra object IDs of existing managed identities in the appropriate sender/receiver sets. Use those identities with the Azure SDK or a customer-approved identity chain on a private network. Runtime access is granted at the queue or Event Hub entity scope. The Terraform deployment identity is not the sender or receiver. The defaults assign no runtime identities.

## Operate

Test DNS from both the publisher and consumer. Verify a sender can send but cannot receive, a receiver can receive but cannot send, and network access outside the private path is denied. Use a harmless message ID to verify duplicate handling and dead-letter behavior with the real Service Bus service. For Event Hubs, verify checkpoint recovery and downstream idempotency separately; the stack deliberately does not provision a checkpoint store or choose a consumption protocol.

The packaged mocked plans verify that public and SAS authentication remain disabled and that the chosen assignments and endpoint counts match the inputs. Actual Azure delivery, network isolation, and RBAC require a disposable environment and are not established by mocked plans.
