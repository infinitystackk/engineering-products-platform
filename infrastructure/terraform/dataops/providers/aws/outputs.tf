output "bucket_name" {
  value = aws_s3_bucket.data_lake.bucket
}
output "bucket_arn" {
  value = aws_s3_bucket.data_lake.arn
}
output "glue_database_name" {
  value = aws_glue_catalog_database.dataops.name
}
output "ci_role_arn" {
  value = aws_iam_role.dataops_ci.arn
}
output "kms_key_arn" {
  value = aws_kms_key.data_lake.arn
}
