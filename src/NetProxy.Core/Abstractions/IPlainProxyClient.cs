using System.Net;
using System.Net.Sockets;

namespace NetProxy.Abstractions;

public interface IPlainProxyClient : IProxyClient
{
  ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint destination, CancellationToken cancellationToken = default );
}
