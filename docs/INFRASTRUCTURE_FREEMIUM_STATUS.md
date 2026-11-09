# Infrastructure freemium delivery note

- Free demo: authenticated customers can download up to three selected modules for one provider. The limit is enforced in the API and generator, not only in the browser.
- Free demo packages deliberately exclude the original full provider root and complete provider-source bundle.
- Full provider template: $20 one-time, displayed in the Infrastructure UI. The full export endpoint returns HTTP 402 until a checkout provider, verified payment callback/webhook, persisted order and entitlement check are implemented.
- No payment is collected and no full paid archive is delivered until payment verification exists.
- Terraform export validation remains explicitly NOT RUN unless an isolated CI validation job produces evidence. No plan/apply/destroy or cloud provisioning is enabled.
- Infrastructure remains In Progress until the paid order/entitlement/download flow, isolated export validation, CI, and customer end-to-end walkthrough are verified.
