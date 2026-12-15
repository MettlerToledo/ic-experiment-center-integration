// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Net;
using MettlerToledo.Labs.Experiments.Clients.Projects;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Importing;

public class ProjectProviderTests
{
    private readonly IProjectsPublicApiClient _client = Substitute.For<IProjectsPublicApiClient>();
    private readonly ProjectProvider _provider;

    public ProjectProviderTests()
    {
        _provider = new ProjectProvider(_client, NullLogger<ProjectProvider>.Instance);
    }

    [Theory]
    [InlineData("PROJ2017")]
    [InlineData("proj2017")]
    public async Task EnsureProjectExists_ProjectWithNameExists_ProjectNotCreated(string projectName)
    {
        _client.GetProjects(Arg.Any<CancellationToken>()).Returns([new ProjectInfoJson { Name = "PROJ2017" }]);

        await _provider.EnsureProjectExists(projectName, TestContext.Current.CancellationToken);

        await _client.DidNotReceive().CreateProject(Arg.Any<ProjectImportJson>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureProjectExists_ProjectMissing_ActivePublicProjectCreated()
    {
        _client.GetProjects(Arg.Any<CancellationToken>()).Returns([new ProjectInfoJson { Name = "Other project" }]);

        await _provider.EnsureProjectExists("PROJ2017", TestContext.Current.CancellationToken);

        await _client.Received(1).CreateProject(
            Arg.Is<ProjectImportJson>(project => project.Name == "PROJ2017" && project.IsActive && project.IsPublic),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureProjectExists_UserMayNotListProjects_ProjectNotCreated()
    {
        _client.GetProjects(Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));

        await _provider.EnsureProjectExists("PROJ2017", TestContext.Current.CancellationToken);

        await _client.DidNotReceive().CreateProject(Arg.Any<ProjectImportJson>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureProjectExists_ServerFails_Throws()
    {
        _client.GetProjects(Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Failed", null, HttpStatusCode.InternalServerError));

        await Should.ThrowAsync<HttpRequestException>(() =>
            _provider.EnsureProjectExists("PROJ2017", TestContext.Current.CancellationToken));
    }
}
