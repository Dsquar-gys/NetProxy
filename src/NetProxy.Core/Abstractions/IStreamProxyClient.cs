using System.Net;

namespace NetProxy.Abstractions;

/// <summary>
///   A proxy client that tunnels TCP as a <see cref="Stream" /> (plain or
///   encrypted). This is the interface that can produce an
///   <see cref="HttpClient" />, because <see cref="CreateHttpClient" /> is built
///   on top of <see cref="ConnectStreamAsync" />.
/// </summary>
public interface IStreamProxyClient : IProxyClient
{
  ValueTask<Stream> ConnectStreamAsync( DnsEndPoint destination, CancellationToken cancellationToken = default );

  HttpClient CreateHttpClient( ProxyHttpClientOptions? options = null );
}
