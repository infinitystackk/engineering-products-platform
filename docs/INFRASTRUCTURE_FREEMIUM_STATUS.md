# Infrastructure free-only MVP status

- Customer free demo: authenticated customers can download up to three selected modules for one provider. The limit is enforced in the API and generator, not only in the browser.
- Customer free demo packages deliberately exclude the original full provider root and complete provider-source bundle.
- Full provider source export is an internal engineering/validation artifact only during the free-only MVP. It preserves the complete original provider root, typed variables, provider/backend/version configuration, environment examples and all modules. It is not exposed by the customer API or UI.
- The customer-facing full provider bundle endpoint remains unavailable. No checkout, payment forms/providers/webhooks, orders, entitlements for paid infrastructure bundles, or mock payment flows are enabled.
- The internal provider-export validation workflow generates archives for Azure (19 modules), AWS (16) and Google Cloud (16) from pinned source revision `9edf5fb13b0fcd230f8dad406320202f513da6c6`; it validates the exact extracted archives with Terraform fmt/init/validate and publishes a short-lived CI artifact with a validation report. This remains pending until the workflow actually passes.
- No Terraform plan/apply/destroy, cloud credentials, cloud API calls or cloud provisioning are used by export validation.
- Infrastructure remains In Progress until exact archive validation passes and separate product, marketplace and customer end-to-end gates are completed.
