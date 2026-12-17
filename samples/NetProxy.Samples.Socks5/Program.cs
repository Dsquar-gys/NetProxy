using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetProxy;
using NetProxy.Abstractions;
using NetProxy.Samples.Socks5;
using NetProxy.Socks5.DependencyInjection;

// Options come from appsettings.json, then NETPROXY_* environment variables, then command-line args.
var configuration = new ConfigurationBuilder()
    .SetBasePath( AppContext.BaseDirectory )
    .AddJsonFile( "appsettings.json", optional: false, reloadOnChange: false )
    .AddEnvironmentVariables( "NETPROXY_" )
    .AddCommandLine( args )
    .Build();

var services = new ServiceCollection();
services.AddOptions<Socks5ProxyOptions>().Bind( configuration.GetSection( Socks5ProxyOptions.SectionName ) );
services.AddSocks5Proxy();

await using var provider = services.BuildServiceProvider();

var options = provider.GetRequiredService<IOptions<Socks5ProxyOptions>>().Value;
var factory = provider.GetRequiredService<IProxyClientFactory>();

var proxyConfig = new ProxyConfiguration
                  {
                      Protocol    = ProxyProtocol.Socks5,
                      Host        = options.Host,
                      Port        = options.Port,
                      Credentials = string.IsNullOrWhiteSpace( options.Username )
                                        ? null
                                        : new NetworkCredential( options.Username, options.Password )
                  };

Console.WriteLine( $"Fetching {options.TargetUrl} via {proxyConfig.BuildServerString()}" );

await using var client = (IStreamProxyClient)factory.CreateClient( proxyConfig );
using var http        = client.CreateHttpClient( new ProxyHttpClientOptions { ConnectTimeout = TimeSpan.FromSeconds( 15 ) } );

try
{
    Console.WriteLine( await http.GetStringAsync( options.TargetUrl ) );
    return 0;
}
catch ( Exception ex )
{
    Console.Error.WriteLine( $"Request failed: {ex.Message}" );
    return 1;
}
