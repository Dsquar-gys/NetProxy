using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using Org.BouncyCastle.Crypto.Digests;

namespace NetProxy.Trojan;

/// <summary>
///   Trojan-GFW connector. Establishes a TLS connection (disguised as HTTPS),
///   authenticates with the SHA-224 password hash, and sends the destination
///   address. Returns the TLS stream, which becomes the tunnel.
/// </summary>
public sealed class TrojanConnector
{
  private const byte ConnectCommand = 0x01;
  private const byte Ipv4           = 0x01;
  private const byte Domain         = 0x03;
  private const byte Ipv6           = 0x04;

  private readonly string _password;
  private readonly string _proxyHost;
  private readonly int    _proxyPort;

  public TrojanConnector( string proxyHost, int proxyPort, string password )
  {
    if ( string.IsNullOrWhiteSpace( proxyHost ) )
      throw new ArgumentException( "Proxy host cannot be empty.", nameof( proxyHost ) );
    if ( proxyPort is < 1 or > ushort.MaxValue )
      throw new ArgumentOutOfRangeException( nameof( proxyPort ) );
    if ( string.IsNullOrEmpty( password ) )
      throw new ArgumentException( "Password cannot be empty.", nameof( password ) );

    _proxyHost = proxyHost;
    _proxyPort = proxyPort;
    _password  = password;
  }

  public async ValueTask<Stream> ConnectAsync( DnsEndPoint destination, CancellationToken ct = default )
  {
    ArgumentNullException.ThrowIfNull( destination );

    var tcp = new TcpClient { NoDelay = true };
    try
    {
      await tcp.ConnectAsync( _proxyHost, _proxyPort, ct ).ConfigureAwait( false );

      var ssl = new SslStream( tcp.GetStream(), leaveInnerStreamOpen: false );
      await ssl.AuthenticateAsClientAsync(
              new SslClientAuthenticationOptions
              {
                TargetHost = _proxyHost,
                RemoteCertificateValidationCallback = static ( _, _, _, _ ) => true
              },
              ct ).ConfigureAwait( false );

      await ssl.WriteAsync( BuildRequest( destination ), ct ).ConfigureAwait( false );
      return ssl;
    }
    catch
    {
      tcp.Dispose();
      throw;
    }
  }

  private byte[] BuildRequest( DnsEndPoint destination )
  {
    var hash    = ComputeSha224( _password );
    var hashHex = Encoding.ASCII.GetBytes( Convert.ToHexString( hash ).ToLowerInvariant() );
    var address = EncodeAddress( destination.Host );

    // hex(SHA224(password)) | CRLF | CMD | ATYP | ADDR | PORT | CRLF
    var request = new byte[hashHex.Length + 2 + 1 + address.Length + 2 + 2];
    var offset  = 0;
    hashHex.CopyTo( request, offset );
    offset += hashHex.Length;
    request[offset++] = (byte)'\r';
    request[offset++] = (byte)'\n';
    request[offset++] = ConnectCommand;
    address.CopyTo( request, offset );
    offset += address.Length;
    request[offset++] = (byte)( destination.Port >> 8 );
    request[offset++] = (byte)( destination.Port & 0xFF );
    request[offset++] = (byte)'\r';
    request[offset]   = (byte)'\n';

    return request;
  }

  private static byte[] ComputeSha224( string password )
  {
    var bytes  = Encoding.UTF8.GetBytes( password );
    var digest = new Sha224Digest();
    digest.BlockUpdate( bytes, 0, bytes.Length );
    var hash = new byte[digest.GetDigestSize()];
    digest.DoFinal( hash, 0 );
    return hash;
  }

  private static byte[] EncodeAddress( string host )
  {
    if ( IPAddress.TryParse( host, out var ip ) )
    {
      return ip.AddressFamily switch
             {
               AddressFamily.InterNetwork   => [ Ipv4, .. ip.GetAddressBytes() ],
               AddressFamily.InterNetworkV6 => [ Ipv6, .. ip.GetAddressBytes() ],
               _ => throw new TrojanException( $"Unsupported IP address family: {ip.AddressFamily}." )
             };
    }

    var domain = Encoding.ASCII.GetBytes( host );
    return domain.Length is 0 or > 255
             ? throw new TrojanException( "Trojan destination hostname must be 1..255 bytes." )
             : [Domain, (byte)domain.Length, .. domain];
  }
}
