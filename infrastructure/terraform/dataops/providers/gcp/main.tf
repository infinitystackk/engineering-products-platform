data "google_project" "current" {}

locals {
  has_ado_service_connection = can(regex("/sc/", var.oidc_subject))
  ci_subject = local.has_ado_service_connection
    ? split("/sc/", var.oidc_subject)[1]
    : var.oidc_subject
  ci_subject_expression = local.has_ado_service_connection
    ? "assertion.sub.split('/sc/')[1]"
    : "assertion.sub"
}

resource "google_storage_bucket" "data_lake" {
  name                        = var.bucket_name
  location                    = var.region
  uniform_bucket_level_access = true
  public_access_prevention    = "enforced"
  force_destroy               = false
  versioning {
    enabled = true
  }
  labels = var.tags
}

resource "google_bigquery_dataset" "dataops" {
  dataset_id                 = var.dataset_id
  location                   = var.region
  delete_contents_on_destroy = false
  labels                     = var.tags
}

resource "google_iam_workload_identity_pool" "dataops" {
  workload_identity_pool_id = var.workload_identity_pool_id
  display_name              = "DataOps CI workload identity"
  description               = "OIDC federation for DataOps deployments"
}

resource "google_iam_workload_identity_pool_provider" "ci" {
  workload_identity_pool_id          = google_iam_workload_identity_pool.dataops.workload_identity_pool_id
  workload_identity_pool_provider_id = var.workload_identity_provider_id
  display_name                       = "DataOps CI OIDC provider"
  attribute_mapping = {
    "google.subject"       = local.ci_subject_expression
    "attribute.ci_subject" = local.ci_subject_expression
  }
  attribute_condition = "assertion.sub == '${var.oidc_subject}'"
  oidc {
    issuer_uri        = var.oidc_issuer
    allowed_audiences = [var.oidc_audience]
  }
}

resource "google_service_account" "dataops_ci" {
  account_id   = var.service_account_id
  display_name = "DataOps CI deployment identity"
}

resource "google_service_account_iam_member" "workload_identity" {
  service_account_id = google_service_account.dataops_ci.name
  role               = "roles/iam.workloadIdentityUser"
  member             = "principalSet://iam.googleapis.com/projects/${data.google_project.current.number}/locations/global/workloadIdentityPools/${google_iam_workload_identity_pool.dataops.workload_identity_pool_id}/attribute.ci_subject/${urlencode(local.ci_subject)}"
}

resource "google_storage_bucket_iam_member" "data_lake" {
  bucket = google_storage_bucket.data_lake.name
  role   = "roles/storage.objectAdmin"
  member = "serviceAccount:${google_service_account.dataops_ci.email}"
}

resource "google_bigquery_dataset_iam_member" "dataops" {
  dataset_id = google_bigquery_dataset.dataops.dataset_id
  role       = "roles/bigquery.dataEditor"
  member     = "serviceAccount:${google_service_account.dataops_ci.email}"
}

resource "google_project_iam_member" "bigquery_jobs" {
  project = var.project_id
  role    = "roles/bigquery.jobUser"
  member  = "serviceAccount:${google_service_account.dataops_ci.email}"
}
