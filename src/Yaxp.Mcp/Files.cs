using ModelContextProtocol;
using Yaxp.Core;

namespace Yaxp.Mcp;

/// <summary>Opens the files named by the client. Failures become <see cref="McpException"/>, whose message reaches the client.</summary>
internal static class Files
{
    public static T Read<T>(string path, Func<Stream, T> read)
    {
        var fullPath = LocalPath(path);
        try
        {
            using var stream = File.OpenRead(fullPath);
            return read(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"Cannot read '{fullPath}': {e.Message}", e);
        }
    }

    /// <exception cref="YaxpConfigException">The configuration is invalid.</exception>
    public static YaxpConfig ReadConfig(string path) => Read(path, stream => YaxpConfig.Parse(new StreamReader(stream).ReadToEnd()));

    private static string LocalPath(string path)
    {
        // On Windows opening \\host\share contacts the host, and sends it the user's credentials.
        if (path.Contains("://") || path.Replace('/', '\\').StartsWith(@"\\"))
            throw new McpException($"'{path}' is not the path of a local file.");
        try
        {
            return Path.GetFullPath(path);
        }
        catch (ArgumentException e)
        {
            throw new McpException($"'{path}' is not a valid path.", e);
        }
    }
}
