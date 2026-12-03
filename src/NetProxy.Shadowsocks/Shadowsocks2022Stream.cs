using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace NetProxy.Shadowsocks;

/// <summary>
///   Stream adapter for Shadowsocks 2022 TCP. Each logical chunk is framed as
///   <c>AEAD(len:2 BE) || AEAD(payload)</c>. Read and write use independent
///   nonce counters: the request headers consume nonces 0 and 1 on the write
///   side, and the response header + first payload consume nonces 0 and 1 on
///   the read side, so the payload stream continues from nonce 2 in each case.
/// </summary>
internal sealed class Shadowsocks2022Stream : Stream
{
  private const int   MaxChunkLength         = 0x3FFF;
  private const byte  ResponseType           = 0x01;
  private const ulong MaxTimestampSkewSeconds = 30;

  private readonly NetworkStream         _inner;
  private readonly Shadowsocks2022Cipher _cipher;
  private readonly byte[]                _writeSalt;
  private readonly byte[]                _writeSubkey;

  private byte[]? _readSubkey;
  private bool    _readHandshaked;

  private ulong _writeCounter = 2;
  private ulong _readCounter;

  private byte[] _readBuffer = [];
  private int    _readOffset;
  private int    _readCount;

  private bool _disposed;

  public Shadowsocks2022Stream( NetworkStream inner, Shadowsocks2022Cipher cipher, byte[] writeSalt )
  {
    _inner       = inner;
    _cipher      = cipher;
    _writeSalt   = writeSalt;
    _writeSubkey = cipher.DeriveSubkey( writeSalt );
  }

  public override bool CanRead  => true;
  public override bool CanWrite => true;
  public override bool CanSeek  => false;

  public override long Length => throw new NotSupportedException();

  public override long Position
  {
    get => throw new NotSupportedException();
    set => throw new NotSupportedException();
  }

  public override void Flush() { }

  public override Task FlushAsync( CancellationToken cancellationToken ) => Task.CompletedTask;

  // -------------------------------------------------------------------------
  // Synchronous path.
  // -------------------------------------------------------------------------

