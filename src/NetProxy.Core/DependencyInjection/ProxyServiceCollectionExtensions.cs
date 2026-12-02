using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetProxy.Abstractions;

namespace NetProxy.DependencyInjection;

public static class ProxyServiceCollectionExtensions
{
  public static IServiceCollection AddProxyClientFactory( this IServiceCollection services )
  {
    ArgumentNullException.ThrowIfNull( services );
    services.TryAddSingleton<IProxyClientFactory, ProxyClientFactory>();
    return services;
  }

  public static IServiceCollection AddProxyProtocol<TRegistration>( this IServiceCollection services )
    where TRegistration : class, IProxyClientRegistration
  {
    ArgumentNullException.ThrowIfNull( services );
    services.AddProxyClientFactory();
    services.TryAddEnumerable( ServiceDescriptor.Singleton<IProxyClientRegistration, TRegistration>() );
    return services;
  }
}