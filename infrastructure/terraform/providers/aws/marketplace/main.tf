data "aws_caller_identity" "current" {}
data "aws_availability_zones" "available" {
  state = "available"
}

resource "random_id" "suffix" {
  byte_length = 4
}

locals {
  stack = "${var.name}-${var.environment}"
  azs   = slice(data.aws_availability_zones.available.names, 0, 2)
  account = data.aws_caller_identity.current.account_id
  oidc_sub = "repo:${var.github_repository}:environment:production"
}

resource "aws_vpc" "platform" {
  cidr_block           = "10.64.0.0/16"
  enable_dns_support   = true
  enable_dns_hostnames = true
  tags                 = { Name = "${local.stack}-vpc" }
}

resource "aws_subnet" "private" {
  count                   = 2
  vpc_id                  = aws_vpc.platform.id
  availability_zone       = local.azs[count.index]
  cidr_block              = cidrsubnet(aws_vpc.platform.cidr_block, 8, count.index + 1)
  map_public_ip_on_launch = false
  tags                    = { Name = "${local.stack}-private-${count.index + 1}" }
}

resource "aws_route_table" "private" {
  count  = 2
  vpc_id = aws_vpc.platform.id
  tags   = { Name = "${local.stack}-private-rt-${count.index + 1}" }
}

resource "aws_route_table_association" "private" {
  count          = 2
  subnet_id      = aws_subnet.private[count.index].id
  route_table_id = aws_route_table.private[count.index].id
}

resource "aws_vpc_endpoint" "s3" {
  vpc_id            = aws_vpc.platform.id
  service_name      = "com.amazonaws.${var.region}.s3"
  vpc_endpoint_type = "Gateway"
  route_table_ids   = aws_route_table.private[*].id
  policy            = data.aws_iam_policy_document.s3_endpoint.json
  tags              = { Name = "${local.stack}-s3-gateway" }
}

data "aws_iam_policy_document" "s3_endpoint" {
  statement {
    sid       = "AllowArtifactBucketOnly"
    effect    = "Allow"
    actions   = ["s3:GetObject", "s3:PutObject", "s3:PutObjectTagging", "s3:ListBucket"]
    resources = [aws_s3_bucket.artifacts.arn, "${aws_s3_bucket.artifacts.arn}/*"]
    principals {
      type        = "AWS"
      identifiers = ["*"]
    }
  }
}

resource "aws_security_group" "database" {
  name        = "${local.stack}-postgres"
  description = "PostgreSQL ingress only from the API Lambda security group."
  vpc_id      = aws_vpc.platform.id
  egress = []
  tags = { Name = "${local.stack}-postgres" }
}

resource "aws_security_group" "api_lambda" {
  name        = "${local.stack}-api-lambda"
  description = "API Lambda can connect only to PostgreSQL, the S3 gateway endpoint, and Secrets Manager interface endpoints."
  vpc_id      = aws_vpc.platform.id
  egress      = []
  tags = { Name = "${local.stack}-api-lambda" }
}

resource "aws_security_group" "secrets_manager_endpoint" {
  name        = "${local.stack}-secrets-endpoint"
  description = "HTTPS access from the API Lambda to the Secrets Manager endpoint."
  vpc_id      = aws_vpc.platform.id
  ingress {
    protocol        = "tcp"
    from_port       = 443
    to_port          = 443
    security_groups = [aws_security_group.api_lambda.id]
  }
  egress = []
  tags   = { Name = "${local.stack}-secrets-endpoint" }
}

resource "aws_security_group_rule" "api_to_database" {
  type                     = "egress"
  protocol                 = "tcp"
  from_port                = 5432
  to_port                  = 5432
  security_group_id        = aws_security_group.api_lambda.id
  source_security_group_id = aws_security_group.database.id
  description              = "API Lambda to private PostgreSQL only."
}

