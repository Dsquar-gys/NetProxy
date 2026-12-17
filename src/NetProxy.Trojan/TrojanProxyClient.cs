using System.Net;
using NetProxy.Abstractions;

namespace NetProxy.Trojan;

/// <summary><see cref="IStreamProxyClient" /> implementation for Trojan-GFW proxies.</summary>
public sealed class TrojanProxyClient( ProxyConfiguration configuration )
  : ProxyClientBase( Validate( configuration ) ), IStreamProxyClient
{
  private readonly TrojanConnector _connector = new(
    configuration.Host,
    configuration.EffectivePort,
    configuration.Credentials!.Password );

  public override ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

  public override ValueTask<Stream> ConnectStreamAsync( DnsEndPoint destination, CancellationToken ct = default ) =>
    _connector.ConnectAsync( destination, ct );

  private static ProxyConfiguration Validate( ProxyConfiguration c )
  {
    ArgumentNullException.ThrowIfNull( c );
    c.Validate();

    if ( c.Protocol != ProxyProtocol.Trojan )
      throw new ArgumentException( $"Expected ProxyProtocol.Trojan, got '{c.Protocol}'.", nameof( c ) );
    return string.IsNullOrEmpty( c.Credentials?.Password )
             ? throw new ArgumentException( "Trojan requires a password in Credentials.Password.", nameof( c ) )
             : c;
  }
}
