using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace AlRabee.Api.Configuration;

/// <summary>Describe the validated wire contract even though scalars bind as strings for explicit HTTP 400 responses.</summary>
internal static class PublicSearchOpenApi
{
    public static Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        if (operation.OperationId != "SearchPublicJobs" || operation.Parameters is null) return Task.CompletedTask;
        foreach (var p in operation.Parameters.OfType<OpenApiParameter>())
        {
            switch (p.Name)
            {
                case "q":
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 2, MaxLength = 100 }; break;
                case "city":
                case "category":
                case "workMode":
                case "employmentType":
                    var items = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1 };
                    if (p.Name is "city" or "category") items.MaxLength = 120;
                    else
                    {
                        string[] values = p.Name == "workMode" ? ["OnSite", "Remote", "Hybrid"] : ["FullTime", "PartTime", "Contract", "Internship", "Temporary"];
                        items.Enum = values.Select(x => (JsonNode)JsonValue.Create(x)!).ToList();
                    }
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.Array, Items = items, MaxItems = 10 };
                    p.Style = ParameterStyle.Form; p.Explode = true;
                    p.Description = "Repeat parameter for OR within the category; AND across categories. Single value remains valid.";
                    break;
                case "limit":
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1", Maximum = "50", Default = JsonValue.Create(20) }; break;
                case "experienceYears":
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "0", Maximum = "50" }; break;
                case "beforeId":
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" }; break;
                case "publishedSince":
                case "beforePublishedAt":
                    p.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time" }; break;
            }
        }
        return Task.CompletedTask;
    }
}
