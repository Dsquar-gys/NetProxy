using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetProxy.Socks4;

/// <summary>
///   SOCKS4 / SOCKS4a connector. SOCKS4 tunnels to an IPv4 destination; SOCKS4a
///   adds hostname support by sending 0.0.0.1 as the address followed by the
///   hostname. IPv6 destinations are not supported.
/// </summary>
public sealed class Socks4Connector
{
  private const byte Version        = 0x04;
  private const byte ConnectCommand = 0x01;
  private const byte ReplyGranted   = 0x5A;

  private readonly string  _proxyHost;
  private readonly int     _proxyPort;
  private readonly string? _userId;

  public Socks4Connector( string proxyHost, int proxyPort, string? userId )
  {
    if ( string.IsNullOrWhiteSpace( proxyHost ) )
      throw new ArgumentException( "Proxy host cannot be empty.", nameof( proxyHost ) );
    if ( proxyPort is < 1 or > ushort.MaxValue )
      throw new ArgumentOutOfRangeException( nameof( proxyPort ) );

    _proxyHost = proxyHost;
    _proxyPort = proxyPort;
    _userId    = userId;
  }

  public async ValueTask<TcpClient> ConnectAsync( DnsEndPoint destination, CancellationToken ct = default )
  {
    ArgumentNullException.ThrowIfNull( destination );

    var tcp = new TcpClient { NoDelay = true };
    try
    {
      await tcp.ConnectAsync( _proxyHost, _proxyPort, ct ).ConfigureAwait( false );
      var stream = tcp.GetStream();

      await stream.WriteAsync( BuildRequest( destination ), ct ).ConfigureAwait( false );
      await ReadConnectResponseAsync( stream, ct ).ConfigureAwait( false );

      return tcp;
    }
    catch
    {
      tcp.Dispose();
      throw;
    }
  }

  private byte[] BuildRequest( DnsEndPoint destination )
  {
    var userId = Encoding.UTF8.GetBytes( _userId ?? string.Empty );

    byte[] address;
    byte[]? hostname = null;
    if ( IPAddress.TryParse( destination.Host, out var ip ) )
    {
      if ( ip.AddressFamily != AddressFamily.InterNetwork )
        throw new Socks4Exception( "SOCKS4 supports only IPv4 or hostname destinations." );
      address = ip.GetAddressBytes();
    }
    else
    {
      address  = [ 0, 0, 0, 1 ];
      hostname = Encoding.ASCII.GetBytes( destination.Host );
      if ( hostname.Length is 0 or > 255 )
        throw new Socks4Exception( "SOCKS4 destination hostname must be 1..255 bytes." );
    }

    // VN | CD | DSTPORT | DSTIP | USERID | NULL | [HOSTNAME | NULL]
    var request = new byte[8 + userId.Length + 1 + ( hostname?.Length + 1 ?? 0 )];
    var offset  = 0;
    request[offset++] = Version;
    request[offset++] = ConnectCommand;
    request[offset++] = (byte)( destination.Port >> 8 );
    request[offset++] = (byte)( destination.Port & 0xFF );
    address.CopyTo( request, offset );
    offset += 4;
    userId.CopyTo( request, offset );
    offset += userId.Length;
    request[offset++] = 0;

    if ( hostname is null ) return request;
    
    hostname.CopyTo( request, offset );
    offset          += hostname.Length;
    request[offset] =  0;

    return request;
  }

  private static async Task ReadConnectResponseAsync( NetworkStream stream, CancellationToken ct )
  {
    var response = new byte[8];
    await stream.ReadExactlyAsync( response.AsMemory(), ct ).ConfigureAwait( false );

    if ( response[1] != ReplyGranted )
      throw new Socks4Exception( $"SOCKS4 CONNECT failed with code 0x{response[1]:X2}." );
  }
}
