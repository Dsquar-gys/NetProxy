using System.Net;

namespace NetProxy.Abstractions;

/// <summary>Convenience helpers for <see cref="IUdpProxyClient" />.</summary>
public static class UdpProxyClientExtensions
{
  /// <summary>
  ///   Opens a UDP tunnel bound to a single <paramref name="target" />, so
  ///   datagrams can be sent and received without repeating the address on
  ///   every call.
  /// </summary>
  public static async ValueTask<IProxyUdpTunnel> OpenUdpTunnelAsync( this IUdpProxyClient client,
                                                                     DnsEndPoint       target,
                                                                     CancellationToken ct = default )
  {
    ArgumentNullException.ThrowIfNull( client );
    var session = await client.OpenUdpSessionAsync( ct ).ConfigureAwait( false );
    return new ProxyUdpTunnel( session, target );
  }

  /// <summary>
  ///   Opens a strongly-typed UDP tunnel bound to a single
  ///   <paramref name="target" />, using <paramref name="codec" /> to
  ///   serialize/deserialize messages of type <typeparamref name="T" />.
  /// </summary>
  public static async ValueTask<UdpTunnel<T>> OpenUdpTunnelAsync<T>( this IUdpProxyClient client,
                                                                     DnsEndPoint        target,
                                                                     IUdpMessageCodec<T> codec,
                                                                     CancellationToken  ct = default )
  {
    ArgumentNullException.ThrowIfNull( client );
    var tunnel = await client.OpenUdpTunnelAsync( target, ct ).ConfigureAwait( false );
    return new UdpTunnel<T>( tunnel, codec );
  }
}