resource "aws_security_group_rule" "database_from_api" {
  type                     = "ingress"
  protocol                 = "tcp"
  from_port                = 5432
  to_port                  = 5432
  security_group_id        = aws_security_group.database.id
  source_security_group_id = aws_security_group.api_lambda.id
  description              = "PostgreSQL accepts traffic only from API Lambda."
}

resource "aws_security_group_rule" "api_to_s3_endpoint" {
  type              = "egress"
  protocol          = "tcp"
  from_port         = 443
  to_port           = 443
  security_group_id = aws_security_group.api_lambda.id
  prefix_list_ids   = [aws_vpc_endpoint.s3.prefix_list_id]
  description       = "HTTPS access to the S3 Gateway Endpoint."
}

resource "aws_security_group_rule" "api_to_secrets_manager" {
  type                     = "egress"
  protocol                 = "tcp"
  from_port                = 443
  to_port                  = 443
  security_group_id        = aws_security_group.api_lambda.id
  source_security_group_id = aws_security_group.secrets_manager_endpoint.id
  description              = "HTTPS access only to the Secrets Manager interface endpoint."
}

resource "aws_vpc_endpoint" "secrets_manager" {
  vpc_id              = aws_vpc.platform.id
  service_name        = "com.amazonaws.${var.region}.secretsmanager"
  vpc_endpoint_type   = "Interface"
  subnet_ids          = aws_subnet.private[*].id
  security_group_ids  = [aws_security_group.secrets_manager_endpoint.id]
  private_dns_enabled = true
  tags                = { Name = "${local.stack}-secrets-manager" }
}

resource "aws_db_subnet_group" "platform" {
  name       = "${local.stack}-db-subnets"
  subnet_ids = aws_subnet.private[*].id
  tags       = { Name = "${local.stack}-db-subnets" }
}

resource "aws_db_instance" "platform" {
  identifier                          = "${local.stack}-postgres"
  engine                              = "postgres"
  engine_version                      = var.postgres_engine_version
  instance_class                      = "db.t4g.micro"
  allocated_storage                   = 20
  max_allocated_storage               = 20
  storage_type                        = "gp3"
  storage_encrypted                   = true
  db_name                             = "engineering_products"
  username                            = "platform_admin"
  manage_master_user_password         = true
  iam_database_authentication_enabled = true
  publicly_accessible                 = false
  multi_az                            = false
  backup_retention_period             = 7
  deletion_protection                 = true
  skip_final_snapshot                 = false
  final_snapshot_identifier           = "${local.stack}-final-${random_id.suffix.hex}"
  auto_minor_version_upgrade          = true
  copy_tags_to_snapshot               = true
  db_subnet_group_name                = aws_db_subnet_group.platform.name
  vpc_security_group_ids              = [aws_security_group.database.id]
  enabled_cloudwatch_logs_exports     = ["postgresql", "upgrade"]
  performance_insights_enabled        = false
  monitoring_interval                = 0
  apply_immediately                   = false
  tags                                = { Name = "${local.stack}-postgres" }
  lifecycle { prevent_destroy = true }
}

resource "aws_s3_bucket" "artifacts" {
  bucket        = "${local.stack}-artifacts-${random_id.suffix.hex}"
  force_destroy = false
  tags          = { Name = "${local.stack}-artifacts" }
  lifecycle { prevent_destroy = true }
}

resource "aws_secretsmanager_secret" "jwt_signing" {
  name                    = "${local.stack}/jwt-signing-key"
  description             = "JWT signing key. The secret value is supplied out-of-band and never stored in Terraform state."
  recovery_window_in_days = 30
  tags                    = { Name = "${local.stack}-jwt-signing-key" }
}

resource "aws_s3_bucket_ownership_controls" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  rule { object_ownership = "BucketOwnerEnforced" }
}

resource "aws_s3_bucket_public_access_block" "artifacts" {
  bucket                  = aws_s3_bucket.artifacts.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_versioning" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  versioning_configuration { status = "Enabled" }
}

