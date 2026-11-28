output "marketplace_url" {
  description = "Amplify-managed HTTPS URL after a separately authorized deployment."
  value       = "https://${aws_amplify_branch.production.branch_name}.${aws_amplify_app.frontend.default_domain}"
}

output "api_gateway_url" {
  description = "Publicly reachable API Gateway URL; application authentication and authorization protect API routes."
  value       = aws_apigatewayv2_api.api.api_endpoint
}

output "artifact_bucket_name" {
  description = "Private versioned artifact bucket."
  value       = aws_s3_bucket.artifacts.id
}

output "amplify_app_id" {
  description = "Amplify application ID."
  value       = aws_amplify_app.frontend.id
}

output "api_lambda_name" {
  value = aws_lambda_function.api.function_name
}

output "estimated_fixed_rds_monthly_usd" {
  description = "Indicative on-demand compute and 20 GiB gp3 storage only; excludes tax, CPU surplus, usage services, and backup above included capacity."
  value       = 730 * 0.021 + 20 * 0.131
}
