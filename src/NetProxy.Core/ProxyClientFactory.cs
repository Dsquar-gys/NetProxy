using NetProxy.Abstractions;

namespace NetProxy;

/// <summary>
///   Resolves <see cref="IProxyClient" /> from registrations supplied by protocol packages.
///   No reflection, no scanning — just a dictionary.
/// </summary>
public sealed class ProxyClientFactory : IProxyClientFactory
{
  private readonly IReadOnlyDictionary<ProxyProtocol, IProxyClientRegistration> _registrations;
  private readonly IServiceProvider                                             _serviceProvider;

  public ProxyClientFactory( IEnumerable<IProxyClientRegistration> registrations,
                             IServiceProvider                      serviceProvider )
  {
    _serviceProvider = serviceProvider ?? throw new ArgumentNullException( nameof( serviceProvider ) );

    var dict = new Dictionary<ProxyProtocol, IProxyClientRegistration>();
    foreach ( var r in registrations )
      if ( !dict.TryAdd( r.Protocol, r ) )
        throw new InvalidOperationException( $"Duplicate registration for protocol '{r.Protocol}': " +
                                             $"{dict[r.Protocol].GetType().FullName} and {r.GetType().FullName}." );
    _registrations = dict;
  }

  public IProxyClient CreateClient( ProxyConfiguration config )
  {
    ArgumentNullException.ThrowIfNull( config );
    config.Validate();

    if ( !_registrations.TryGetValue( config.Protocol, out var reg ) )
      throw new NotSupportedException( $"Protocol '{config.Protocol}' is not registered. " +
                                       $"Registered: {string.Join( ", ", _registrations.Keys.Select( k => k.Name ) )}." );

    return reg.Create( _serviceProvider, config );
  }

  public bool IsProtocolSupported( ProxyProtocol protocol ) => _registrations.ContainsKey( protocol );

  public ProxyCapabilities GetCapabilities( ProxyProtocol protocol ) =>
    _registrations.TryGetValue( protocol, out var r ) ? r.Capabilities : ProxyCapabilities.None;

  public IReadOnlyCollection<ProxyProtocol> GetSupportedProtocols() => [.. _registrations.Keys];
}