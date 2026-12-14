namespace NetProxy.Abstractions;

/// <summary>
///   High-level proxy client — knows its configuration and capabilities. The
///   transport capabilities are exposed by the sub-interfaces
///   <see cref="IStreamProxyClient" />, <see cref="ITcpProxyClient" /> and
///   <see cref="IUdpProxyClient" />.
/// </summary>
public interface IProxyClient : IAsyncDisposable, IDisposable
{
  ProxyConfiguration Configuration { get; }
  ProxyCapabilities  Capabilities  { get; }
}
