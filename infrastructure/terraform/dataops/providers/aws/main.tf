locals {
  issuer_condition_key = replace(trimprefix(var.oidc_issuer, "https://"), "/", "")
  common_tags           = merge(var.tags, { ManagedBy = "engineering-products-platform", Product = "dataops" })
}

data "aws_caller_identity" "current" {}

resource "aws_kms_key" "data_lake" {
  description             = "DataOps data lake encryption key"
  enable_key_rotation     = true
  deletion_window_in_days = 30
  tags                    = local.common_tags
}

resource "aws_kms_alias" "data_lake" {
  name          = "alias/dataops-${var.glue_database_name}"
  target_key_id = aws_kms_key.data_lake.key_id
}

resource "aws_s3_bucket" "data_lake" {
  bucket        = var.bucket_name
  force_destroy = false
  tags          = local.common_tags
}

resource "aws_s3_bucket_versioning" "data_lake" {
  bucket = aws_s3_bucket.data_lake.id
  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_public_access_block" "data_lake" {
  bucket                  = aws_s3_bucket.data_lake.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "data_lake" {
  bucket = aws_s3_bucket.data_lake.id
  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm     = "aws:kms"
      kms_master_key_id = aws_kms_key.data_lake.arn
    }
    bucket_key_enabled = true
  }
}

data "aws_iam_policy_document" "tls_only" {
  statement {
    sid    = "DenyInsecureTransport"
    effect = "Deny"
    principals {
      type        = "*"
      identifiers = ["*"]
    }
    actions   = ["s3:*"]
    resources = [aws_s3_bucket.data_lake.arn, "${aws_s3_bucket.data_lake.arn}/*"]
    condition {
      test     = "Bool"
      variable = "aws:SecureTransport"
      values   = ["false"]
    }
  }
}

resource "aws_s3_bucket_policy" "tls_only" {
  bucket = aws_s3_bucket.data_lake.id
  policy = data.aws_iam_policy_document.tls_only.json
}

resource "aws_glue_catalog_database" "dataops" {
  name        = var.glue_database_name
  description = "DataOps catalog for ${var.glue_database_name}"
}

data "aws_iam_policy_document" "ci_assume_role" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRoleWithWebIdentity"]
    principals {
      type        = "Federated"
      identifiers = [var.oidc_provider_arn]
    }
    condition {
      test     = "StringEquals"
      variable = "${local.issuer_condition_key}:aud"
      values   = [var.oidc_audience]
    }
    condition {
      test     = "StringEquals"
      variable = "${local.issuer_condition_key}:sub"
      values   = [var.oidc_subject]
    }
  }
}

resource "aws_iam_role" "dataops_ci" {
  name               = "dataops-${var.glue_database_name}-ci"
  assume_role_policy = data.aws_iam_policy_document.ci_assume_role.json
  tags               = local.common_tags
}

data "aws_iam_policy_document" "dataops_ci" {
  statement {
    sid       = "DataLakeList"
    actions   = ["s3:ListBucket"]
    resources = [aws_s3_bucket.data_lake.arn]
  }
  statement {
    sid       = "DataLakeObjectReadWrite"
    actions   = ["s3:GetObject", "s3:PutObject", "s3:DeleteObject", "s3:AbortMultipartUpload"]
    resources = ["${aws_s3_bucket.data_lake.arn}/*"]
  }
  statement {
    sid = "GlueCatalog"
    actions = [
      "glue:GetDatabase", "glue:GetTable", "glue:GetTables",
      "glue:CreateTable", "glue:UpdateTable", "glue:DeleteTable"
    ]
    resources = [
      "arn:aws:glue:${var.region}:${data.aws_caller_identity.current.account_id}:catalog",
      aws_glue_catalog_database.dataops.arn,
      "arn:aws:glue:${var.region}:${data.aws_caller_identity.current.account_id}:table/${aws_glue_catalog_database.dataops.name}/*"
    ]
  }
  statement {
    sid       = "DataLakeEncryption"
    actions   = ["kms:Encrypt", "kms:Decrypt", "kms:GenerateDataKey", "kms:DescribeKey"]
    resources = [aws_kms_key.data_lake.arn]
  }
}

resource "aws_iam_role_policy" "dataops_ci" {
  name   = "dataops-data-lake-access"
  role   = aws_iam_role.dataops_ci.id
  policy = data.aws_iam_policy_document.dataops_ci.json
}
