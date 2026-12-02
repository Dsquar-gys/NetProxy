using Microsoft.Extensions.DependencyInjection;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

namespace NetProxy.Http.DependencyInjection;

public static class HttpProxyServiceCollectionExtensions
{
  public static IServiceCollection AddHttpProxy( this IServiceCollection services ) =>
    services.AddProxyProtocol<HttpProxyRegistration>();

  private sealed class HttpProxyRegistration : IProxyClientRegistration
  {
    public ProxyProtocol     Protocol                                            => ProxyProtocol.Http;
    public ProxyCapabilities Capabilities                                        => ProxyCapabilities.Tcp;
    public IProxyClient      Create( IServiceProvider sp, ProxyConfiguration c ) => new HttpProxyClient( c );
  }
}