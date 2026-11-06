output "network_id" {
  description = "Google Cloud VPC network self link."
  value       = google_compute_network.this.id
}

output "subnet_ids" {
  description = "Google Cloud subnet self link."
  value       = [google_compute_subnetwork.this.id]
}
