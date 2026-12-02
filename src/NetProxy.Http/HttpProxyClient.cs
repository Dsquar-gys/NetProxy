using System.Net;
using System.Net.Sockets;
using NetProxy.Abstractions;

namespace NetProxy.Http;

/// <summary>
///   <see cref="IProxyClient" /> implementation for HTTP CONNECT proxies.
/// </summary>
public sealed class HttpProxyClient( ProxyConfiguration configuration ) : ProxyClientBase( Validate( configuration ) )
{
  private readonly HttpConnector _connector =
    new( configuration.Host, configuration.EffectivePort, configuration.Credentials );

  public override ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

  public override ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint destination, CancellationToken ct = default ) =>
    _connector.ConnectAsync( destination, ct );

  private static ProxyConfiguration Validate( ProxyConfiguration c )
  {
    ArgumentNullException.ThrowIfNull( c );
    c.Validate();
    return c.Protocol != ProxyProtocol.Http
             ? throw new ArgumentException( $"Expected ProxyProtocol.Http, got '{c.Protocol}'.", nameof( c ) )
             : c;
  }
}