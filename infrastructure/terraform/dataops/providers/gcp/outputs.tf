output "bucket_name" {
  value = google_storage_bucket.data_lake.name
}
output "bigquery_dataset_id" {
  value = google_bigquery_dataset.dataops.dataset_id
}
output "workload_identity_provider" {
  value = google_iam_workload_identity_pool_provider.ci.name
}
output "service_account_email" {
  value = google_service_account.dataops_ci.email
}
