output "network_id" {
  description = "AWS VPC ID."
  value       = aws_vpc.this.id
}

output "subnet_ids" {
  description = "AWS subnet IDs."
  value       = [aws_subnet.this.id]
}
