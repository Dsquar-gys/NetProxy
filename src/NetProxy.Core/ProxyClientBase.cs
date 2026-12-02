using System.Net;
using System.Net.Sockets;
using NetProxy.Abstractions;

namespace NetProxy;

/// <summary>
///   Base class for protocol-specific clients. Delegates transport to
///   an <see cref="IProxyConnector" /> and provides <see cref="HttpClient" /> creation.
/// </summary>
public abstract class ProxyClientBase( ProxyConfiguration configuration ) : IProxyClient
{
  public ProxyConfiguration Configuration { get; } =
    configuration ?? throw new ArgumentNullException( nameof( configuration ) );

  public virtual ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

  public abstract ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint       destination,
                                                        CancellationToken cancellationToken = default );

  public virtual ValueTask<IProxyUdpSession> OpenUdpSessionAsync( CancellationToken cancellationToken = default ) =>
    throw new NotSupportedException( $"Protocol '{Configuration.Protocol}' does not support UDP. " +
                                     $"Capabilities: {Capabilities}." );

  public virtual HttpClient CreateHttpClient( ProxyHttpClientOptions? options = null )
  {
    options ??= new ProxyHttpClientOptions();

    var handler = new SocketsHttpHandler
                  {
                    UseProxy = false,
                    ConnectCallback = async ( ctx, ct ) =>
                                      {
                                        var tcp = await ConnectTcpAsync( ctx.DnsEndPoint, ct ).ConfigureAwait( false );
                                        return tcp.GetStream();
                                      },
                    ConnectTimeout              = options.ConnectTimeout,
                    PooledConnectionLifetime    = options.PooledConnectionLifetime,
                    PooledConnectionIdleTimeout = options.PooledConnectionIdleTimeout
                  };

    options.ConfigureHandler?.Invoke( handler );

    return new HttpClient( handler, true );
  }

  public virtual void      Dispose()      { }
  public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;
}