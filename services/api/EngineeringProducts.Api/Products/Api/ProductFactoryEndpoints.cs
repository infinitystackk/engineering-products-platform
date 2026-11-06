using System.Text.Json;
using EngineeringProducts.Api.Products.Factory;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringProducts.Api.Products.Api;

public static class ProductFactoryEndpoints
{
    public static IEndpointRouteBuilder MapProductFactoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/product-factory/templates/validate", (JsonElement template) =>
        {
            var result = ProductTemplateValidator.Validate(template.GetRawText());
            return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("ValidateProductTemplate")
        .WithMetadata(new RequestSizeLimitAttribute(256 * 1024));

        return endpoints;
    }
}
