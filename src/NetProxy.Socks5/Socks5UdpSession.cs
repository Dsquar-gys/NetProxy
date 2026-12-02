using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NetProxy.Abstractions;

namespace NetProxy.Socks5;

internal sealed class Socks5UdpSession( UdpClient udp, TcpClient control ) : IProxyUdpSession
{
  private const byte Version    = 0x05;
  private const byte IPv4       = 0x01;
  private const byte DomainName = 0x03;
  private const byte IPv6       = 0x04;

  private bool _disposed;

  public async ValueTask<int> SendAsync( ReadOnlyMemory<byte> data,
                                         DnsEndPoint          destination,
                                         CancellationToken    ct = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    var addressField = EncodeAddress( destination.Host );
    var headerLength = 3 + 1 + addressField.Length + 2;

    var packet = new byte[headerLength + data.Length];
    packet[0] = 0;
    packet[1] = 0;
    packet[2] = 0;
    packet[3] = GetAddressType( destination.Host );
    addressField.CopyTo( packet, 4 );

    var portOffset = 4 + addressField.Length;
    packet[portOffset]     = (byte)( destination.Port >> 8 );
    packet[portOffset + 1] = (byte)( destination.Port & 0xFF );

    data.Span.CopyTo( packet.AsSpan( headerLength ) );

    return await udp.SendAsync( packet, ct ).ConfigureAwait( false );
  }

  public async ValueTask<ProxyDatagram> ReceiveAsync( CancellationToken ct = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    var result = await udp.ReceiveAsync( ct ).ConfigureAwait( false );
    var buffer = result.Buffer;

    if ( buffer.Length < 4 )
      throw new Socks5Exception( "SOCKS5 UDP datagram is too short." );

    var frag = buffer[2];
    if ( frag != 0 )
      throw new Socks5Exception( $"SOCKS5 UDP fragmentation is not supported (FRAG={frag})." );

    var         atyp   = buffer[3];
    var         offset = 4;
    DnsEndPoint source;

    switch ( atyp )
    {
      case IPv4:
        source = new DnsEndPoint( new IPAddress( buffer.AsSpan( offset, 4 ) ).ToString(),
                                  BinaryPrimitives.ReadUInt16BigEndian( buffer.AsSpan( offset + 4, 2 ) ) );
        offset += 6;
        break;
      case IPv6:
        source = new DnsEndPoint( new IPAddress( buffer.AsSpan( offset, 16 ) ).ToString(),
                                  BinaryPrimitives.ReadUInt16BigEndian( buffer.AsSpan( offset + 16, 2 ) ) );
        offset += 18;
        break;
      case DomainName:
        var nameLen = buffer[offset];
        offset++;
        var name = Encoding.ASCII.GetString( buffer, offset, nameLen );
        offset += nameLen;
        var port = BinaryPrimitives.ReadUInt16BigEndian( buffer.AsSpan( offset, 2 ) );
        offset += 2;
        source =  new DnsEndPoint( name, port );
        break;
      default:
        throw new Socks5Exception( $"Unsupported ATYP in UDP response: 0x{atyp:X2}." );
    }

    var data = new byte[buffer.Length - offset];
    Buffer.BlockCopy( buffer, offset, data, 0, data.Length );

    return new ProxyDatagram( data, source );
  }

  public void Dispose()
  {
    if ( _disposed ) return;
    _disposed = true;
    udp.Dispose();
    control.Dispose();
  }

  public ValueTask DisposeAsync()
  {
    try
    {
      if ( _disposed ) return ValueTask.CompletedTask;
      _disposed = true;
      udp.Dispose();
      control.Dispose();
      return ValueTask.CompletedTask;
    }
    catch ( Exception exception )
    {
      return ValueTask.FromException( exception );
    }
  }

  private static byte GetAddressType( string host )
  {
    if ( !IPAddress.TryParse( host, out var ip ) ) return DomainName;
    return ip.AddressFamily == AddressFamily.InterNetworkV6 ? IPv6 : IPv4;
  }

  private static byte[] EncodeAddress( string host )
  {
    if ( IPAddress.TryParse( host, out var ip ) )
      return ip.AddressFamily switch
             {
               AddressFamily.InterNetwork => ip.GetAddressBytes(),
               AddressFamily.InterNetworkV6 => ip.GetAddressBytes(),
               _ => throw new Socks5Exception( $"Unsupported IP family: {ip.AddressFamily}." )
             };

    var bytes = Encoding.ASCII.GetBytes( host );
    if ( bytes.Length is 0 or > 255 )
      throw new Socks5Exception( "SOCKS5 hostname must be 1..255 bytes." );

    var result = new byte[1 + bytes.Length];
    result[0] = (byte)bytes.Length;
    bytes.CopyTo( result, 1 );
    return result;
  }
}