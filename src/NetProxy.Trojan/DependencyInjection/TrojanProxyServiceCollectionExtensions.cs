using Microsoft.Extensions.DependencyInjection;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

namespace NetProxy.Trojan.DependencyInjection;

public static class TrojanProxyServiceCollectionExtensions
{
  /// <summary>Registers the Trojan protocol with the proxy client factory.</summary>
  public static IServiceCollection AddTrojanProxy( this IServiceCollection services ) =>
    services.AddProxyProtocol<TrojanProxyRegistration>();
  
  private sealed class TrojanProxyRegistration : IProxyClientRegistration
  {
    public ProxyProtocol Protocol => ProxyProtocol.Trojan;

    public ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

    public IProxyClient Create( IServiceProvider serviceProvider, ProxyConfiguration config ) =>
      new TrojanProxyClient( config );
  }
}
