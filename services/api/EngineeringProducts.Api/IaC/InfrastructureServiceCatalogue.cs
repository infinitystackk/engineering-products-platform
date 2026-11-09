namespace EngineeringProducts.Api.IaC;

public static class InfrastructureServiceCatalogue
{
    private static readonly string[] Environments = ["dev", "test", "staging", "production"];

    private static readonly object[] Providers =
    [
        Provider("azure", "Microsoft Azure", "Azure Storage backend with Entra ID/OIDC", ["eastus", "eastus2", "centralus", "northeurope", "westeurope"],
        [
            ("network-baseline", "Virtual network and private subnet", "networking", "implemented-validation-only", "azurerm_virtual_network + azurerm_subnet"),
            ("resource-group", "Resource group", "foundation", "planned", ""),
            ("app-service", "App Service", "compute", "planned", ""),
            ("functions", "Azure Functions", "compute", "planned", ""),
            ("aks-acr", "AKS and ACR", "containers", "planned", ""),
            ("sql-storage", "Azure SQL and Storage", "data", "planned", ""),
            ("key-vault", "Key Vault and App Configuration", "security", "planned", ""),
            ("service-bus-event-grid", "Service Bus and Event Grid", "messaging", "planned", ""),
            ("azure-monitor", "Azure Monitor and diagnostics", "monitoring", "planned", "")
        ]),
        Provider("aws", "Amazon Web Services", "S3 backend with encryption and native lockfiles", ["us-east-1", "us-west-2", "eu-west-1", "ap-southeast-1"],
        [
            ("network-baseline", "VPC and private subnet", "networking", "implemented-validation-only", "aws_vpc + aws_subnet"),
            ("ec2-alb-asg", "EC2, load balancer and scaling", "compute", "planned", ""),
            ("lambda", "Lambda", "compute", "planned", ""),
            ("ecs-eks-ecr", "ECS, EKS and ECR", "containers", "planned", ""),
            ("rds-s3", "RDS and S3", "data", "planned", ""),
            ("kms-secrets-manager", "KMS and Secrets Manager", "security", "planned", ""),
            ("sqs-sns-eventbridge", "SQS, SNS and EventBridge", "messaging", "planned", ""),
            ("cloudwatch-config", "CloudWatch and AWS Config", "monitoring", "planned", "")
        ]),
        Provider("gcp", "Google Cloud Platform", "GCS backend with object versioning and backend locking", ["us-central1", "us-east1", "europe-west1", "asia-southeast1"],
        [
            ("network-baseline", "VPC and private subnet", "networking", "implemented-validation-only", "google_compute_network + google_compute_subnetwork"),
            ("compute-engine", "Compute Engine", "compute", "planned", ""),
            ("cloud-run-functions", "Cloud Run and Cloud Functions", "compute", "planned", ""),
            ("gke-artifact-registry", "GKE and Artifact Registry", "containers", "planned", ""),
            ("cloud-sql-storage", "Cloud SQL and Cloud Storage", "data", "planned", ""),
            ("secret-manager-kms", "Secret Manager and Cloud KMS", "security", "planned", ""),
            ("pubsub-eventarc", "Pub/Sub and Eventarc", "messaging", "planned", ""),
            ("cloud-monitoring", "Cloud Monitoring and Logging", "monitoring", "planned", "")
        ])
    ];

    public static object Get() => new
    {
        schemaVersion = "1.0",
        implementation = new
        {
            repository = "https://github.com/Ravi-kumar532/terraform-iac",
            revision = "9edf5fb13b0fcd230f8dad406320202f513da6c6",
            sourcePath = "infrastructure/terraform/multi-cloud",
            status = "integrated-unvalidated",
            validation = "pending-ci",
            moduleCounts = new { azure = 19, aws = 16, gcp = 16, total = 51 },
            environments = new[] { "dev", "qa", "staging", "prod" },
            terraformVersion = "1.10.5",
            deployment = "disabled"
        },
        environments = Environments,
        providers = Providers,
        execution = new
        {
            terraformCliValidation = "not-run-by-api",
            plan = "not-implemented",
            approval = "not-implemented",
            apply = "disabled",
            deploymentInventory = "not-implemented",
            driftDetection = "not-implemented",
            costEstimate = "unavailable"
        }
    };

    private static object Provider(string id, string name, string backend, string[] regions,
        (string Id, string Name, string Category, string Maturity, string Resources)[] modules) => new
    {
        id,
        name,
        backend,
        supportedRegions = regions,
        modules = modules.Select(module => new
        {
            id = module.Id,
            name = module.Name,
            category = module.Category,
            maturity = module.Maturity,
            resourceReference = module.Resources,
            terraformModulePath = module.Maturity == "implemented-validation-only"
                ? $"infrastructure/terraform/providers/{id}/network-baseline"
                : null
        })
    };
}
