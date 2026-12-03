using Microsoft.Extensions.DependencyInjection;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

namespace NetProxy.Shadowsocks.DependencyInjection;

public static class Shadowsocks2022ProxyServiceCollectionExtensions
{
  /// <summary>Registers the Shadowsocks 2022 protocol with the proxy client factory.</summary>
  public static IServiceCollection AddShadowsocks2022( this IServiceCollection services ) =>
    services.AddProxyProtocol<Shadowsocks2022Registration>();

  private sealed class Shadowsocks2022Registration : IProxyClientRegistration
  {
    public ProxyProtocol Protocol => ProxyProtocol.Shadowsocks2022;

    public ProxyCapabilities Capabilities => ProxyCapabilities.Tcp | ProxyCapabilities.Udp;

    public IProxyClient Create( IServiceProvider serviceProvider, ProxyConfiguration config ) =>
      new Shadowsocks2022ProxyClient( config );
  }
}
