using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetProxy;
using NetProxy.Abstractions;
using NetProxy.Http.DependencyInjection;
using NetProxy.Samples.Http;

// Options come from appsettings.json, then NETPROXY_* environment variables, then command-line args.
var configuration = new ConfigurationBuilder()
    .SetBasePath( AppContext.BaseDirectory )
    .AddJsonFile( "appsettings.json", optional: false, reloadOnChange: false )
    .AddEnvironmentVariables( "NETPROXY_" )
    .AddCommandLine( args )
    .Build();

var services = new ServiceCollection();
services.AddOptions<HttpProxyOptions>().Bind( configuration.GetSection( HttpProxyOptions.SectionName ) );
services.AddHttpProxy();

await using var provider = services.BuildServiceProvider();

var options = provider.GetRequiredService<IOptions<HttpProxyOptions>>().Value;
var factory = provider.GetRequiredService<IProxyClientFactory>();

var proxyConfig = new ProxyConfiguration
                  {
                      Protocol    = ProxyProtocol.Http,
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
