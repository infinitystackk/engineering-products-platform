namespace EngineeringProducts.Api.IaC;

public static class InfrastructureServiceCatalogue
{
    private static readonly string[] Environments = ["dev", "test", "staging", "production"];

    private static readonly object[] Providers =
    [
        Provider("azure", "Microsoft Azure", "Azure Storage backend with Entra ID/OIDC", ["eastus", "eastus2", "centralus", "northeurope", "westeurope"],
        [
            ("acr", "Azure Container Registry", "containers"),
            ("aks", "Azure Kubernetes Service", "containers"),
            ("app_configuration", "App Configuration", "configuration"),
            ("app_service", "App Service plan", "compute"),
            ("event_grid", "Event Grid", "messaging"),
            ("function_app", "Azure Functions", "compute"),
            ("key_vault", "Key Vault", "security"),
            ("logic_app", "Logic Apps", "integration"),
            ("managed_identity", "User-assigned managed identity", "identity"),
            ("monitoring", "Azure Monitor and managed Prometheus/Grafana", "monitoring"),
            ("private_endpoint", "Private Endpoint", "networking"),
            ("resource_group", "Resource Group", "foundation"),
            ("service_bus", "Service Bus", "messaging"),
            ("sql_database", "Azure SQL Database", "data"),
            ("sql_server", "Azure SQL Server", "data"),
            ("storage_account", "Storage Account", "storage"),
            ("subnet", "Subnet", "networking"),
            ("vnet", "Virtual Network", "networking"),
            ("web_app", "Web App", "compute")
        ]),
        Provider("aws", "Amazon Web Services", "S3 backend with encryption and native lockfiles", ["us-east-1", "us-west-2", "eu-west-1", "ap-southeast-1"],
        [
            ("app_runner", "AWS App Runner", "compute"),
            ("appconfig", "AWS AppConfig", "configuration"),
            ("ecr", "Elastic Container Registry", "containers"),
            ("eks", "Elastic Kubernetes Service", "containers"),
            ("elastic_beanstalk", "Elastic Beanstalk", "compute"),
            ("eventbridge", "EventBridge", "messaging"),
            ("lambda", "AWS Lambda", "compute"),
            ("monitoring", "CloudWatch and managed Prometheus/Grafana", "monitoring"),
            ("rds_mysql", "RDS for MySQL", "data"),
            ("rds_sql_server", "RDS for SQL Server", "data"),
            ("resource_groups", "Resource Groups (tag-based)", "foundation"),
            ("s3_bucket", "S3 Bucket", "storage"),
            ("sqs_sns", "SQS and SNS", "messaging"),
            ("step_functions", "Step Functions", "integration"),
            ("subnet", "Subnet", "networking"),
            ("vpc", "Virtual Private Cloud", "networking")
        ]),
        Provider("gcp", "Google Cloud Platform", "GCS backend with object versioning and backend locking", ["us-central1", "us-east1", "europe-west1", "asia-southeast1"],
        [
            ("app_engine", "App Engine", "compute"),
            ("artifact_registry", "Artifact Registry", "containers"),
            ("cloud_functions", "Cloud Functions", "compute"),
            ("cloud_run", "Cloud Run", "compute"),
            ("cloud_sql", "Cloud SQL", "data"),
            ("cloud_sql_database", "Cloud SQL Database", "data"),
            ("cloud_storage", "Cloud Storage", "storage"),
            ("eventarc", "Eventarc", "messaging"),
            ("firestore", "Firestore", "data"),
            ("gke", "Google Kubernetes Engine", "containers"),
            ("monitoring", "Cloud Monitoring and managed Prometheus/Grafana", "monitoring"),
            ("project", "Google Cloud Project", "foundation"),
            ("pubsub", "Pub/Sub", "messaging"),
            ("subnet", "Subnet", "networking"),
            ("vpc", "Virtual Private Cloud", "networking"),
            ("workflows", "Workflows", "integration")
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
        (string Id, string Name, string Category)[] modules) => new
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
            maturity = "implemented-validation-only",
            validationStatus = "pending-ci",
            terraformModulePath = $"infrastructure/terraform/multi-cloud/providers/{id}/module/{module.Id}"
        })
    };
}
