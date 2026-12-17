using System.Net;
using System.Net.Sockets;
using NetProxy.Abstractions;

namespace NetProxy.Http;

/// <summary><see cref="ITcpProxyClient" /> implementation for HTTP CONNECT proxies.</summary>
public sealed class HttpProxyClient( ProxyConfiguration configuration )
  : ProxyClientBase( Validate( configuration ) ), ITcpProxyClient
{
  private readonly HttpConnector _connector =
    new( configuration.Host, configuration.EffectivePort, configuration.Credentials );

  public override ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

  public ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint destination, CancellationToken ct = default ) =>
    _connector.ConnectAsync( destination, ct );

  public override async ValueTask<Stream> ConnectStreamAsync( DnsEndPoint       destination,
                                                              CancellationToken ct = default )
  {
    var tcp = await ConnectTcpAsync( destination, ct ).ConfigureAwait( false );
    return tcp.GetStream();
  }

  private static ProxyConfiguration Validate( ProxyConfiguration c )
  {
    ArgumentNullException.ThrowIfNull( c );
    c.Validate();
    return c.Protocol != ProxyProtocol.Http
             ? throw new ArgumentException( $"Expected ProxyProtocol.Http, got '{c.Protocol}'.", nameof( c ) )
             : c;
  }
}
