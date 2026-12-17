using System.Net;
using System.Threading.Channels;

namespace NetProxy.Abstractions;

/// <summary>
///   A UDP tunnel bound to a single destination. Send datagrams to
///   <see cref="Target" /> and consume incoming datagrams as an asynchronous
///   stream via <see cref="Incoming" />.
/// </summary>
public interface IProxyUdpTunnel : IAsyncDisposable, IDisposable
{
  DnsEndPoint Target { get; }

  ValueTask<int> SendAsync( ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default );

  /// <summary>Incoming datagram payloads, in arrival order.</summary>
  ChannelReader<byte[]> Incoming { get; }
}
