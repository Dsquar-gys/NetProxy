using Microsoft.Extensions.DependencyInjection;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

namespace NetProxy.Socks5.DependencyInjection;

public static class Socks5ProxyServiceCollectionExtensions
{
  public static IServiceCollection AddSocks5Proxy( this IServiceCollection services ) =>
    services.AddProxyProtocol<Socks5ProxyRegistration>();

  private sealed class Socks5ProxyRegistration : IProxyClientRegistration
  {
    public ProxyProtocol Protocol => ProxyProtocol.Socks5;

    public ProxyCapabilities Capabilities => ProxyCapabilities.Tcp | ProxyCapabilities.Udp;

    public IProxyClient Create( IServiceProvider serviceProvider, ProxyConfiguration config ) =>
      new Socks5ProxyClient( config );
  }
}