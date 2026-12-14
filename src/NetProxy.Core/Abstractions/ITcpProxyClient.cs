using System.Net;
using System.Net.Sockets;

namespace NetProxy.Abstractions;

/// <summary>
///   A stream proxy client that additionally exposes the raw
///   <see cref="TcpClient" />. Only plain protocols (HTTP CONNECT, SOCKS4,
///   SOCKS5) implement this, since for them
///   <see cref="TcpClient.GetStream()" /> is the tunnel.
/// </summary>
public interface ITcpProxyClient : IStreamProxyClient
{
  ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint destination, CancellationToken cancellationToken = default );
}
