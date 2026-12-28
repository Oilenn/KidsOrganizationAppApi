using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Service.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace KidsOrganizationApp.Configuration;

public sealed class ApiOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = SessionHandler.SchemeName }
                }] = Array.Empty<string>()
            }];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Требуется вход" });
            var roles = metadata.OfType<IAuthorizeData>().LastOrDefault(a => a.Roles != null)?.Roles;
            if (roles != null)
            {
                operation.Description = $"Роли — {roles}.";
                operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Недостаточно прав" });
            }
        }

        operation.Responses.TryAdd("400", new OpenApiResponse { Description = "Некорректный запрос" });
        if (context.ApiDescription.RelativePath?.Contains('{') == true)
            operation.Responses.TryAdd("404", new OpenApiResponse { Description = "Запись не найдена" });
        if (context.ApiDescription.HttpMethod != "GET")
            operation.Responses.TryAdd("409", new OpenApiResponse { Description = "Конфликт при сохранении" });

        foreach (var (code, response) in operation.Responses)
        {
            if (code[0] is '4' or '5')
            {
                response.Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/problem+json"] = new()
                    {
                        Schema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository)
                    }
                };
            }
        }

        // SwaggerGen 6 не выводит форматы бинарных ответов из FileResult.
        var binary = metadata.OfType<ProducesResponseTypeAttribute>()
            .FirstOrDefault(a => typeof(FileResult).IsAssignableFrom(a.Type));
        if (binary != null)
        {
            string[] formats = binary.Type == typeof(FileStreamResult)
                ? ["application/zip"]
                : ["application/pdf", "image/png", "image/jpeg"];
            foreach (var format in formats)
                operation.Responses["200"].Content[format] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchema { Type = "string", Format = "binary" }
                };
        }
    }
}

public sealed class AccountSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(CreateAccountRequest))
            schema.Properties["password"].MinLength = 15;
        if (schema.Properties.TryGetValue("role", out var role))
            role.Enum = [new OpenApiString(Roles.Admin), new OpenApiString(Roles.Editor), new OpenApiString(Roles.Viewer)];
    }
}
