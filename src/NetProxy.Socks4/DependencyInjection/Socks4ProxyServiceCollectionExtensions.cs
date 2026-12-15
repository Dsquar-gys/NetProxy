using Microsoft.Extensions.DependencyInjection;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

namespace NetProxy.Socks4.DependencyInjection;

public static class Socks4ProxyServiceCollectionExtensions
{
  /// <summary>Registers the SOCKS4 protocol with the proxy client factory.</summary>
  public static IServiceCollection AddSocks4Proxy( this IServiceCollection services ) =>
    services.AddProxyProtocol<Socks4ProxyRegistration>();

  private sealed class Socks4ProxyRegistration : IProxyClientRegistration
  {
    public ProxyProtocol Protocol => ProxyProtocol.Socks4;

    public ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

    public IProxyClient Create( IServiceProvider serviceProvider, ProxyConfiguration config ) =>
      new Socks4ProxyClient( config );
  }
}
