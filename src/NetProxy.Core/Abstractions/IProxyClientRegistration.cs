namespace NetProxy.Abstractions;

/// <summary>
///   Protocol package registers one of these with DI to plug itself into the factory.
/// </summary>
public interface IProxyClientRegistration
{
  ProxyProtocol Protocol { get; }

  ProxyCapabilities Capabilities { get; }

  IProxyClient Create( IServiceProvider serviceProvider, ProxyConfiguration config );
}