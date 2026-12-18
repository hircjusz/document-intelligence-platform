using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DocumentIntelligence.Api.Documents;

/// <summary>
/// Describes the multipart request body in the OpenAPI document. The endpoint reads the body
/// itself (to stream the file), so the generator cannot infer the form fields.
/// </summary>
internal static class UploadDocumentOpenApi
{
    public static Task DescribeAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Summary = "Upload a document";
        operation.Description =
            "Uploads one PDF, PNG, JPG or TIFF file (at most 50 MB) and queues it for text extraction. " +
            "The type is checked from the file content. Send the text fields before the file part. " +
            "A repeated Idempotency-Key returns the document created by the first request.";

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = UploadDocumentEndpoint.IdempotencyKeyHeader,
            In = ParameterLocation.Header,
            Required = false,
            Description = "Optional key that makes retries safe: the same key from the same user returns the same document.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = 100 },
        });

        var schema = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string> { "title", UploadDocumentEndpoint.FileField },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["title"] = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = 200 },
                ["categoryId"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Format = "uuid",
                    Description = "Omit to detect the category automatically.",
                },
                ["tags"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = 50 },
                },
                ["language"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Enum = [JsonValue.Create("auto"), JsonValue.Create("pl"), JsonValue.Create("en")],
                    Default = JsonValue.Create("auto"),
                },
                [UploadDocumentEndpoint.FileField] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" },
            },
        };

        operation.RequestBody = new OpenApiRequestBody
        {
            Required = true,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["multipart/form-data"] = new OpenApiMediaType
                {
                    Schema = schema,
                    Encoding = new Dictionary<string, OpenApiEncoding>
                    {
                        ["tags"] = new OpenApiEncoding { Style = ParameterStyle.Form, Explode = true },
                    },
                },
            },
        };

        return Task.CompletedTask;
    }
}
