namespace NetProxy.Abstractions;

/// <summary>Creates <see cref="IProxyClient" /> from configuration.</summary>
public interface IProxyClientFactory
{
  IProxyClient CreateClient( ProxyConfiguration config );

  bool IsProtocolSupported( ProxyProtocol protocol );

  ProxyCapabilities GetCapabilities( ProxyProtocol protocol );

  IReadOnlyCollection<ProxyProtocol> GetSupportedProtocols();
}