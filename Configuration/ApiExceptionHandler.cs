using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Service;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Configuration;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception error, CancellationToken token)
    {
        var (status, title) = error switch
        {
            KeyNotFoundException => (404, "Запись не найдена."),
            ConflictException conflict => (409, conflict.Message),
            DbUpdateConcurrencyException => (409, "Запись изменилась. Обновите данные."),
            DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 19 } } =>
                (409, "Запись уже существует или нарушены ограничения связей."),
            ValidationException e => (400, e.Message),
            BadHttpRequestException e => (e.StatusCode, "Некорректный запрос."),
            _ => (500, "Ошибка при выполнении запроса.")
        };

        if (status == 500)
            logger.LogError(error, "Ошибка запроса {TraceId}", context.TraceIdentifier);

        await Results.Problem(statusCode: status, title: title).ExecuteAsync(context);
        return true;
    }
}
