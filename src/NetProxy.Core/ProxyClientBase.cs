using System.Net;
using NetProxy.Abstractions;

namespace NetProxy;

/// <summary>
///   Base class for stream-based (TCP) proxy clients.
/// </summary>
public abstract class ProxyClientBase( ProxyConfiguration configuration ) : IStreamProxyClient
{
  public ProxyConfiguration Configuration { get; } =
    configuration ?? throw new ArgumentNullException( nameof( configuration ) );

  public virtual ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

  /// <summary>
  ///   Connects the underlying tunnel and returns the data stream: the raw
  ///   socket stream for plain protocols, or the encrypted protocol stream for
  ///   Shadowsocks. Used by <see cref="CreateHttpClient" />.
  /// </summary>
  public abstract ValueTask<Stream> ConnectStreamAsync( DnsEndPoint       destination,
                                                        CancellationToken cancellationToken = default );

  public virtual HttpClient CreateHttpClient( ProxyHttpClientOptions? options = null )
  {
    options ??= new ProxyHttpClientOptions();

    var handler = new SocketsHttpHandler
                  {
                    UseProxy = false,
                    ConnectCallback = ( ctx, ct ) => ConnectStreamAsync( ctx.DnsEndPoint, ct ),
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
