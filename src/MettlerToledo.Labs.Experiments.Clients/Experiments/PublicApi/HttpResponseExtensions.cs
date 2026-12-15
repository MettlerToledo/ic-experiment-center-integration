// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

/// <summary>
/// Provides extension methods for <see cref="HttpResponseMessage"/>.
/// </summary>
internal static class HttpResponseExtensions
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static async Task EnsureSuccessfulResult(this HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problemDetails = await ReadProblemDetails(response);
            var reason = string.IsNullOrEmpty(problemDetails?.Detail) ? problemDetails?.Title : problemDetails?.Detail;
            if (!string.IsNullOrEmpty(reason))
            {
                throw new InvalidDataException(reason);
            }
        }

        response.EnsureSuccessStatusCode();
    }

    private static async Task<ProblemDetailsJson?> ReadProblemDetails(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        try
        {
            return JsonSerializer.Deserialize<ProblemDetailsJson>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
