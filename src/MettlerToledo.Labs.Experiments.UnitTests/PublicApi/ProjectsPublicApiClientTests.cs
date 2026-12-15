// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Clients.Projects;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.PublicApi;

public class ProjectsPublicApiClientTests
{
    private static readonly Guid ProjectId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetProjects_ProjectsReturned_RequestsProjectsUrlAndReturnsProjects()
    {
        var body = $$"""[{"Id":"{{ProjectId}}","Name":"PROJ2017","IsActive":true,"IsPublic":false}]""";
        var (client, handler) = CreateClient(_ => JsonResponse(HttpStatusCode.OK, body));

        var projects = await client.GetProjects(TestContext.Current.CancellationToken);

        var request = handler.LastRequest.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/public/v1/projects");
        var project = projects.ShouldHaveSingleItem();
        project.Id.ShouldBe(ProjectId);
        project.Name.ShouldBe("PROJ2017");
        project.IsActive.ShouldBeTrue();
        project.IsPublic.ShouldBeFalse();
    }

    [Fact]
    public async Task GetProjects_Forbidden_ThrowsHttpRequestExceptionWithStatusCode()
    {
        var (client, _) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var exception = await Should.ThrowAsync<HttpRequestException>(() => client.GetProjects(TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateProject_Project_PostsProjectAsJson()
    {
        var (client, handler) = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Created));

        await client.CreateProject(
            new ProjectImportJson { Name = "PROJ2017", IsActive = true, IsPublic = true },
            TestContext.Current.CancellationToken);

        var request = handler.LastRequest.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/public/v1/projects");
        var json = JsonNode.Parse(handler.LastRequestContent.ShouldNotBeNull()).ShouldNotBeNull();
        json["name"].ShouldNotBeNull().GetValue<string>().ShouldBe("PROJ2017");
        json["isActive"].ShouldNotBeNull().GetValue<bool>().ShouldBeTrue();
        json["isPublic"].ShouldNotBeNull().GetValue<bool>().ShouldBeTrue();
    }

    [Fact]
    public async Task CreateProject_BadRequestWithoutDetail_ThrowsInvalidDataExceptionWithTitle()
    {
        const string problemDetails = """{"type":null,"title":"Project name must be unique","detail":"","status":400}""";
        var (client, _) = CreateClient(_ => JsonResponse(HttpStatusCode.BadRequest, problemDetails));

        var exception = await Should.ThrowAsync<InvalidDataException>(() => client.CreateProject(
            new ProjectImportJson { Name = "PROJ2017" },
            TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("Project name must be unique");
    }

    private static (ProjectsPublicApiClient Client, StubHttpMessageHandler Handler) CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:60479/") };
        return (new ProjectsPublicApiClient(httpClient), handler);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, PublicApiUrlConstants.JsonMediaType) };
}
