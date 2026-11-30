// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Makes names safe to use as a file or directory name.
/// </summary>
internal static class FileNameSanitizer
{
    private const char ReplacementCharacter = '_';

    private static readonly char[] InvalidFileNameCharacters = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>
    /// Replaces characters that are not valid in a file name and trims surrounding whitespace.
    /// </summary>
    public static string Sanitize(string fileName)
    {
        var sanitized = new string(fileName
                .Select(character => char.IsControl(character) || InvalidFileNameCharacters.Contains(character)
                    ? ReplacementCharacter
                    : character)
                .ToArray())
            .Trim();

        return sanitized.Trim('.').Length == 0 ? ReplacementCharacter.ToString() : sanitized;
    }
}
