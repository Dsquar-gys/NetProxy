using System.Net.Sockets;

namespace NetProxy;

public sealed class ProxyConnection( Socket socket, Stream stream ) : IAsyncDisposable, IDisposable
{
  private bool _disposed;

  public Socket Socket { get; } = socket ?? throw new ArgumentNullException( nameof( socket ) );
  public Stream Stream { get; } = stream ?? throw new ArgumentNullException( nameof( stream ) );

  /// <inheritdoc />
  public async ValueTask DisposeAsync()
  {
    if ( _disposed ) return;
    _disposed = true;
    await Stream.DisposeAsync().ConfigureAwait( false );
    Socket.Dispose();
  }

  /// <inheritdoc />
  public void Dispose()
  {
    if ( _disposed ) return;
    _disposed = true;
    Stream.Dispose();
    Socket.Dispose();
  }

  public TcpClient ToTcpClient()
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    _disposed = true;

    var tcpClient = new TcpClient();
    tcpClient.Client  = Socket;
    tcpClient.NoDelay = true;

    return tcpClient;
  }
}