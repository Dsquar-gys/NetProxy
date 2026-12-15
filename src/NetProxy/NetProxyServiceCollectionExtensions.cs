using Microsoft.Extensions.DependencyInjection;
using NetProxy.Http.DependencyInjection;
using NetProxy.Shadowsocks.DependencyInjection;
using NetProxy.Socks4.DependencyInjection;
using NetProxy.Socks5.DependencyInjection;

namespace NetProxy;

public static class NetProxyServiceCollectionExtensions
{
  /// <summary>Registers everything: HTTP, SOCKS4, SOCKS5 and Shadowsocks 2022.</summary>
  public static IServiceCollection AddNetProxy( this IServiceCollection services )
  {
    ArgumentNullException.ThrowIfNull( services );
    return services.AddHttpProxy()
                   .AddSocks4Proxy()
                   .AddSocks5Proxy()
                   .AddShadowsocks2022();
  }
}