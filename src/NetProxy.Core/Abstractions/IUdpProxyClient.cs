namespace NetProxy.Abstractions;

/// <summary>
///   A proxy client that supports UDP.
/// </summary>
public interface IUdpProxyClient : IProxyClient
{
  ValueTask<IProxyUdpSession> OpenUdpSessionAsync( CancellationToken cancellationToken = default );
}