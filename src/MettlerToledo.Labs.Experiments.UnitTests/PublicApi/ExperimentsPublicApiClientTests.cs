// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.PublicApi;

public class ExperimentsPublicApiClientTests
{
    private const string PdfMediaType = "application/pdf";
    private const string DocxMediaType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string JsonMediaType = "application/json";

    private static readonly Guid ExperimentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StageId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task StreamStateChanges_WithConcludedEvent_YieldsStateChange()
    {
        var timestamp = new DateTime(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
        var body =
            $"data: {{\"experimentId\":\"{ExperimentId}\",\"state\":\"Concluded\",\"timestamp\":\"2026-11-24T10:00:00Z\"}}\n\n";
        var (client, _) = CreateClient(_ => EventStreamResponse(body));

        var stateChanges = await ReadAll(client.StreamStateChanges(TestContext.Current.CancellationToken));

        var stateChange = stateChanges.ShouldHaveSingleItem();
        stateChange.ExperimentId.ShouldBe(ExperimentId);
        stateChange.State.ShouldBe(ExperimentStateJson.Concluded);
        stateChange.Timestamp.ToUniversalTime().ShouldBe(timestamp);
    }

    [Fact]
    public async Task StreamStateChanges_MultipleEvents_YieldsEachInOrder()
    {
        var body =
            $"data: {{\"experimentId\":\"{ExperimentId}\",\"state\":\"InProgress\",\"timestamp\":\"2026-11-24T10:00:00Z\"}}\n\n" +
            $"data: {{\"experimentId\":\"{ExperimentId}\",\"state\":\"Concluded\",\"timestamp\":\"2026-11-24T11:00:00Z\"}}\n\n";
        var (client, _) = CreateClient(_ => EventStreamResponse(body));

        var stateChanges = await ReadAll(client.StreamStateChanges(TestContext.Current.CancellationToken));

        stateChanges.Count.ShouldBe(2);
        stateChanges[0].State.ShouldBe(ExperimentStateJson.InProgress);
        stateChanges[1].State.ShouldBe(ExperimentStateJson.Concluded);
    }

    [Fact]
    public async Task StreamStateChanges_NonSuccessStatus_Throws()
    {
        var (client, _) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        await Should.ThrowAsync<HttpRequestException>(async () =>
            await ReadAll(client.StreamStateChanges(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DownloadReport_Pdf_RequestsReportUrlWithFormatAndReturnsServerFileName()
    {
        var reportBytes = Encoding.UTF8.GetBytes("%PDF-1.7 report");
        var (client, handler) = CreateClient(_ => ReportResponse(reportBytes, PdfMediaType, Attachment("My Experiment.pdf")));

        using var report = await client.DownloadReport(ExperimentId, ReportFileType.Pdf, TestContext.Current.CancellationToken);

        var requestUri = handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull();
        requestUri.AbsolutePath.ShouldBe($"/api/public/v1/experiments/{ExperimentId}/report");
        requestUri.Query.ShouldBe("?format=Pdf");
        report.FileName.ShouldBe("My Experiment.pdf");
        (await ReadAllBytes(report.Content)).ShouldBe(reportBytes);
    }

    [Fact]
    public async Task DownloadReport_Docx_UsesDocxFormat()
    {
        var (client, handler) = CreateClient(_ => ReportResponse([1, 2, 3], DocxMediaType, Attachment("My Experiment.docx")));

        using var report = await client.DownloadReport(ExperimentId, ReportFileType.Docx, TestContext.Current.CancellationToken);

        handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull().Query.ShouldBe("?format=Docx");
        report.FileName.ShouldBe("My Experiment.docx");
    }

    [Fact]
    public async Task DownloadReport_NonAsciiFileName_ReturnsDecodedFileName()
    {
        var contentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileName = "Versuch _.pdf",
            FileNameStar = "Versuch Ä.pdf",
        };
        var (client, _) = CreateClient(_ => ReportResponse([1], PdfMediaType, contentDisposition));

        using var report = await client.DownloadReport(ExperimentId, ReportFileType.Pdf, TestContext.Current.CancellationToken);

        report.FileName.ShouldBe("Versuch Ä.pdf");
    }

    [Fact]
    public async Task DownloadReport_NoContentDisposition_FallsBackToExperimentIdAndExtension()
    {
        var (client, _) = CreateClient(_ => ReportResponse([1], PdfMediaType, contentDisposition: null));

        using var report = await client.DownloadReport(ExperimentId, ReportFileType.Pdf, TestContext.Current.CancellationToken);

        report.FileName.ShouldBe($"{ExperimentId}.pdf");
    }

    [Fact]
    public async Task GetExperiment_ExperimentJson_RequestsExperimentWithoutTrendsAndReturnsIt()
    {
        var body = $"{{\"id\":\"{ExperimentId}\",\"name\":\"My Experiment\",\"process\":{{\"stages\":[{{\"id\":\"{StageId}\"}}]}}}}";
        var (client, handler) = CreateClient(_ => JsonResponse(body));

        var experiment = await client.GetExperiment(ExperimentId, TestContext.Current.CancellationToken);

        var requestUri = handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull();
        requestUri.AbsolutePath.ShouldBe($"/api/public/v1/experiments/{ExperimentId}");
        requestUri.Query.ShouldBeEmpty();
        experiment.Name.ShouldBe("My Experiment");
        experiment.Process.Stages.ShouldHaveSingleItem().Id.ShouldBe(StageId);
    }

    [Fact]
    public async Task GetExperiment_NonSuccessStatus_Throws()
    {
        var (client, _) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        await Should.ThrowAsync<HttpRequestException>(() =>
            client.GetExperiment(ExperimentId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DownloadExperimentJson_RequestsExperimentWithTrends()
    {
        var jsonBytes = Encoding.UTF8.GetBytes("{\"name\":\"My Experiment\"}");
        var (client, handler) = CreateClient(_ => ReportResponse(jsonBytes, JsonMediaType, contentDisposition: null));

        using var file = await client.DownloadExperimentJson(ExperimentId, TestContext.Current.CancellationToken);

        var requestUri = handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull();
        requestUri.AbsolutePath.ShouldBe($"/api/public/v1/experiments/{ExperimentId}");
        requestUri.Query.ShouldBe("?includeTrends=true");
        file.FileName.ShouldBe($"{ExperimentId}.json");
        (await ReadAllBytes(file.Content)).ShouldBe(jsonBytes);
    }

    [Fact]
    public async Task GetAnalyticalDataFiles_CamelCaseList_ReturnsFiles()
    {
        var runId = Guid.NewGuid();
        var body =
            $"[{{\"instrumentRunId\":\"{runId}\",\"stageId\":\"{StageId}\",\"instrument\":\"ir\"," +
            "\"dataName\":\"background-spc\",\"contentType\":\"application/octet-stream\"}]";
        var (client, handler) = CreateClient(_ => JsonResponse(body));

        var files = await client.GetAnalyticalDataFiles(ExperimentId, TestContext.Current.CancellationToken);

        handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull().AbsolutePath
            .ShouldBe($"/api/public/v1/experiments/{ExperimentId}/data");
        var file = files.ShouldHaveSingleItem();
        file.InstrumentRunId.ShouldBe(runId);
        file.StageId.ShouldBe(StageId);
        file.Instrument.ShouldBe(PublicApiUrlConstants.IrInstrumentName);
        file.DataName.ShouldBe(PublicApiUrlConstants.BackgroundSpcDataName);
        file.ContentType.ShouldBe("application/octet-stream");
    }

    [Fact]
    public async Task DownloadAnalyticalDataFile_RequestsStageDataUrlAndReturnsServerFileName()
    {
        var csvBytes = Encoding.UTF8.GetBytes("time,count");
        var (client, handler) = CreateClient(_ => ReportResponse(csvBytes, "text/csv", Attachment("fbrm.csv")));

        using var file = await client.DownloadAnalyticalDataFile(
            StageId,
            PublicApiUrlConstants.FbrmInstrumentName,
            PublicApiUrlConstants.CsvDataName,
            TestContext.Current.CancellationToken);

        handler.LastRequest.ShouldNotBeNull().RequestUri.ShouldNotBeNull().AbsolutePath
            .ShouldBe($"/api/public/v1/experiments/stages/{StageId}/data/fbrm/csv");
        file.FileName.ShouldBe("fbrm.csv");
        (await ReadAllBytes(file.Content)).ShouldBe(csvBytes);
    }

    [Fact]
    public async Task DownloadAnalyticalDataFile_NotFound_Throws()
    {
        var (client, _) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var exception = await Should.ThrowAsync<HttpRequestException>(() => client.DownloadAnalyticalDataFile(
            StageId,
            PublicApiUrlConstants.IrInstrumentName,
            PublicApiUrlConstants.SpcDataName,
            TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ImportExperiment_Experiment_PostsExperimentJsonToExperimentsUrl()
    {
        var (client, handler) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Created));

        await client.ImportExperiment(
            new ExperimentJson { UniqueElnId = "Exp 0001", User = "scientist@example.com", Project = "PROJ2017" },
            TestContext.Current.CancellationToken);

        var request = handler.LastRequest.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/public/v1/experiments");
        request.Content.ShouldNotBeNull().Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(JsonMediaType);
        var requestContent = handler.LastRequestContent.ShouldNotBeNull();
        requestContent.ShouldContain("\"uniqueElnId\":\"Exp 0001\"");
        requestContent.ShouldContain("\"project\":\"PROJ2017\"");
    }

    [Fact]
    public async Task ImportExperiment_BadRequestWithDetail_ThrowsInvalidDataExceptionWithDetail()
    {
        const string problemDetails = """{"type":null,"title":"Invalid user","detail":"The user 'user000' does not exist","status":400}""";
        var (client, _) = CreateClient(_ => JsonResponse(problemDetails, HttpStatusCode.BadRequest));

        var exception = await Should.ThrowAsync<InvalidDataException>(() =>
            client.ImportExperiment(new ExperimentJson(), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("The user 'user000' does not exist");
    }

    [Fact]
    public async Task ImportExperiment_BadRequestWithoutDetail_ThrowsInvalidDataExceptionWithTitle()
    {
        const string problemDetails = """{"type":null,"title":"Invalid document format","detail":"","status":400}""";
        var (client, _) = CreateClient(_ => JsonResponse(problemDetails, HttpStatusCode.BadRequest));

        var exception = await Should.ThrowAsync<InvalidDataException>(() =>
            client.ImportExperiment(new ExperimentJson(), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("Invalid document format");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ImportExperiment_FailureWithoutProblemDetails_ThrowsHttpRequestExceptionWithStatusCode(HttpStatusCode statusCode)
    {
        var (client, _) = CreateClient(_ => new HttpResponseMessage(statusCode));

        var exception = await Should.ThrowAsync<HttpRequestException>(() =>
            client.ImportExperiment(new ExperimentJson(), TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(statusCode);
    }

    private static (ExperimentsPublicApiClient Client, StubHttpMessageHandler Handler) CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:60479/") };
        return (new ExperimentsPublicApiClient(httpClient), handler);
    }

    private static HttpResponseMessage EventStreamResponse(string body)
    {
        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage JsonResponse(string body, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, JsonMediaType) };

    private static ContentDispositionHeaderValue Attachment(string fileName) =>
        new("attachment") { FileName = fileName };

    private static HttpResponseMessage ReportResponse(
        byte[] bytes,
        string mediaType,
        ContentDispositionHeaderValue? contentDisposition)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        content.Headers.ContentDisposition = contentDisposition;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static async Task<List<ExperimentStateChangeJson>> ReadAll(
        IAsyncEnumerable<ExperimentStateChangeJson> source)
    {
        var items = new List<ExperimentStateChangeJson>();
        await foreach (var item in source)
        {
            items.Add(item);
        }

        return items;
    }

    private static async Task<byte[]> ReadAllBytes(Stream stream)
    {
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }
}
