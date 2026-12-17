using System.Net;
using System.Net.Sockets;
using NetProxy.Abstractions;

namespace NetProxy.Socks5;

/// <summary><see cref="IProxyClient" /> implementation for SOCKS5 proxies.</summary>
public sealed class Socks5ProxyClient : ProxyClientBase, ITcpProxyClient, IUdpProxyClient
{
  private const    byte               UdpAssociateCommand = 0x03;
  private readonly NetworkCredential? _credentials;
  private readonly string             _proxyHost;
  private readonly int                _proxyPort;

  private readonly Socks5Connector _tcpConnector;

  public Socks5ProxyClient( ProxyConfiguration configuration ) : base( Validate( configuration ) )
  {
    _proxyHost    = configuration.Host;
    _proxyPort    = configuration.EffectivePort;
    _credentials  = configuration.Credentials;
    _tcpConnector = new Socks5Connector( _proxyHost, _proxyPort, _credentials );
  }

  public override ProxyCapabilities Capabilities => ProxyCapabilities.Tcp | ProxyCapabilities.Udp;

  public ValueTask<TcpClient> ConnectTcpAsync( DnsEndPoint destination, CancellationToken ct = default ) =>
    _tcpConnector.ConnectAsync( destination, ct );

  public override async ValueTask<Stream> ConnectStreamAsync( DnsEndPoint       destination,
                                                              CancellationToken ct = default )
  {
    var tcp = await ConnectTcpAsync( destination, ct ).ConfigureAwait( false );
    return tcp.GetStream();
  }

  public async ValueTask<IProxyUdpSession> OpenUdpSessionAsync( CancellationToken ct = default )
  {
    var        control = new TcpClient { NoDelay = true };
    UdpClient? udp     = null;
    try
    {
      await control.ConnectAsync( _proxyHost, _proxyPort, ct ).ConfigureAwait( false );
      var stream = control.GetStream();

      await Socks5Handshake
           .NegotiateAndAuthenticateAsync( stream, _credentials, ct )
           .ConfigureAwait( false );

      await SendUdpAssociateAsync( stream, ct ).ConfigureAwait( false );
      var relayEndpoint = await ReadUdpAssociateResponseAsync( stream, ct ).ConfigureAwait( false );

      udp = new UdpClient( AddressFamily.InterNetwork );

      var relayAddress = relayEndpoint.Address.Equals( IPAddress.Any )
                           ? ( await Dns.GetHostAddressesAsync( _proxyHost, ct ).ConfigureAwait( false ) )[0]
                           : relayEndpoint.Address;

      udp.Connect( new IPEndPoint( relayAddress, relayEndpoint.Port ) );

      return new Socks5UdpSession( udp, control );
    }
    catch
    {
      udp?.Dispose();
      control.Dispose();
      throw;
    }
  }

  private static async Task SendUdpAssociateAsync( NetworkStream stream, CancellationToken ct )
  {
    var request = new byte[] { Socks5Handshake.Version, UdpAssociateCommand, 0x00, 0x01, 0, 0, 0, 0, 0, 0 };
    await stream.WriteAsync( request.AsMemory(), ct ).ConfigureAwait( false );
  }

  private static async Task<IPEndPoint> ReadUdpAssociateResponseAsync( NetworkStream stream, CancellationToken ct )
  {
    var header = new byte[4];
    await stream.ReadExactlyAsync( header.AsMemory(), ct ).ConfigureAwait( false );

    if ( header[0] != Socks5Handshake.Version ) throw new Socks5Exception( $"Invalid version: {header[0]:X2}." );
    if ( header[1] != 0x00 ) throw new Socks5Exception( $"UDP ASSOCIATE failed: 0x{header[1]:X2}." );

    switch ( header[3] )
    {
      case 0x01:
      {
        var buf = new byte[6];
        await stream.ReadExactlyAsync( buf.AsMemory(), ct ).ConfigureAwait( false );
        var addr = new IPAddress( buf.AsSpan( 0, 4 ) );
        var port = ( buf[4] << 8 ) | buf[5];
        return new IPEndPoint( addr, port );
      }
      case 0x04:
      {
        var buf = new byte[18];
        await stream.ReadExactlyAsync( buf.AsMemory(), ct ).ConfigureAwait( false );
        var addr = new IPAddress( buf.AsSpan( 0, 16 ) );
        var port = ( buf[16] << 8 ) | buf[17];
        return new IPEndPoint( addr, port );
      }
      default:
        throw new Socks5Exception( $"UDP ASSOCIATE returned ATYP 0x{header[3]:X2}, which is not allowed." );
    }
  }

  private static ProxyConfiguration Validate( ProxyConfiguration c )
  {
    ArgumentNullException.ThrowIfNull( c );
    c.Validate();
    return c.Protocol != ProxyProtocol.Socks5
             ? throw new ArgumentException( $"Expected ProxyProtocol.Socks5, got '{c.Protocol}'.", nameof( c ) )
             : c;
  }
}