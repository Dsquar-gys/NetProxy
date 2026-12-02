using Microsoft.Extensions.DependencyInjection;
using NetProxy.Http.DependencyInjection;
using NetProxy.Socks5.DependencyInjection;

namespace NetProxy;

public static class NetProxyServiceCollectionExtensions
{
  /// <summary>Registers everything: HTTP and SOCKS5.</summary>
  public static IServiceCollection AddNetProxy( this IServiceCollection services )
  {
    ArgumentNullException.ThrowIfNull( services );
    return services.AddHttpProxy()
                   .AddSocks5Proxy();
  }
}