resource "aws_s3_bucket_policy" "artifacts_tls" {
  bucket = aws_s3_bucket.artifacts.id
  policy = data.aws_iam_policy_document.artifacts_tls.json
}

data "aws_iam_policy_document" "artifacts_tls" {
  statement {
    sid       = "DenyInsecureTransport"
    effect    = "Deny"
    actions   = ["s3:*"]
    resources = [aws_s3_bucket.artifacts.arn, "${aws_s3_bucket.artifacts.arn}/*"]
    principals {
      type        = "*"
      identifiers = ["*"]
    }
    condition {
      test     = "Bool"
      variable = "aws:SecureTransport"
      values   = ["false"]
    }
  }
}

resource "aws_s3_bucket_lifecycle_configuration" "artifacts" {
  bucket = aws_s3_bucket.artifacts.id
  rule {
    id     = "ExpireAbandonedCandidateVersions"
    status = "Enabled"
    filter {
      and {
        prefix = "candidate/"
        tag {
          key   = "stage"
          value = "candidate"
        }
      }
    }
    expiration { days = 90 }
    noncurrent_version_expiration { noncurrent_days = 30 }
  }
  rule {
    id     = "RemoveExpiredDeleteMarkers"
    status = "Enabled"
    filter { prefix = "candidate/" }
    expiration { expired_object_delete_marker = true }
  }
}

resource "aws_iam_role" "api" {
  name = "${local.stack}-api-runtime"
  assume_role_policy = data.aws_iam_policy_document.lambda_trust.json
}

data "aws_iam_policy_document" "lambda_trust" {
  statement {
    effect = "Allow"
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role_policy_attachment" "api_logs" {
  role       = aws_iam_role.api.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_iam_role_policy_attachment" "api_vpc" {
  role       = aws_iam_role.api.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaVPCAccessExecutionRole"
}

resource "aws_iam_role_policy" "api_data_access" {
  name = "${local.stack}-api-data-access"
  role = aws_iam_role.api.id
  policy = data.aws_iam_policy_document.api_data_access.json
}

data "aws_iam_policy_document" "api_data_access" {
  statement {
    sid       = "RdsIamDatabaseLogin"
    actions   = ["rds-db:connect"]
    resources = ["arn:aws:rds-db:${var.region}:${local.account}:dbuser:${aws_db_instance.platform.resource_id}/platform_app"]
  }
  statement {
    sid       = "ReadPrivateMarketplaceArtifacts"
    actions   = ["s3:GetObject", "s3:GetObjectVersion"]
    resources = [for prefix in ["candidate", "validated", "published"] : "${aws_s3_bucket.artifacts.arn}/${prefix}/*"]
  }
  statement {
    sid       = "UploadAndPromoteMarketplaceArtifacts"
    actions   = ["s3:PutObject", "s3:PutObjectTagging"]
    resources = [for prefix in ["candidate", "validated", "published"] : "${aws_s3_bucket.artifacts.arn}/${prefix}/*"]
  }
  statement {
    sid       = "ReadOnlyJwtSigningSecret"
    actions   = ["secretsmanager:GetSecretValue"]
    resources = [aws_secretsmanager_secret.jwt_signing.arn]
  }
}

resource "aws_lambda_function" "api" {
  function_name                  = "${local.stack}-api"
  role                           = aws_iam_role.api.arn
  runtime                        = "dotnet10"
  handler                        = "EngineeringProducts.Api"
  filename                       = var.api_zip_path
  source_code_hash               = filebase64sha256(var.api_zip_path)
  architectures                  = ["arm64"]
  memory_size                    = 1024
  timeout                        = 30
  reserved_concurrent_executions = 4
  publish                        = true
  ephemeral_storage { size = 1024 }
  vpc_config {
    subnet_ids         = aws_subnet.private[*].id
    security_group_ids = [aws_security_group.api_lambda.id]
  }
  environment {
    variables = {
      ASPNETCORE_ENVIRONMENT                    = "Production"
      ProductRegistry__StorageProvider          = "S3"
      ProductRegistry__S3Bucket                 = aws_s3_bucket.artifacts.id
      Database__IamAuthentication               = "true"
      Database__AwsRegion                       = var.region
      Authentication__Jwt__SigningKeySecretArn  = aws_secretsmanager_secret.jwt_signing.arn
      ConnectionStrings__Postgres                = "Host=${aws_db_instance.platform.address};Port=5432;Database=engineering_products;Username=platform_app;SSL Mode=Require;Timeout=5;Command Timeout=25;Maximum Pool Size=2;Minimum Pool Size=0;Include Error Detail=false"
    }
  }
  depends_on = [aws_iam_role_policy_attachment.api_vpc, aws_iam_role_policy.api_data_access, aws_vpc_endpoint.secrets_manager]
  lifecycle { ignore_changes = [filename, source_code_hash] }
}

resource "aws_cloudwatch_log_group" "api" {
  name              = "/aws/lambda/${aws_lambda_function.api.function_name}"
  retention_in_days = 14
  tags              = { Name = "${local.stack}-api-logs" }
}

resource "aws_apigatewayv2_api" "api" {
  name          = "${local.stack}-http"
  protocol_type = "HTTP"
  description   = "HTTP API fronting the .NET 10 Lambda."
}

resource "aws_apigatewayv2_integration" "api" {
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.api.arn
  payload_format_version = "2.0"
  timeout_milliseconds   = 30000
}

resource "aws_apigatewayv2_route" "proxy" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "ANY /{proxy+}"
  target    = "integrations/${aws_apigatewayv2_integration.api.id}"
}

