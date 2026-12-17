using Microsoft.Extensions.DependencyInjection;
using NetProxy.Http.DependencyInjection;
using NetProxy.Shadowsocks.DependencyInjection;
using NetProxy.Socks4.DependencyInjection;
using NetProxy.Socks5.DependencyInjection;
using NetProxy.Trojan.DependencyInjection;

namespace NetProxy.All;

public static class NetProxyServiceCollectionExtensions
{
  /// <summary>Registers everything: HTTP, SOCKS4, SOCKS5, Shadowsocks 2022 and Trojan.</summary>
  public static IServiceCollection AddNetProxy( this IServiceCollection services )
  {
    ArgumentNullException.ThrowIfNull( services );
    return services.AddHttpProxy()
                   .AddSocks4Proxy()
                   .AddSocks5Proxy()
                   .AddShadowsocks2022()
                   .AddTrojanProxy();
  }
}