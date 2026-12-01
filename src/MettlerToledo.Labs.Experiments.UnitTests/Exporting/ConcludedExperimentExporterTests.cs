// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Net;
using System.Runtime.ExceptionServices;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Exporting;

public class ConcludedExperimentExporterTests : IDisposable
{
    private static readonly Guid FirstExperimentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SecondExperimentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly IReadOnlyCollection<ExportFileType> FileTypes = [ExportFileType.Pdf, ExportFileType.Json];

    private readonly IExperimentsPublicApiClient _client = Substitute.For<IExperimentsPublicApiClient>();
    private readonly IExperimentExporter _experimentExporter = Substitute.For<IExperimentExporter>();
    private readonly CancellationTokenSource _cancellation =
        CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
    private readonly ConcludedExperimentExportOptions _options = new()
    {
        InitialReconnectDelay = TimeSpan.Zero,
        MaxReconnectDelay = TimeSpan.Zero,
    };

    [Fact]
    public async Task Run_ConcludedExperiment_ExportsRequestedFileTypes()
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(StateChanges(StateChange(FirstExperimentId, ExperimentStateJson.Concluded)), StopWatching());

        await RunExporter();

        await _experimentExporter.Received(1).Export(FirstExperimentId, FileTypes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_NonConcludedEvents_DoesNotExport()
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(
                StateChanges(
                    StateChange(FirstExperimentId, ExperimentStateJson.Planning),
                    StateChange(FirstExperimentId, ExperimentStateJson.InProgress)),
                StopWatching());

        await RunExporter();

        await _experimentExporter.DidNotReceive().Export(
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyCollection<ExportFileType>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_ExportFails_LogsAndContinuesWithNextConcludedExperiment()
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(ConcludedFirstAndSecond(), StopWatching());
        _experimentExporter.Export(FirstExperimentId, FileTypes, Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("boom"));

        await RunExporter();

        await _experimentExporter.Received(1).Export(SecondExperimentId, FileTypes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_ExportTimesOut_LogsAndContinuesWithNextConcludedExperiment()
    {
        _options.ExperimentExportTimeout = TimeSpan.FromMilliseconds(50);
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(ConcludedFirstAndSecond(), StopWatching());
        _experimentExporter.Export(FirstExperimentId, FileTypes, Arg.Any<CancellationToken>())
            .Returns(callInfo => NeverCompletes(callInfo.ArgAt<CancellationToken>(2)));

        await RunExporter();

        await _experimentExporter.Received(1).Export(SecondExperimentId, FileTypes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_StreamClosedByServer_ReconnectsAndKeepsExporting()
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(
                StateChanges(),
                StateChanges(StateChange(FirstExperimentId, ExperimentStateJson.Concluded)),
                StopWatching());

        await RunExporter();

        _client.Received(3).StreamStateChanges(Arg.Any<CancellationToken>());
        await _experimentExporter.Received(1).Export(FirstExperimentId, FileTypes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_StreamFails_ReconnectsAndKeepsExporting()
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(
                Failing(new HttpRequestException("Connection refused.")),
                StateChanges(StateChange(FirstExperimentId, ExperimentStateJson.Concluded)),
                StopWatching());

        await RunExporter();

        _client.Received(3).StreamStateChanges(Arg.Any<CancellationToken>());
        await _experimentExporter.Received(1).Export(FirstExperimentId, FileTypes, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Run_ApiKeyRejected_ThrowsWithoutReconnecting(HttpStatusCode statusCode)
    {
        _client.StreamStateChanges(Arg.Any<CancellationToken>())
            .Returns(Failing(new HttpRequestException("Rejected.", null, statusCode)));

        var exception = await Should.ThrowAsync<HttpRequestException>(RunExporter);

        exception.StatusCode.ShouldBe(statusCode);
        _client.Received(1).StreamStateChanges(Arg.Any<CancellationToken>());
    }

    public void Dispose()
    {
        _cancellation.Dispose();
    }

    private Task RunExporter() =>
        new ConcludedExperimentExporter(
                _client,
                _experimentExporter,
                Options.Create(_options),
                NullLogger<ConcludedExperimentExporter>.Instance)
            .Run(FileTypes, _cancellation.Token);

    private async IAsyncEnumerable<ExperimentStateChangeJson> StopWatching()
    {
        await _cancellation.CancelAsync();
        _cancellation.Token.ThrowIfCancellationRequested();
        yield break;
    }

    private static ExperimentStateChangeJson StateChange(Guid experimentId, ExperimentStateJson state) =>
        new() { ExperimentId = experimentId, State = state, Timestamp = DateTime.UtcNow };

    private static IAsyncEnumerable<ExperimentStateChangeJson> ConcludedFirstAndSecond() =>
        StateChanges(
            StateChange(FirstExperimentId, ExperimentStateJson.Concluded),
            StateChange(SecondExperimentId, ExperimentStateJson.Concluded));

    private static async IAsyncEnumerable<ExperimentStateChangeJson> StateChanges(params ExperimentStateChangeJson[] stateChanges)
    {
        await Task.CompletedTask;
        foreach (var stateChange in stateChanges)
        {
            yield return stateChange;
        }
    }

    private static async IAsyncEnumerable<ExperimentStateChangeJson> Failing(Exception exception)
    {
        await Task.Yield();
        ExceptionDispatchInfo.Throw(exception);
        yield break;
    }

    private static async Task NeverCompletes(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("The delay only ends by cancellation.");
    }
}
