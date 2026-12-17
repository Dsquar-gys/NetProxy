using System.Net;
using System.Runtime.CompilerServices;
using NetProxy.Abstractions;

namespace NetProxy;

/// <summary>
///   A strongly-typed UDP tunnel bound to a single destination. Wraps a byte
///   <see cref="IProxyUdpTunnel" /> with an <see cref="IUdpMessageCodec{T}" />.
/// </summary>
public sealed class UdpTunnel<T> : IAsyncDisposable, IDisposable
{
  private readonly IUdpMessageCodec<T> _codec;
  private readonly IProxyUdpTunnel     _tunnel;

  public UdpTunnel( IProxyUdpTunnel tunnel, IUdpMessageCodec<T> codec )
  {
    _tunnel = tunnel ?? throw new ArgumentNullException( nameof( tunnel ) );
    _codec  = codec  ?? throw new ArgumentNullException( nameof( codec ) );
  }

  public DnsEndPoint Target => _tunnel.Target;

  public async ValueTask SendAsync( T message, CancellationToken ct = default )
  {
    await _tunnel.SendAsync( _codec.Encode( message ), ct ).ConfigureAwait( false );
  }

  /// <summary>Incoming messages, decoded on demand, in arrival order.</summary>
  public async IAsyncEnumerable<T> ReadAllAsync( [EnumeratorCancellation] CancellationToken ct = default )
  {
    await foreach ( var payload in _tunnel.Incoming.ReadAllAsync( ct ).ConfigureAwait( false ) )
      yield return _codec.Decode( payload );
  }

  public void Dispose() => _tunnel.Dispose();

  public ValueTask DisposeAsync() => _tunnel.DisposeAsync();
}
