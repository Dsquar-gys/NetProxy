namespace NetProxy.Shadowsocks;

/// <summary>
///   Bitmap-based sliding window replay filter, ported from WireGuard's
///   <c>counter_validate</c> approach. Thread-safe for concurrent Send/Receive.
/// </summary>
internal sealed class SlidingWindowReplayFilter
{
  private const int   BlockBitLog = 6;
  private const int   BlockBits   = 1 << BlockBitLog;
  private const int   RingBlocks  = 1 << 7;
  private const ulong WindowSize  = ( RingBlocks - 1 ) * (ulong)BlockBits;

  private readonly object  _gate = new();
  private readonly ulong[] _ring = new ulong[RingBlocks];
  private          ulong   _lastPacketId;
  private          bool    _initialized;

  /// <summary>
  ///   Returns <c>true</c> if <paramref name="packetId" /> is fresh and within the window.
  ///   On success the ID is committed (future calls with the same ID return <c>false</c>).
  /// </summary>
  public bool CheckAndAdd( ulong packetId )
  {
    lock ( _gate )
    {
      if ( !_initialized )
      {
        _initialized  = true;
        _lastPacketId = packetId;
        Array.Clear( _ring );
        _ring[packetId % RingBlocks] = 1UL << (int)( packetId % BlockBits );
        return true;
      }

      if ( packetId + WindowSize < _lastPacketId )
        return false;

      if ( packetId > _lastPacketId + WindowSize )
        return false;

      var blockIndex = packetId % RingBlocks;
      var bitIndex   = (int)( packetId % BlockBits );
      var mask       = 1UL << bitIndex;

      if ( packetId == _lastPacketId )
        return false;

      if ( ( _ring[blockIndex] & mask ) != 0 )
        return false;

      if ( packetId > _lastPacketId )
      {
        var oldBlock = _lastPacketId % RingBlocks;
        if ( blockIndex != oldBlock )
        {
          var blocksToClear                               = ( packetId - _lastPacketId ) / BlockBits;
          if ( blocksToClear > RingBlocks ) blocksToClear = RingBlocks;
          for ( ulong i = 1; i <= blocksToClear; i++ )
            _ring[( oldBlock + i ) % RingBlocks] = 0;
        }

        _lastPacketId = packetId;
      }

      _ring[blockIndex] |= mask;
      return true;
    }
  }
}