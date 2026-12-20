namespace Yaar.Web.Services;

/// <summary>Where YAAR Web keeps its data: <c>YAAR_WEB_DATA</c>, default <c>/data</c> (the Docker volume).</summary>
public sealed class WebPaths
{
    public const string DataVariable = "YAAR_WEB_DATA";
    public const string HostVariable = "YAAR_WEB_HOSTNAME";
    public const string PortVariable = "YAAR_WEB_PORT";

    public WebPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    /// <summary>Paths from the environment of the process.</summary>
    public static WebPaths FromEnvironment()
    {
        var root = Environment.GetEnvironmentVariable(DataVariable);
        return new WebPaths(string.IsNullOrWhiteSpace(root) ? "/data" : root);
    }

    public string Root { get; }

    public string Database => Path.Join(Root, "yaar.db");

    /// <summary>Everything of one project: rules, reviews, cache, statistics.</summary>
    public string ProjectFolder(string name) => Path.Join(Projects, name);

    public string Projects => Path.Join(Root, "projects");

    public string Keys => Path.Join(Root, "keys");

    public string Tls => Path.Join(Root, "tls");

    /// <summary>The host name of the certificate: <c>YAAR_WEB_HOSTNAME</c>, else the machine name.</summary>
    public static string HostName()
    {
        var host = Environment.GetEnvironmentVariable(HostVariable);
        return string.IsNullOrWhiteSpace(host) ? Environment.MachineName.ToLowerInvariant() : host.Trim();
    }

    /// <summary>The HTTPS port inside the container: <c>YAAR_WEB_PORT</c>, default 8443.</summary>
    public static int Port() =>
        int.TryParse(Environment.GetEnvironmentVariable(PortVariable), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65536
            ? port
            : 8443;
}
