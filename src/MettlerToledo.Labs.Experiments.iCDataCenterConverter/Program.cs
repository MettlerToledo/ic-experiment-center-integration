// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length is not (3 or 4))
        {
            WriteUsage();
            return 1;
        }

        if (!Uri.TryCreate(EnsureTrailingSlash(args[0]), UriKind.Absolute, out var baseAddress))
        {
            await Console.Error.WriteLineAsync($"Invalid address '{args[0]}'. Expected an absolute URL, e.g. https://localhost:60479.");
            return 1;
        }

        var apiKey = args[1];

        if (!TryParseFileTypes(args[2], out var fileTypes))
        {
            await Console.Error.WriteLineAsync(
                $"Invalid file types '{args[2]}'. Expected a comma separated list of: {string.Join(", ", Enum.GetNames<ExportFileType>())}.");
            return 1;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddConcludedExperimentExport(baseAddress, apiKey, Directory.GetCurrentDirectory());
        if (args.Length == 4)
        {
            builder.Services.AddPlannedExperimentImport(baseAddress, apiKey, args[3]);
        }

        using var host = builder.Build();

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        await host.StartAsync(cancellation.Token);

        var exporter = host.Services.GetRequiredService<IConcludedExperimentExporter>();
        try
        {
            await exporter.Run(fileTypes, cancellation.Token);
        }
        catch (HttpRequestException)
        {
            return 1;
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }

        return 0;
    }

    private static void WriteUsage()
    {
        Console.Error.WriteLine("Usage: <address> <apiKey> <fileTypes> [importFolder]");
        Console.Error.WriteLine("  <address>   Base URL of the iC Experiment Center, e.g. https://localhost:60479");
        Console.Error.WriteLine("  <apiKey>    A public API key with access to experiments");
        Console.Error.WriteLine($"  <fileTypes> Comma separated file types to export, e.g. Pdf,Json. Any of: {string.Join(", ", Enum.GetNames<ExportFileType>())}");
        Console.Error.WriteLine("  [importFolder] Optional folder watched for planned experiment XML files to import");
    }

    private static bool TryParseFileTypes(string value, out IReadOnlyCollection<ExportFileType> fileTypes)
    {
        var parsed = new List<ExportFileType>();
        foreach (var name in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<ExportFileType>(name, ignoreCase: true, out var fileType) || !Enum.IsDefined(fileType))
            {
                fileTypes = [];
                return false;
            }

            if (!parsed.Contains(fileType))
            {
                parsed.Add(fileType);
            }
        }

        fileTypes = parsed;
        return parsed.Count > 0;
    }

    private static string EnsureTrailingSlash(string address) =>
        address.EndsWith('/') ? address : address + "/";
}