resource "aws_apigatewayv2_route" "root" {
  api_id    = aws_apigatewayv2_api.api.id
  route_key = "ANY /"
  target    = "integrations/${aws_apigatewayv2_integration.api.id}"
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
  default_route_settings {
    throttling_burst_limit = 10
    throttling_rate_limit  = 5
  }
  access_log_settings {
    destination_arn = aws_cloudwatch_log_group.api_gateway.arn
    format = jsonencode({ requestId = "$context.requestId", routeKey = "$context.routeKey", status = "$context.status", integrationError = "$context.integrationErrorMessage", responseLength = "$context.responseLength" })
  }
}

resource "aws_cloudwatch_log_group" "api_gateway" {
  name              = "/aws/apigateway/${local.stack}-http"
  retention_in_days = 14
  tags              = { Name = "${local.stack}-gateway-logs" }
}

resource "aws_sns_topic" "alerts" {
  name = "${local.stack}-alerts"
}

resource "aws_sns_topic_subscription" "alerts_email" {
  topic_arn = aws_sns_topic.alerts.arn
  protocol  = "email"
  endpoint  = var.budget_email
}

resource "aws_lambda_permission" "api_gateway" {
  statement_id  = "AllowHttpApiInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}

resource "aws_amplify_app" "frontend" {
  name       = "${local.stack}-web"
  repository = "https://github.com/${var.github_repository}"
  access_token = var.github_access_token
  platform   = "WEB_COMPUTE"
  enable_branch_auto_deletion = false
  enable_auto_branch_creation = false
  build_spec = file("${path.module}/../../../../../apps/web/amplify.yml")
  environment_variables = {
    AMPLIFY_MONOREPO_APP_ROOT = "apps/web"
  }
  tags = { Name = "${local.stack}-web" }
}

resource "aws_amplify_branch" "production" {
  app_id       = aws_amplify_app.frontend.id
  branch_name  = "main"
  display_name = "Production"
  framework    = "Next.js - SSR"
  stage        = "PRODUCTION"
  enable_auto_build = false
  environment_variables = {
    PLATFORM_API_URL = aws_apigatewayv2_api.api.api_endpoint
  }
}

resource "aws_iam_openid_connect_provider" "github" {
  url            = "https://token.actions.githubusercontent.com"
  client_id_list = ["sts.amazonaws.com"]
}

data "aws_iam_policy_document" "github_oidc_trust" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRoleWithWebIdentity"]
    principals {
      type        = "Federated"
      identifiers = [aws_iam_openid_connect_provider.github.arn]
    }
    condition {
      test     = "StringEquals"
      variable = "token.actions.githubusercontent.com:aud"
      values   = ["sts.amazonaws.com"]
    }
    condition {
      test     = "StringEquals"
      variable = "token.actions.githubusercontent.com:sub"
      values   = [local.oidc_sub]
    }
  }
}

