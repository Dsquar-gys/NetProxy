namespace NetProxy.Abstractions;

/// <summary>
///   High-level proxy client — knows its configuration and can produce
///   both raw tunnels and preconfigured <see cref="HttpClient" /> instances.
/// </summary>
public interface IProxyClient : IAsyncDisposable, IDisposable
{
  ProxyConfiguration Configuration { get; }
  ProxyCapabilities  Capabilities  { get; }

  HttpClient CreateHttpClient( ProxyHttpClientOptions? options = null );
}
