using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using NetProxy.Abstractions;

namespace NetProxy.Shadowsocks;

/// <summary><see cref="IEncryptedProxyClient" /> implementation for Shadowsocks 2022.</summary>
public sealed class Shadowsocks2022ProxyClient : ProxyClientBase, IEncryptedProxyClient, IUdpProxyClient
{
  private const byte TypeClient       = 0x00;
  private const int  MaxPaddingLength = 900;

  private readonly Shadowsocks2022Cipher _cipher;
  private readonly string                _proxyHost;
  private readonly int                   _proxyPort;

  public Shadowsocks2022ProxyClient( ProxyConfiguration configuration ) : base( Validate( configuration ) )
  {
    var method = configuration.GetExtension<string>( "ss-method" ) ?? "2022-blake3-aes-256-gcm";
    var psk    = configuration.Credentials?.Password
                 ?? throw new ArgumentException( "Shadowsocks 2022 requires a base64 PSK in Credentials.Password.",
                                                 nameof( configuration ) );

    _cipher    = new Shadowsocks2022Cipher( method, psk );
    _proxyHost = configuration.Host;
    _proxyPort = configuration.EffectivePort;
  }

  public override ProxyCapabilities Capabilities => ProxyCapabilities.Tcp | ProxyCapabilities.Udp;

  public override async ValueTask<Stream> ConnectStreamAsync( DnsEndPoint       destination,
                                                              CancellationToken ct = default )
  {
    var tcp = new TcpClient { NoDelay = true };
    try
    {
      await tcp.ConnectAsync( _proxyHost, _proxyPort, ct ).ConfigureAwait( false );
      var stream = tcp.GetStream();

      var clientSalt  = _cipher.GenerateSalt();
      var writeSubkey = _cipher.DeriveSubkey( clientSalt );

      // Request variable-length header: ATYP | addr | port | padding len | padding.
      var address       = Shadowsocks2022Address.Encode( destination.Host, destination.Port );
      var paddingLength = RandomNumberGenerator.GetInt32( 1, MaxPaddingLength + 1 );
      var variableHeader = new byte[address.Length + 2 + paddingLength];
      address.CopyTo( variableHeader, 0 );
      BinaryPrimitives.WriteUInt16BigEndian( variableHeader.AsSpan( address.Length ), (ushort)paddingLength );
      RandomNumberGenerator.Fill( variableHeader.AsSpan( address.Length + 2, paddingLength ) );

      // Request fixed-length header: type | timestamp | length (of the variable header).
      var fixedHeader = new byte[11];
      fixedHeader[0] = TypeClient;
      BinaryPrimitives.WriteUInt64BigEndian( fixedHeader.AsSpan( 1 ), (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds() );
      BinaryPrimitives.WriteUInt16BigEndian( fixedHeader.AsSpan( 9 ), (ushort)variableHeader.Length );

      // salt || AEAD(fixed header, nonce 0) || AEAD(variable header, nonce 1), in one write.
      var encryptedFixed = _cipher.Encrypt( writeSubkey, Shadowsocks2022Cipher.Nonce( 0 ), fixedHeader );
      var encryptedVar   = _cipher.Encrypt( writeSubkey, Shadowsocks2022Cipher.Nonce( 1 ), variableHeader );
      var request        = new byte[clientSalt.Length + encryptedFixed.Length + encryptedVar.Length];
      clientSalt.CopyTo( request, 0 );
      encryptedFixed.CopyTo( request, clientSalt.Length );
      encryptedVar.CopyTo( request, clientSalt.Length + encryptedFixed.Length );
      await stream.WriteAsync( request, ct ).ConfigureAwait( false );

      // The stream owns the socket and reads the response header lazily on its first read.
      return new Shadowsocks2022Stream( stream, _cipher, clientSalt );
    }
    catch
    {
      tcp.Dispose();
      throw;
    }
  }

  public async ValueTask<IProxyUdpSession> OpenUdpSessionAsync( CancellationToken ct = default )
  {
    var addresses = await Dns.GetHostAddressesAsync( _proxyHost, ct ).ConfigureAwait( false );
    var ip        = addresses.FirstOrDefault( a => a.AddressFamily == AddressFamily.InterNetwork )
                    ?? addresses.FirstOrDefault()
                    ?? throw new ShadowsocksException( $"Could not resolve proxy host '{_proxyHost}'." );

    var udp = new UdpClient( ip.AddressFamily );
    try
    {
      udp.Connect( new IPEndPoint( ip, _proxyPort ) );
      return new Shadowsocks2022UdpSession( udp, _cipher );
    }
    catch
    {
      udp.Dispose();
      throw;
    }
  }

  public override void Dispose()
  {
    _cipher.Dispose();
    base.Dispose();
  }

  public override ValueTask DisposeAsync()
  {
    _cipher.Dispose();
    return base.DisposeAsync();
  }

  private static ProxyConfiguration Validate( ProxyConfiguration c )
  {
    ArgumentNullException.ThrowIfNull( c );
    c.Validate();
    return c.Protocol != ProxyProtocol.Shadowsocks2022
             ? throw new ArgumentException( $"Expected ProxyProtocol.Shadowsocks2022, got '{c.Protocol}'.",
                                            nameof( c ) )
             : c;
  }
}
