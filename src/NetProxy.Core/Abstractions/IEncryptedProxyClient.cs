using System.Net;
using System.Net.Sockets;

namespace NetProxy.Abstractions;

/// <summary>
///   A proxy client for protocols that encrypt the tunnel. These
///   expose the protocol-aware stream, since a <see cref="TcpClient" />'s raw
///   stream would bypass the encryption.
/// </summary>
public interface IEncryptedProxyClient : IProxyClient
{
  ValueTask<Stream> ConnectStreamAsync( DnsEndPoint destination, CancellationToken cancellationToken = default );
}