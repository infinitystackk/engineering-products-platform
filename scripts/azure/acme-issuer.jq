{
  apiVersion: "cert-manager.io/v1",
  kind: "ClusterIssuer",
  metadata: {name: $name},
  spec: {
    acme: {
      server: "https://acme-v02.api.letsencrypt.org/directory",
      privateKeySecretRef: {name: "letsencrypt-production-account"},
      solvers: [{http01: {ingress: {ingressClassName: $class}}}]
    }
  }
}
| if $email != "" then .spec.acme.email = $email else . end