resource "aws_iam_role" "frontend_deploy" {
  name               = "${local.stack}-frontend-deploy"
  assume_role_policy = data.aws_iam_policy_document.github_oidc_trust.json
}

resource "aws_iam_role_policy" "frontend_deploy" {
  name = "${local.stack}-frontend-release"
  role = aws_iam_role.frontend_deploy.id
  policy = data.aws_iam_policy_document.frontend_deploy.json
}

data "aws_iam_policy_document" "frontend_deploy" {
  statement {
    actions   = ["amplify:StartJob", "amplify:GetJob", "amplify:ListJobs"]
    resources = ["${aws_amplify_app.frontend.arn}/branches/main"]
  }
}

resource "aws_iam_role" "artifact_upload" {
  name               = "${local.stack}-artifact-upload"
  assume_role_policy = data.aws_iam_policy_document.github_oidc_trust.json
}

resource "aws_iam_role_policy" "artifact_upload" {
  name = "${local.stack}-artifact-candidates"
  role = aws_iam_role.artifact_upload.id
  policy = jsonencode({ Version = "2012-10-17", Statement = [{ Effect = "Allow", Action = ["s3:PutObject"], Resource = "${aws_s3_bucket.artifacts.arn}/candidate/*" }] })
}

resource "aws_iam_role" "database_migration" {
  name               = "${local.stack}-database-migration"
  description        = "Trust-only until a dedicated database migration Lambda and least-privilege migrator role are implemented."
  assume_role_policy = data.aws_iam_policy_document.github_oidc_trust.json
}

resource "aws_iam_role" "malware_scan" {
  name               = "${local.stack}-malware-scan"
  assume_role_policy = data.aws_iam_policy_document.lambda_trust.json
}

resource "aws_iam_role_policy" "malware_scan" {
  name = "${local.stack}-scan-evidence-only"
  role = aws_iam_role.malware_scan.id
  policy = jsonencode({ Version = "2012-10-17", Statement = [
    { Effect = "Allow", Action = ["s3:GetObject", "s3:GetObjectVersion"], Resource = "${aws_s3_bucket.artifacts.arn}/candidate/*" },
    { Effect = "Allow", Action = ["s3:PutObject"], Resource = ["${aws_s3_bucket.artifacts.arn}/scan-evidence/*", "${aws_s3_bucket.artifacts.arn}/quarantine/*"] }
  ] })
}

resource "aws_iam_role" "infrastructure_deploy" {
  name               = "${local.stack}-infrastructure-deploy"
  assume_role_policy = data.aws_iam_policy_document.github_oidc_trust.json
}

resource "aws_budgets_budget" "monthly" {
  name         = "${local.stack}-monthly-upper-reference-129-usd"
  cost_types { include_credit = false }
  budget_type  = "COST"
  limit_amount = "129.26"
  limit_unit   = "USD"
  time_unit    = "MONTHLY"
  notification {
    comparison_operator        = "GREATER_THAN"
    threshold                  = 50
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = [var.budget_email]
  }
  notification {
    comparison_operator        = "GREATER_THAN"
    threshold                  = 75
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = [var.budget_email]
  }
  notification {
    comparison_operator        = "GREATER_THAN"
    threshold                  = 90
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = [var.budget_email]
  }
  notification {
    comparison_operator        = "GREATER_THAN"
    threshold                  = 100
    threshold_type             = "PERCENTAGE"
    notification_type          = "ACTUAL"
    subscriber_email_addresses = [var.budget_email]
  }
}

