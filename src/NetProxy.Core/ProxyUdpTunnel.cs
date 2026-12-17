using System.Net;
using System.Threading.Channels;
using NetProxy.Abstractions;

namespace NetProxy;

/// <summary>
///   A UDP tunnel bound to a single destination, backed by an
///   <see cref="IProxyUdpSession" />. A background loop receives datagrams and
///   buffers them into a <see cref="Channel{T}" /> for streaming consumption.
/// </summary>
public sealed class ProxyUdpTunnel : IProxyUdpTunnel
{
  private readonly IProxyUdpSession        _session;
  private readonly Channel<byte[]>         _incoming = Channel.CreateUnbounded<byte[]>();
  private readonly CancellationTokenSource _cts      = new();
  private readonly Task                    _pump;
  private          bool                    _disposed;

  public ProxyUdpTunnel( IProxyUdpSession session, DnsEndPoint target )
  {
    _session = session ?? throw new ArgumentNullException( nameof( session ) );
    Target   = target  ?? throw new ArgumentNullException( nameof( target ) );
    _pump    = PumpAsync( _cts.Token );
  }

  public DnsEndPoint Target { get; }

  public ChannelReader<byte[]> Incoming => _incoming.Reader;

  public ValueTask<int> SendAsync( ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );
    return _session.SendAsync( data, Target, cancellationToken );
  }

  public void Dispose()
  {
    if ( _disposed ) return;
    _disposed = true;
    _cts.Cancel();
    _session.Dispose();
  }

  public async ValueTask DisposeAsync()
  {
    if ( _disposed ) return;
    _disposed = true;
    _cts.Cancel();
    await _session.DisposeAsync().ConfigureAwait( false );
    await _pump.ConfigureAwait( false );
  }

  private async Task PumpAsync( CancellationToken ct )
  {
    Exception? error = null;
    try
    {
      while ( !ct.IsCancellationRequested )
      {
        var datagram = await _session.ReceiveAsync( ct ).ConfigureAwait( false );
        await _incoming.Writer.WriteAsync( datagram.Data, ct ).ConfigureAwait( false );
      }
    }
    catch ( OperationCanceledException ) { }
    catch ( ObjectDisposedException ) { }
    catch ( Exception ex )
    {
      error = ex;
    }
    finally
    {
      _incoming.Writer.TryComplete( error );
    }
  }
}
