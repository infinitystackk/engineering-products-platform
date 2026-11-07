using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Storage;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringProducts.Api.Products.Api;

public static class ProductAuthorizationPolicies
{
    public const string Vendor = "ProductVendor";
    public const string Publisher = "ProductPublisher";
}

public static class ProductFactoryEndpoints
{
    private const long MaximumUploadRequestBytes = 101L * 1024 * 1024;
    private static readonly JsonSerializerOptions ManifestOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    public static IEndpointRouteBuilder MapProductFactoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/product-factory/templates/validate", (JsonElement template) =>
        {
            var result = ProductTemplateValidator.Validate(template.GetRawText());
            return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("ValidateProductTemplate")
        .WithMetadata(new RequestSizeLimitAttribute(256 * 1024));

        endpoints.MapPost("/api/product-factory/products", async (
            CreateProductRequest request,
            ClaimsPrincipal user,
            ProductPublishingService service,
            CancellationToken cancellationToken) =>
        {
            var subjectId = GetSubjectId(user);
            if (subjectId is null)
                return Results.Unauthorized();

            var result = await service.CreateDraftAsync(request, subjectId, cancellationToken);
            if (result.Conflict)
                return Results.Conflict(new { error = "A product with this slug already exists." });
            if (result.Value is null)
                return Results.BadRequest(new { errors = result.Errors });
            return Results.Ok(result.Value);
        })
        .WithName("CreateProductDraft")
        .RequireAuthorization(ProductAuthorizationPolicies.Vendor);

        endpoints.MapPost("/api/product-factory/products/{productId:guid}/versions", async (
            Guid productId,
            HttpRequest request,
            ClaimsPrincipal user,
            ProductPublishingService service,
            ProductPackageInspectionOptions inspectionOptions,
            CancellationToken cancellationToken) =>
        {
            var subjectId = GetSubjectId(user);
            if (subjectId is null)
                return Results.Unauthorized();
            if (!request.HasFormContentType)
                return Results.BadRequest(new { error = "Upload must be multipart/form-data." });
            if (request.ContentLength is > MaximumUploadRequestBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            IFormCollection form;
            try
            {
                form = await request.ReadFormAsync(cancellationToken);
            }
            catch (InvalidDataException)
            {
                return Results.BadRequest(new { error = "Multipart upload is malformed or exceeds form limits." });
            }

            var file = form.Files.GetFile("package");
            var manifestJson = form["manifest"].ToString();
            if (file is null || form.Files.Count != 1 || string.IsNullOrWhiteSpace(manifestJson))
                return Results.BadRequest(new { error = "Provide one package file and one manifest field." });
            if (file.Length > inspectionOptions.MaxPackageBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            ProductManifest? manifest;
            try
            {
                manifest = JsonSerializer.Deserialize<ProductManifest>(manifestJson, ManifestOptions);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "Manifest JSON is malformed or contains unsupported fields." });
            }

            if (manifest is null)
                return Results.BadRequest(new { error = "Manifest must be a JSON object." });

            await using var package = file.OpenReadStream();
            var result = await service.UploadVersionAsync(
                productId, subjectId, manifest, package, cancellationToken);
            if (result.NotFound)
                return Results.NotFound();
            if (result.Conflict)
                return Results.Conflict(new { error = "This product version already exists or cannot be changed." });
            if (result.TooLarge)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (result.Value is null)
                return Results.BadRequest(new { errors = result.Errors });
            if (result.Errors.Count > 0)
                return Results.BadRequest(new { release = result.Value, errors = result.Errors });
            return Results.Ok(result.Value);
        })
        .WithName("UploadProductVersion")
        .RequireAuthorization(ProductAuthorizationPolicies.Vendor)
        .WithMetadata(new RequestSizeLimitAttribute(MaximumUploadRequestBytes))
        .WithMetadata(new RequestFormLimitsAttribute
        {
            MultipartBodyLengthLimit = MaximumUploadRequestBytes,
            ValueLengthLimit = 256 * 1024
        });

        endpoints.MapPost("/api/product-factory/products/{productId:guid}/versions/{version}/publish", async (
            Guid productId,
            string version,
            ClaimsPrincipal user,
            ProductPublishingService service,
            CancellationToken cancellationToken) =>
        {
            var subjectId = GetSubjectId(user);
            if (subjectId is null)
                return Results.Unauthorized();

            var isPublisher = user.IsInRole("product-publisher");
            var result = await service.PublishAsync(
                productId, version, subjectId, cancellationToken,
                vendorOwnerSubjectId: isPublisher ? null : subjectId);
            if (result.NotFound)
                return Results.NotFound();
            if (result.Conflict)
                return Results.Conflict(new { error = "Only a validated, unpublished version can be published." });
            if (result.Value is null)
                return Results.BadRequest(new { errors = result.Errors });
            return Results.Ok(result.Value);
        })
        .WithName("PublishProductVersion")
        .RequireAuthorization(ProductAuthorizationPolicies.Publisher);

        return endpoints;
    }

    private static string? GetSubjectId(ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value;
}
