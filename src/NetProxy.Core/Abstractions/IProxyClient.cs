using System.Net;
using System.Net.Sockets;

namespace NetProxy.Abstractions;

/// <summary>
///   High-level proxy client — knows its configuration and can produce
///   both raw tunnels and preconfigured <see cref="HttpClient" /> instances.
/// </summary>
public interface IProxyClient
{
  ProxyConfiguration Configuration { get; }
  ProxyCapabilities  Capabilities  { get; }

  ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint       destination,
                                        CancellationToken cancellationToken = default );

  ValueTask<IProxyUdpSession> OpenUdpSessionAsync( CancellationToken cancellationToken = default );

  HttpClient CreateHttpClient( ProxyHttpClientOptions? options = null );
}