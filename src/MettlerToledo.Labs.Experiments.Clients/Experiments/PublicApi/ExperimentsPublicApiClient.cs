// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

/// <summary>
/// A client for the iC Experiment Center public experiments API.
/// </summary>
public sealed class ExperimentsPublicApiClient : IExperimentsPublicApiClient
{
    private static readonly JsonSerializerOptions WebSerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance of <see cref="ExperimentsPublicApiClient"/>.
    /// </summary>
    public ExperimentsPublicApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ExperimentStateChangeJson> StreamStateChanges(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, PublicApiUrlConstants.ExperimentStateChangesPath);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(PublicApiUrlConstants.EventStreamMediaType));

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        var parser = SseParser.Create(stream, static (_, data) =>
            JsonSerializer.Deserialize<ExperimentStateChangeJson>(data, ExperimentJsonSerializer.SerializerOptions));

        await foreach (var item in parser.EnumerateAsync(cancellationToken))
        {
            if (item.Data is not null)
            {
                yield return item.Data;
            }
        }
    }

    /// <inheritdoc />
    public async Task<ExperimentJson> GetExperiment(Guid experimentId, CancellationToken cancellationToken = default)
    {
        var experiment = await Get<ExperimentJson>(
            $"{PublicApiUrlConstants.PublicExperimentsPath}/{experimentId}",
            ExperimentJsonSerializer.SerializerOptionsDoNotReadTrendValues,
            cancellationToken);

        return experiment ?? throw new InvalidDataException($"The server returned no experiment {experimentId}.");
    }

    /// <inheritdoc />
    public Task<DownloadedFile> DownloadReport(
        Guid experimentId,
        ReportFileType format,
        CancellationToken cancellationToken = default) =>
        Download(
            $"{PublicApiUrlConstants.PublicExperimentsPath}/{experimentId}/{PublicApiUrlConstants.ReportName}" +
            $"?{PublicApiUrlConstants.FormatQueryParameterName}={format}",
            $"{experimentId}{format.GetFileExtension()}",
            cancellationToken);

    /// <inheritdoc />
    public Task<DownloadedFile> DownloadExperimentJson(Guid experimentId, CancellationToken cancellationToken = default) =>
        Download(
            $"{PublicApiUrlConstants.PublicExperimentsPath}/{experimentId}" +
            $"?{PublicApiUrlConstants.IncludeTrendsQueryParameterName}=true",
            $"{experimentId}.json",
            cancellationToken);

    /// <inheritdoc />
    public async Task ImportExperiment(ExperimentJson experiment, CancellationToken cancellationToken = default)
    {
        var experimentJson = JsonSerializer.Serialize(experiment, ExperimentJsonSerializer.SerializerOptions);
        using var content = new StringContent(experimentJson, Encoding.UTF8, PublicApiUrlConstants.JsonMediaType);
        using var response = await _httpClient.PostAsync(PublicApiUrlConstants.PublicExperimentsPath, content, cancellationToken);
        await response.EnsureSuccessfulResult();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AnalyticalDataFileJson>> GetAnalyticalDataFiles(
        Guid experimentId,
        CancellationToken cancellationToken = default)
    {
        var files = await Get<List<AnalyticalDataFileJson>>(
            $"{PublicApiUrlConstants.PublicExperimentsPath}/{experimentId}/{PublicApiUrlConstants.DataName}",
            WebSerializerOptions,
            cancellationToken);

        return files ?? new List<AnalyticalDataFileJson>();
    }

    /// <inheritdoc />
    public Task<DownloadedFile> DownloadAnalyticalDataFile(
        Guid stageId,
        string instrument,
        string dataName,
        CancellationToken cancellationToken = default) =>
        Download(
            $"{PublicApiUrlConstants.PublicExperimentsPath}/{PublicApiUrlConstants.StagesName}/{stageId}" +
            $"/{PublicApiUrlConstants.DataName}/{Uri.EscapeDataString(instrument)}/{Uri.EscapeDataString(dataName)}",
            $"{stageId}-{instrument}-{dataName}",
            cancellationToken);

    private async Task<T?> Get<T>(string requestUri, JsonSerializerOptions options, CancellationToken cancellationToken)
    {
        using var response = await _httpClient
            .GetAsync(requestUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        return await JsonSerializer.DeserializeAsync<T>(stream, options, cancellationToken);
    }

    private async Task<DownloadedFile> Download(
        string requestUri,
        string fallbackFileName,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);

        var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        try
        {
            response.EnsureSuccessStatusCode();

            var fileName = GetFileName(response, fallbackFileName);
            var content = await response.Content.ReadAsStreamAsync();
            return new DownloadedFile(fileName, content, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static string GetFileName(HttpResponseMessage response, string fallbackFileName)
    {
        var contentDisposition = response.Content.Headers.ContentDisposition;
        var serverFileName = contentDisposition?.FileNameStar ?? contentDisposition?.FileName;

        if (serverFileName is not null && !string.IsNullOrWhiteSpace(serverFileName))
        {
            return serverFileName.Trim('"');
        }

        return fallbackFileName;
    }
}
