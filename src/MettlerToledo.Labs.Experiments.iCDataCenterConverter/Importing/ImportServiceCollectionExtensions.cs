// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Clients.Projects;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Registers the import of planned experiment files.
/// </summary>
public static class ImportServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services that import the planned experiment files of the import folder.
    /// </summary>
    public static IServiceCollection AddPlannedExperimentImport(
        this IServiceCollection services,
        Uri baseAddress,
        string apiKey,
        string importFolder)
    {
        services.AddHttpClient<IProjectsPublicApiClient, ProjectsPublicApiClient>(httpClient =>
        {
            httpClient.BaseAddress = baseAddress;
            httpClient.DefaultRequestHeaders.Add(PublicApiUrlConstants.ApiKeyHeaderName, apiKey);
        });

        services.AddOptions<PlannedExperimentImportOptions>()
            .Configure(options => options.ImportFolder = importFolder);
        services.TryAddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton<IPlannedExperimentXmlValidator, PlannedExperimentXmlValidator>();
        services.AddSingleton<IPlannedExperimentJsonConverter, PlannedExperimentJsonConverter>();
        services.AddSingleton<IProjectProvider, ProjectProvider>();
        services.AddSingleton<IPlannedExperimentImporter, PlannedExperimentImporter>();
        services.AddHostedService<ImportFolderWatcher>();

        return services;
    }
}
