using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetProxy.Shadowsocks;

/// <summary>Encodes/decodes the SOCKS5-style address used in Shadowsocks 2022 headers.</summary>
internal static class Shadowsocks2022Address
{
  public static byte[] Encode( string host, int port )
  {
    if ( IPAddress.TryParse( host, out var ip ) )
    {
      var atyp   = ip.AddressFamily == AddressFamily.InterNetworkV6 ? (byte)0x04 : (byte)0x01;
      var addr   = ip.GetAddressBytes();
      var result = new byte[1 + addr.Length + 2];
      result[0] = atyp;
      addr.CopyTo( result, 1 );
      WritePort( result, 1 + addr.Length, port );
      return result;
    }

    var domain = Encoding.ASCII.GetBytes( host );
    if ( domain.Length is 0 or > 255 )
      throw new ShadowsocksException( "Hostname must be 1..255 bytes." );

    var buf = new byte[1 + 1 + domain.Length + 2];
    buf[0] = 0x03;
    buf[1] = (byte)domain.Length;
    domain.CopyTo( buf, 2 );
    WritePort( buf, 2 + domain.Length, port );
    return buf;
  }

  public static (DnsEndPoint Endpoint, int BytesRead) Decode( ReadOnlySpan<byte> buf )
  {
    var    atyp   = buf[0];
    var    offset = 1;
    string host;

    switch ( atyp )
    {
      case 0x01:
        host   =  new IPAddress( buf.Slice( offset, 4 ) ).ToString();
        offset += 4;
        break;
      case 0x04:
        host   =  new IPAddress( buf.Slice( offset, 16 ) ).ToString();
        offset += 16;
        break;
      case 0x03:
        var len = buf[offset++];
        host   =  Encoding.ASCII.GetString( buf.Slice( offset, len ) );
        offset += len;
        break;
      default:
        throw new ShadowsocksException( $"Unsupported ATYP 0x{atyp:X2}." );
    }

    var port = BinaryPrimitives.ReadUInt16BigEndian( buf.Slice( offset ) );
    offset += 2;
    return ( new DnsEndPoint( host, port ), offset );
  }

  private static void WritePort( byte[] buf, int offset, int port )
  {
    buf[offset]     = (byte)( port >> 8 );
    buf[offset + 1] = (byte)( port & 0xFF );
  }
}