  public override int Read( byte[] buffer, int offset, int count )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );
    ValidateReadWriteArguments( buffer, offset, count );

    if ( !_readHandshaked )
      ReadHandshake();

    if ( _readCount == 0 )
    {
      var chunk = ReadChunk();
      if ( chunk is null )
        return 0;

      _readBuffer = chunk;
      _readOffset = 0;
      _readCount  = chunk.Length;
    }

    return DrainReadBuffer( buffer.AsSpan( offset, count ) );
  }

  public override void Write( byte[] buffer, int offset, int count )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );
    ValidateReadWriteArguments( buffer, offset, count );

    while ( count > 0 )
    {
      var chunkLength = Math.Min( count, MaxChunkLength );
      WriteChunk( buffer.AsSpan( offset, chunkLength ) );
      offset += chunkLength;
      count  -= chunkLength;
    }
  }

  // -------------------------------------------------------------------------
  // Asynchronous path.
  // -------------------------------------------------------------------------

  public override async ValueTask<int> ReadAsync( Memory<byte>          destination,
                                                  CancellationToken     cancellationToken = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    if ( !_readHandshaked )
      await ReadHandshakeAsync( cancellationToken ).ConfigureAwait( false );

    if ( _readCount == 0 )
    {
      var chunk = await ReadChunkAsync( cancellationToken ).ConfigureAwait( false );
      if ( chunk is null )
        return 0;

      _readBuffer = chunk;
      _readOffset = 0;
      _readCount  = chunk.Length;
    }

    return DrainReadBuffer( destination.Span );
  }

  public override async ValueTask WriteAsync( ReadOnlyMemory<byte>  source,
                                              CancellationToken     cancellationToken = default )
  {
    ObjectDisposedException.ThrowIf( _disposed, this );

    while ( source.Length > 0 )
    {
      var chunkLength = Math.Min( source.Length, MaxChunkLength );
      await WriteChunkAsync( source[..chunkLength], cancellationToken ).ConfigureAwait( false );
      source = source[chunkLength..];
    }
  }

  public override long Seek( long offset, SeekOrigin origin ) => throw new NotSupportedException();

  public override void SetLength( long value ) => throw new NotSupportedException();

  protected override void Dispose( bool disposing )
  {
    if ( disposing && !_disposed )
    {
      _disposed = true;
      CryptographicOperations.ZeroMemory( _writeSubkey );
      if ( _readSubkey is not null )
        CryptographicOperations.ZeroMemory( _readSubkey );
      _inner.Dispose();
    }

    base.Dispose( disposing );
  }

  public override async ValueTask DisposeAsync()
  {
    if ( !_disposed )
    {
      _disposed = true;
      CryptographicOperations.ZeroMemory( _writeSubkey );
      if ( _readSubkey is not null )
        CryptographicOperations.ZeroMemory( _readSubkey );
      await _inner.DisposeAsync().ConfigureAwait( false );
    }

    GC.SuppressFinalize( this );
  }

  private int DrainReadBuffer( Span<byte> destination )
  {
    var take = Math.Min( destination.Length, _readCount );
    _readBuffer.AsSpan( _readOffset, take ).CopyTo( destination );

    _readOffset += take;
    _readCount  -= take;
    if ( _readCount == 0 )
      _readOffset = 0;

    return take;
  }

  // -------------------------------------------------------------------------
  // Response handshake. Performed lazily on the first read, because the server
  // sends the response header together with the first payload from the
  // destination (which only arrives after the application writes, for
  // client-first protocols such as HTTP).
  // -------------------------------------------------------------------------

  private async Task ReadHandshakeAsync( CancellationToken ct )
  {
    var serverSalt = new byte[_cipher.SaltSize];
    await _inner.ReadExactlyAsync( serverSalt, ct ).ConfigureAwait( false );
    _readSubkey = _cipher.DeriveSubkey( serverSalt );

    var encryptedHeader = new byte[11 + _cipher.SaltSize + 16];
    await _inner.ReadExactlyAsync( encryptedHeader, ct ).ConfigureAwait( false );
    var header = _cipher.Decrypt( _readSubkey, Shadowsocks2022Cipher.Nonce( 0 ), encryptedHeader );

    var firstPayload = DecodeResponseHeader( header );

    var encryptedFirstPayload = new byte[firstPayload + 16];
    await _inner.ReadExactlyAsync( encryptedFirstPayload, ct ).ConfigureAwait( false );
    var plain = _cipher.Decrypt( _readSubkey, Shadowsocks2022Cipher.Nonce( 1 ), encryptedFirstPayload );

    _readBuffer     = plain;
    _readOffset     = 0;
    _readCount      = plain.Length;
    _readCounter    = 2;
    _readHandshaked = true;
  }

  private void ReadHandshake()
  {
    var serverSalt = new byte[_cipher.SaltSize];
    _inner.ReadExactly( serverSalt );
    _readSubkey = _cipher.DeriveSubkey( serverSalt );

    var encryptedHeader = new byte[11 + _cipher.SaltSize + 16];
    _inner.ReadExactly( encryptedHeader );
    var header = _cipher.Decrypt( _readSubkey, Shadowsocks2022Cipher.Nonce( 0 ), encryptedHeader );

    var firstPayload = DecodeResponseHeader( header );

    var encryptedFirstPayload = new byte[firstPayload + 16];
    _inner.ReadExactly( encryptedFirstPayload );
    var plain = _cipher.Decrypt( _readSubkey, Shadowsocks2022Cipher.Nonce( 1 ), encryptedFirstPayload );

    _readBuffer     = plain;
    _readOffset     = 0;
    _readCount      = plain.Length;
    _readCounter    = 2;
    _readHandshaked = true;
  }

  private int DecodeResponseHeader( ReadOnlySpan<byte> header )
  {
    var type        = header[0];
    var timestamp   = BinaryPrimitives.ReadUInt64BigEndian( header.Slice( 1, 8 ) );
    var requestSalt = header.Slice( 9, _cipher.SaltSize );
    var length      = BinaryPrimitives.ReadUInt16BigEndian( header.Slice( 9 + _cipher.SaltSize, 2 ) );

    if ( type != ResponseType )
      throw new ShadowsocksException( $"Unexpected response stream type 0x{type:X2}." );
    if ( !CryptographicOperations.FixedTimeEquals( requestSalt, _writeSalt ) )
      throw new ShadowsocksException( "Response request salt does not match the request." );

    var now  = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    var diff = now > timestamp ? now - timestamp : timestamp - now;
    if ( diff > MaxTimestampSkewSeconds )
      throw new ShadowsocksException( $"Response timestamp skew too large ({diff}s)." );

    return length;
  }

  private void WriteChunk( ReadOnlySpan<byte> payload )
  {
    var length = new byte[2];
    BinaryPrimitives.WriteUInt16BigEndian( length, (ushort)payload.Length );

    _inner.Write( _cipher.Encrypt( _writeSubkey!, Shadowsocks2022Cipher.Nonce( _writeCounter++ ), length ) );
    _inner.Write( _cipher.Encrypt( _writeSubkey!, Shadowsocks2022Cipher.Nonce( _writeCounter++ ), payload ) );
  }

  private byte[]? ReadChunk()
  {
    var encryptedLength = new byte[2 + 16];
    try
    {
      _inner.ReadExactly( encryptedLength );
    }
    catch ( EndOfStreamException )
    {
      return null; // clean EOF before the next chunk
    }

    var lengthBytes = _cipher.Decrypt( _readSubkey!, Shadowsocks2022Cipher.Nonce( _readCounter++ ), encryptedLength );
    var length      = BinaryPrimitives.ReadUInt16BigEndian( lengthBytes );

    var encryptedPayload = new byte[length + 16];
    _inner.ReadExactly( encryptedPayload );
    return _cipher.Decrypt( _readSubkey!, Shadowsocks2022Cipher.Nonce( _readCounter++ ), encryptedPayload );
  }

  private async Task WriteChunkAsync( ReadOnlyMemory<byte> payload, CancellationToken ct )
  {
    var length = new byte[2];
    BinaryPrimitives.WriteUInt16BigEndian( length, (ushort)payload.Length );

    var encryptedLength = _cipher.Encrypt( _writeSubkey!, Shadowsocks2022Cipher.Nonce( _writeCounter++ ), length );
    await _inner.WriteAsync( encryptedLength, ct ).ConfigureAwait( false );

    var encryptedPayload = _cipher.Encrypt( _writeSubkey!, Shadowsocks2022Cipher.Nonce( _writeCounter++ ), payload.Span );
    await _inner.WriteAsync( encryptedPayload, ct ).ConfigureAwait( false );
  }

  private async Task<byte[]?> ReadChunkAsync( CancellationToken ct )
  {
    var encryptedLength = new byte[2 + 16];
    try
    {
      await _inner.ReadExactlyAsync( encryptedLength, ct ).ConfigureAwait( false );
    }
    catch ( EndOfStreamException )
    {
      return null; // clean EOF before the next chunk
    }

    var lengthBytes = _cipher.Decrypt( _readSubkey!, Shadowsocks2022Cipher.Nonce( _readCounter++ ), encryptedLength );
    var length      = BinaryPrimitives.ReadUInt16BigEndian( lengthBytes );

    var encryptedPayload = new byte[length + 16];
    await _inner.ReadExactlyAsync( encryptedPayload, ct ).ConfigureAwait( false );
    return _cipher.Decrypt( _readSubkey!, Shadowsocks2022Cipher.Nonce( _readCounter++ ), encryptedPayload );
  }

  private static void ValidateReadWriteArguments( byte[] buffer, int offset, int count )
  {
    ArgumentNullException.ThrowIfNull( buffer );
    ArgumentOutOfRangeException.ThrowIfNegative( offset );
    ArgumentOutOfRangeException.ThrowIfNegative( count );
    if ( buffer.Length - offset < count )
      throw new ArgumentOutOfRangeException( nameof( count ) );
  }
}
