using System.Diagnostics;

namespace ApexPost.Branch.Services;

/// <summary>
/// Last-resort error log: unhandled exceptions (and cosmetic customisations that fail) are appended to
/// %TEMP%\ApexPost.Branch-errors.log and written to the debug output, so that a crash on a lab machine can be diagnosed.
/// Only exception types, messages and stack traces are written: never a token or a password.
/// </summary>
public static class ErrorLog
{
    public static string FilePath { get; } = Path.Combine(Path.GetTempPath(), "ApexPost.Branch-errors.log");

    public static void Write(string source, Exception? exception, string? message = null)
    {
        var entry = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [{source}] {message}{Environment.NewLine}{exception}{Environment.NewLine}";
        Debug.WriteLine(entry);

        try
        {
            File.AppendAllText(FilePath, entry + Environment.NewLine);
        }
        catch (IOException)
        {
            // The log is only a help; failing to write it must not cause a second error.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
