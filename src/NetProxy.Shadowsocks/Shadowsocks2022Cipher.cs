using System.Buffers.Binary;
using System.Security.Cryptography;
using Blake3;

namespace NetProxy.Shadowsocks;

internal sealed class Shadowsocks2022Cipher : IDisposable
{
  private static readonly byte[] SessionContext = [.. "shadowsocks 2022 session subkey"u8];

  private readonly byte[] _psk;
  private readonly int    _keySize;

  public Shadowsocks2022Cipher( string method, string base64Psk )
  {
    ( var keySize, SaltSize ) = method switch
                                {
                                  "2022-blake3-aes-128-gcm" => ( 16, 16 ),
                                  "2022-blake3-aes-256-gcm" => ( 32, 32 ),
                                  _ => throw new NotSupportedException( $"Method '{method}' is not supported." )
                                };

    _keySize = keySize;
    _psk     = Convert.FromBase64String( base64Psk );
    if ( _psk.Length != keySize )
      throw new ArgumentException( $"PSK must be {keySize} bytes for '{method}', got {_psk.Length}." );
  }

  public int SaltSize { get; }

  public void Dispose() => CryptographicOperations.ZeroMemory( _psk );

  public byte[] GenerateSalt() => RandomNumberGenerator.GetBytes( SaltSize );

  /// <summary>Builds the 12-byte little-endian AEAD nonce for the given counter.</summary>
  internal static byte[] Nonce( ulong counter )
  {
    var nonce = new byte[12];
    BinaryPrimitives.WriteUInt64LittleEndian( nonce, counter );
    return nonce;
  }

  public byte[] DeriveSubkey( ReadOnlySpan<byte> salt )
  {
    var material = new byte[_psk.Length + salt.Length];
    _psk.CopyTo( material );
    salt.CopyTo( material.AsSpan( _psk.Length ) );

    using var hasher = Hasher.NewDeriveKey( SessionContext );
    hasher.Update( material );
    var derived = hasher.Finalize();
    return derived.AsSpan()[.._keySize].ToArray();
  }

  public byte[] Encrypt( ReadOnlySpan<byte> subkey, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext )
  {
    var       output = new byte[plaintext.Length + 16];
    using var aes    = new AesGcm( subkey, 16 );
    aes.Encrypt( nonce, plaintext, output.AsSpan( 0, plaintext.Length ), output.AsSpan( plaintext.Length, 16 ) );
    return output;
  }

  public byte[] Decrypt( ReadOnlySpan<byte> subkey, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertextWithTag )
  {
    var       plain = new byte[ciphertextWithTag.Length - 16];
    using var aes   = new AesGcm( subkey, 16 );
    aes.Decrypt( nonce,
                 ciphertextWithTag[..^16],
                 ciphertextWithTag[^16..],
                 plain );
    return plain;
  }

  public byte[] EncryptSeparateHeader( ReadOnlySpan<byte> header )
  {
    using var aes = Aes.Create();
    aes.Key     = _psk;
    aes.Mode    = CipherMode.ECB;
    aes.Padding = PaddingMode.None;
    using var enc = aes.CreateEncryptor();
    return enc.TransformFinalBlock( header.ToArray(), 0, header.Length );
  }

  public byte[] DecryptSeparateHeader( ReadOnlySpan<byte> encryptedHeader )
  {
    using var aes = Aes.Create();
    aes.Key     = _psk;
    aes.Mode    = CipherMode.ECB;
    aes.Padding = PaddingMode.None;
    using var dec = aes.CreateDecryptor();
    return dec.TransformFinalBlock( encryptedHeader.ToArray(), 0, encryptedHeader.Length );
  }
}