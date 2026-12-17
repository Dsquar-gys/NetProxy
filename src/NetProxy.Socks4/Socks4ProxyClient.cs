using System.Net;
using System.Net.Sockets;
using NetProxy.Abstractions;

namespace NetProxy.Socks4;

/// <summary><see cref="ITcpProxyClient" /> implementation for SOCKS4/4a proxies.</summary>
public sealed class Socks4ProxyClient( ProxyConfiguration configuration )
  : ProxyClientBase( Validate( configuration ) ), ITcpProxyClient
{
  private readonly Socks4Connector _connector =
    new( configuration.Host, configuration.EffectivePort, configuration.Credentials?.UserName );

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
    return c.Protocol != ProxyProtocol.Socks4
             ? throw new ArgumentException( $"Expected ProxyProtocol.Socks4, got '{c.Protocol}'.", nameof( c ) )
             : c;
  }
}
