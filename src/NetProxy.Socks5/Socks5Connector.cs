using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetProxy.Socks5;

/// <summary>
///   SOCKS5 connector (RFC 1928) with optional username/password authentication (RFC 1929).
/// </summary>
public sealed class Socks5Connector
{
  private const byte ConnectCommand = 0x01;

  private const    byte               IPv4       = 0x01;
  private const    byte               DomainName = 0x03;
  private const    byte               IPv6       = 0x04;
  private readonly NetworkCredential? _credentials;

  private readonly string _proxyHost;
  private readonly int    _proxyPort;

  public Socks5Connector( string proxyHost, int proxyPort, NetworkCredential? credentials )
  {
    if ( string.IsNullOrWhiteSpace( proxyHost ) )
      throw new ArgumentException( "Proxy host cannot be empty.", nameof( proxyHost ) );
    if ( proxyPort is < 1 or > ushort.MaxValue )
      throw new ArgumentOutOfRangeException( nameof( proxyPort ) );

    _proxyHost   = proxyHost;
    _proxyPort   = proxyPort;
    _credentials = credentials;
  }

  public async ValueTask<TcpClient> ConnectAsync( DnsEndPoint       destination,
                                                  CancellationToken cancellationToken = default )
  {
    ArgumentNullException.ThrowIfNull( destination );

    var tcp = new TcpClient { NoDelay = true };
    try
    {
      await tcp.ConnectAsync( _proxyHost, _proxyPort, cancellationToken ).ConfigureAwait( false );
      var stream = tcp.GetStream();

      await Socks5Handshake
           .NegotiateAndAuthenticateAsync( stream, _credentials, cancellationToken )
           .ConfigureAwait( false );

      await SendConnectCommandAsync( stream, destination, cancellationToken ).ConfigureAwait( false );
      await ReadConnectResponseAsync( stream, cancellationToken ).ConfigureAwait( false );

      return tcp;
    }
    catch
    {
      tcp.Dispose();
      throw;
    }
  }

  private static async Task SendConnectCommandAsync( NetworkStream     stream,
                                                     DnsEndPoint       destination,
                                                     CancellationToken ct )
  {
    var address = EncodeAddress( destination.Host );

    var request = new byte[3 + address.Length + 2];
    request[0] = Socks5Handshake.Version;
    request[1] = ConnectCommand;
    request[2] = 0x00;

    address.CopyTo( request, 3 );

    var portOffset = 3 + address.Length;
    request[portOffset]     = (byte)( destination.Port >> 8 );
    request[portOffset + 1] = (byte)( destination.Port & 0xFF );

    await stream.WriteAsync( request.AsMemory(), ct ).ConfigureAwait( false );
  }

  private static byte[] EncodeAddress( string host )
  {
    if ( IPAddress.TryParse( host, out var ip ) )
      return ip.AddressFamily switch
             {
               AddressFamily.InterNetwork => [IPv4, .. ip.GetAddressBytes()],
               AddressFamily.InterNetworkV6 => [IPv6, .. ip.GetAddressBytes()],
               _ => throw new Socks5Exception( $"Unsupported IP address family: {ip.AddressFamily}." )
             };

    var hostBytes = Encoding.ASCII.GetBytes( host );
    if ( hostBytes.Length is 0 or > 255 )
      throw new Socks5Exception( "SOCKS5 destination hostname must be 1..255 bytes." );

    return [DomainName, (byte)hostBytes.Length, .. hostBytes];
  }

  private static async Task ReadConnectResponseAsync( NetworkStream stream, CancellationToken ct )
  {
    var header = new byte[4];
    await stream.ReadExactlyAsync( header.AsMemory(), ct ).ConfigureAwait( false );

    if ( header[0] != Socks5Handshake.Version )
      throw new Socks5Exception( $"Invalid SOCKS5 version in CONNECT response: {header[0]:X2}." );
    if ( header[1] != 0x00 )
      throw new Socks5Exception( $"SOCKS5 CONNECT failed: {DescribeReply( header[1] )}." );
    if ( header[2] != 0x00 )
      throw new Socks5Exception( "Invalid SOCKS5 CONNECT response: reserved byte is not zero." );

    var tailLength = header[3] switch
                     {
                       IPv4 => 4 + 2,
                       IPv6 => 16 + 2,
                       DomainName => await ReadOneByteAsync( stream, ct ).ConfigureAwait( false ) + 2,
                       _ => throw new Socks5Exception( $"Unsupported SOCKS5 response address type: 0x{header[3]:X2}." )
                     };

    var tail = new byte[tailLength];
    await stream.ReadExactlyAsync( tail.AsMemory(), ct ).ConfigureAwait( false );
  }

  private static async Task<int> ReadOneByteAsync( NetworkStream stream, CancellationToken ct )
  {
    var one = new byte[1];
    await stream.ReadExactlyAsync( one.AsMemory(), ct ).ConfigureAwait( false );
    return one[0];
  }

  private static string DescribeReply( byte reply ) =>
    reply switch
    {
      0x01 => "general SOCKS server failure",
      0x02 => "connection not allowed by ruleset",
      0x03 => "network unreachable",
      0x04 => "host unreachable",
      0x05 => "connection refused",
      0x06 => "TTL expired",
      0x07 => "command not supported",
      0x08 => "address type not supported",
      _    => $"unknown SOCKS5 error (0x{reply:X2})"
    };
}