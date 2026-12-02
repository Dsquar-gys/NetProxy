using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetProxy.Socks5;

internal static class Socks5Handshake
{
  internal const byte Version = 0x05;

  /// <summary>
  ///   Performs method negotiation and, if the server selects it, username/password
  ///   authentication. On return, the stream is positioned to receive the next
  ///   SOCKS5 command (CONNECT / UDP ASSOCIATE).
  /// </summary>
  internal static async Task NegotiateAndAuthenticateAsync( NetworkStream      stream,
                                                            NetworkCredential? credentials,
                                                            CancellationToken  ct )
  {
    var hasCredentials = credentials is { UserName.Length: > 0 };

    var methods = hasCredentials
                    ? new[] { (byte)AuthMethod.NoAuthentication, (byte)AuthMethod.UsernamePassword }
                    : new[] { (byte)AuthMethod.NoAuthentication };

    var request = new byte[2 + methods.Length];
    request[0] = Version;
    request[1] = (byte)methods.Length;
    methods.CopyTo( request, 2 );

    await stream.WriteAsync( request.AsMemory(), ct ).ConfigureAwait( false );

    var response = new byte[2];
    await stream.ReadExactlyAsync( response.AsMemory(), ct ).ConfigureAwait( false );

    if ( response[0] != Version )
      throw new Socks5Exception( $"Invalid SOCKS5 version in server response: {response[0]:X2}." );

    switch ( (AuthMethod)response[1] )
    {
      case AuthMethod.NoAuthentication:
        return;

      case AuthMethod.UsernamePassword when hasCredentials:
        await AuthenticateAsync( stream, credentials!, ct ).ConfigureAwait( false );
        return;

      case AuthMethod.UsernamePassword:
        throw new Socks5Exception( "SOCKS5 server requires authentication, but no credentials were provided." );

      case AuthMethod.NoAcceptable:
        throw new Socks5Exception( "SOCKS5 server does not accept any supported authentication method." );

      default:
        throw new Socks5Exception( $"SOCKS5 server selected unsupported authentication method: 0x{response[1]:X2}." );
    }
  }

  private static async Task AuthenticateAsync( NetworkStream     stream,
                                               NetworkCredential credentials,
                                               CancellationToken ct )
  {
    var username = Encoding.UTF8.GetBytes( credentials.UserName );
    var password = Encoding.UTF8.GetBytes( credentials.Password );

    if ( username.Length is 0 or > 255 )
      throw new Socks5Exception( "SOCKS5 username must be 1..255 bytes." );
    if ( password.Length > 255 )
      throw new Socks5Exception( "SOCKS5 password cannot exceed 255 bytes." );

    var request = new byte[3 + username.Length + password.Length];
    var offset  = 0;
    request[offset++] = 0x01;
    request[offset++] = (byte)username.Length;
    username.CopyTo( request, offset );
    offset            += username.Length;
    request[offset++] =  (byte)password.Length;
    password.CopyTo( request, offset );

    await stream.WriteAsync( request.AsMemory(), ct ).ConfigureAwait( false );

    var response = new byte[2];
    await stream.ReadExactlyAsync( response.AsMemory(), ct ).ConfigureAwait( false );

    if ( response[0] != 0x01 )
      throw new Socks5Exception( $"Invalid SOCKS5 authentication version: {response[0]:X2}." );
    if ( response[1] != 0x00 )
      throw new Socks5Exception( "SOCKS5 username/password authentication failed." );
  }

  private enum AuthMethod : byte
  {
    NoAuthentication = 0x00,
    UsernamePassword = 0x02,
    NoAcceptable     = 0xFF
  }
}