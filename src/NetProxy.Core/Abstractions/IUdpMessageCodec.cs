namespace NetProxy.Abstractions;

/// <summary>
///   Converts between a message type <typeparamref name="T" /> and UDP payload
///   bytes. Implementations may use any serializer (System.Text.Json,
///   MessagePack, protobuf, a hand-rolled binary format, …).
/// </summary>
public interface IUdpMessageCodec<T>
{
  byte[] Encode( T message );

  T Decode( ReadOnlyMemory<byte> payload );
}
