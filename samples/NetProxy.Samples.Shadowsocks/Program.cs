using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NetProxy;
using NetProxy.Abstractions;
using NetProxy.Samples.Shadowsocks;
using NetProxy.Shadowsocks.DependencyInjection;

var configuration = new ConfigurationBuilder()
    .SetBasePath( AppContext.BaseDirectory )
    .AddJsonFile( "appsettings.json", optional: false, reloadOnChange: false )
    .AddEnvironmentVariables( "NETPROXY_" )
    .AddCommandLine( args )
    .Build();

var services = new ServiceCollection();
services.AddOptions<ShadowsocksProxyOptions>().Bind( configuration.GetSection( ShadowsocksProxyOptions.SectionName ) );
services.AddShadowsocks2022();

await using var provider = services.BuildServiceProvider();

var options = provider.GetRequiredService<IOptions<ShadowsocksProxyOptions>>().Value;
var factory = provider.GetRequiredService<IProxyClientFactory>();

// The Shadowsocks 2022 client reads the PSK from Credentials.Password and the
// cipher method from the "ss-method" extension (see Shadowsocks2022ProxyClient).
var proxyConfig = new ProxyConfiguration
                  {
                      Protocol    = ProxyProtocol.Shadowsocks2022,
                      Host        = options.Host,
                      Port        = options.Port,
                      Credentials = new NetworkCredential( "psk", options.Psk ),
                      Extensions  = new Dictionary<string, object?> { [ "ss-method" ] = options.Method }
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
