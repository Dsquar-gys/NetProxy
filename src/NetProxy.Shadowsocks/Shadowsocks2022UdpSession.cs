using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using NetProxy.Abstractions;

namespace NetProxy.Shadowsocks;

internal sealed class Shadowsocks2022UdpSession( UdpClient udp, Shadowsocks2022Cipher cipher ) : IProxyUdpSession
{
  private const ulong MaxTimestampSkewSeconds = 30;

  private readonly byte[] _clientSessionId = RandomNumberGenerator.GetBytes( 8 );

  // Per-server-session replay filters, keyed by the server session id from the
  // separate header. Server restarts/relays introduce new server session ids,
  // so a single filter would break; the spec allows one or more server sessions.
  private readonly object                            _filtersGate = new();
  private readonly Dictionary<string, SlidingWindowReplayFilter> _filters = new();

  private bool  _disposed;
  private ulong _nextPacketId;

  public async ValueTask<int> SendAsync( ReadOnlyMemory<byte> data,
                                         DnsEndPoint          destination,
                                         CancellationToken    ct = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    var packetId = _nextPacketId++;

    var header = new byte[16];
    _clientSessionId.CopyTo( header, 0 );
    BinaryPrimitives.WriteUInt64BigEndian( header.AsSpan( 8 ), packetId );

    var encryptedHeader = cipher.EncryptSeparateHeader( header );
    var sessionSubkey   = cipher.DeriveSubkey( header.AsSpan( 0, 8 ) );
    var nonce           = header.AsSpan( 4, 12 ).ToArray();

    var body          = BuildClientBody( destination, data.Span );
    var encryptedBody = cipher.Encrypt( sessionSubkey, nonce, body );

    var packet = new byte[encryptedHeader.Length + encryptedBody.Length];
    encryptedHeader.CopyTo( packet, 0 );
    encryptedBody.CopyTo( packet, encryptedHeader.Length );

    return await udp.SendAsync( packet, ct ).ConfigureAwait( false );
  }

  public async ValueTask<ProxyDatagram> ReceiveAsync( CancellationToken ct = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    var result = await udp.ReceiveAsync( ct ).ConfigureAwait( false );
    var packet = result.Buffer;

    if ( packet.Length < 16 + 16 )
      throw new ShadowsocksException( "UDP packet is too short." );

    var encryptedHeader = packet.AsSpan( 0, 16 );
    var encryptedBody   = packet.AsSpan( 16 );

    var header = cipher.DecryptSeparateHeader( encryptedHeader );

    // The server session id is independent of the client session id; it only
    // names the replay filter to use for this server session.
    var serverSessionId = header.AsSpan( 0, 8 ).ToArray();
    var packetId        = BinaryPrimitives.ReadUInt64BigEndian( header.AsSpan( 8 ) );

    if ( !GetOrCreateFilter( serverSessionId ).CheckAndAdd( packetId ) )
      throw new ShadowsocksException( $"Replay attack detected: packet ID {packetId} is stale or duplicate." );

    var sessionSubkey = cipher.DeriveSubkey( header.AsSpan( 0, 8 ) );
    var nonce         = header.AsSpan( 4, 12 ).ToArray();

    var body = cipher.Decrypt( sessionSubkey, nonce, encryptedBody );

    // Server-to-client body:
    // type(1) | timestamp(8) | client session id(8) | padding len(2) | padding | ATYP | addr | port | payload
    var type = body[0];
    if ( type != 0x01 )
      throw new ShadowsocksException( $"Unexpected UDP body type 0x{type:X2}." );

    var timestamp = BinaryPrimitives.ReadUInt64BigEndian( body.AsSpan( 1, 8 ) );
    ValidateTimestamp( timestamp );

    var clientSessionId = body.AsSpan( 1 + 8, 8 );
    if ( !clientSessionId.SequenceEqual( _clientSessionId ) )
      throw new ShadowsocksException( "UDP response mapped to a different client session." );

    var paddingLength = BinaryPrimitives.ReadUInt16BigEndian( body.AsSpan( 1 + 8 + 8, 2 ) );
    var offset        = 1 + 8 + 8 + 2 + paddingLength;

    var ( source, addressLength ) = Shadowsocks2022Address.Decode( body.AsSpan( offset ) );
    var payload = body.AsSpan( offset + addressLength ).ToArray();

    return new ProxyDatagram( payload, source );
  }

  public void Dispose()
  {
    if ( _disposed ) return;
    _disposed = true;
    udp.Dispose();
  }

  public ValueTask DisposeAsync()
  {
    Dispose();
    return ValueTask.CompletedTask;
  }

  private SlidingWindowReplayFilter GetOrCreateFilter( byte[] serverSessionId )
  {
    var key = Convert.ToHexString( serverSessionId );
    lock ( _filtersGate )
    {
      if ( !_filters.TryGetValue( key, out var filter ) )
      {
        filter     = new SlidingWindowReplayFilter();
        _filters[key] = filter;
      }

      return filter;
    }
  }

  private static void ValidateTimestamp( ulong timestamp )
  {
    var now  = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    var diff = now > timestamp ? now - timestamp : timestamp - now;
    if ( diff > MaxTimestampSkewSeconds )
      throw new ShadowsocksException( $"UDP timestamp skew too large ({diff}s)." );
  }

  private byte[] BuildClientBody( DnsEndPoint destination, ReadOnlySpan<byte> payload )
  {
    // type(1) | timestamp(8) | padding len(2) | ATYP | addr | port | payload
    var address   = Shadowsocks2022Address.Encode( destination.Host, destination.Port );
    var timestamp = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    var body   = new byte[1 + 8 + 2 + address.Length + payload.Length];
    var offset = 0;
    body[offset++] = 0x00;
    BinaryPrimitives.WriteUInt64BigEndian( body.AsSpan( offset ), timestamp );
    offset += 8;
    BinaryPrimitives.WriteUInt16BigEndian( body.AsSpan( offset ), 0 );
    offset += 2;
    address.CopyTo( body, offset );
    offset += address.Length;
    payload.CopyTo( body.AsSpan( offset ) );

    return body;
  }
}
