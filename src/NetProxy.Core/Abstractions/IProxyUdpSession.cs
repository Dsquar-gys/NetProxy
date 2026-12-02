using System.Net;

namespace NetProxy.Abstractions;

/// <summary>
///   A bidirectional UDP relay session through the proxy.
///   The protocol (SOCKS5 UDP ASSOCIATE, MASQUE, …) is encapsulated:
///   each datagram is routed to/from an arbitrary destination.
/// </summary>
public interface IProxyUdpSession : IAsyncDisposable, IDisposable
{
  /// <summary>Send a datagram to <paramref name="destination" /> through the relay.</summary>
  ValueTask<int> SendAsync( ReadOnlyMemory<byte> data,
                            DnsEndPoint          destination,
                            CancellationToken    cancellationToken = default );

  /// <summary>Receive a datagram from any destination. Source may be a domain name.</summary>
  ValueTask<ProxyDatagram> ReceiveAsync( CancellationToken cancellationToken = default );
}