resource "aws_cloudwatch_metric_alarm" "db_cpu" {
  alarm_name          = "${local.stack}-db-cpu-high"
  namespace           = "AWS/RDS"
  metric_name         = "CPUUtilization"
  statistic           = "Average"
  period              = 300
  evaluation_periods  = 3
  threshold           = 80
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { DBInstanceIdentifier = aws_db_instance.platform.identifier }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "db_storage" {
  alarm_name          = "${local.stack}-db-storage-low"
  namespace           = "AWS/RDS"
  metric_name         = "FreeStorageSpace"
  statistic           = "Minimum"
  period              = 300
  evaluation_periods  = 2
  threshold           = 2147483648
  comparison_operator = "LessThanThreshold"
  dimensions          = { DBInstanceIdentifier = aws_db_instance.platform.identifier }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "db_connections" {
  alarm_name          = "${local.stack}-db-connections-high"
  namespace           = "AWS/RDS"
  metric_name         = "DatabaseConnections"
  statistic           = "Maximum"
  period              = 300
  evaluation_periods  = 2
  threshold           = 20
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { DBInstanceIdentifier = aws_db_instance.platform.identifier }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "api_errors" {
  alarm_name          = "${local.stack}-api-errors"
  namespace           = "AWS/Lambda"
  metric_name         = "Errors"
  statistic           = "Sum"
  period              = 300
  evaluation_periods  = 1
  threshold           = 0
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { FunctionName = aws_lambda_function.api.function_name }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "db_cpu_credits" {
  alarm_name          = "${local.stack}-db-cpu-credits-low"
  namespace           = "AWS/RDS"
  metric_name         = "CPUCreditBalance"
  statistic           = "Minimum"
  period              = 300
  evaluation_periods  = 2
  threshold           = 20
  comparison_operator = "LessThanThreshold"
  dimensions          = { DBInstanceIdentifier = aws_db_instance.platform.identifier }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "api_duration" {
  alarm_name          = "${local.stack}-api-duration-high"
  namespace           = "AWS/Lambda"
  metric_name         = "Duration"
  extended_statistic  = "p99"
  period              = 300
  evaluation_periods  = 2
  threshold           = 20000
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { FunctionName = aws_lambda_function.api.function_name }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "api_throttles" {
  alarm_name          = "${local.stack}-api-throttles"
  namespace           = "AWS/Lambda"
  metric_name         = "Throttles"
  statistic           = "Sum"
  period              = 300
  evaluation_periods  = 1
  threshold           = 0
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { FunctionName = aws_lambda_function.api.function_name }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "gateway_latency" {
  alarm_name          = "${local.stack}-gateway-latency-high"
  namespace           = "AWS/ApiGateway"
  metric_name         = "Latency"
  extended_statistic  = "p99"
  period              = 300
  evaluation_periods  = 2
  threshold           = 25000
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { ApiId = aws_apigatewayv2_api.api.id, Stage = "$default" }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "gateway_5xx" {
  alarm_name          = "${local.stack}-gateway-5xx"
  namespace           = "AWS/ApiGateway"
  metric_name         = "5xx"
  statistic           = "Sum"
  period              = 300
  evaluation_periods  = 1
  threshold           = 0
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { ApiId = aws_apigatewayv2_api.api.id, Stage = "$default" }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "frontend_errors" {
  alarm_name          = "${local.stack}-frontend-errors"
  namespace           = "AWS/Lambda"
  metric_name         = "Errors"
  statistic           = "Sum"
  period              = 300
  evaluation_periods  = 1
  threshold           = 0
  comparison_operator = "GreaterThanThreshold"
  dimensions          = { FunctionName = aws_lambda_function.frontend.function_name }
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}
