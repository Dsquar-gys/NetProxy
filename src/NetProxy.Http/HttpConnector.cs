using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetProxy.Http;

/// <summary>
///   HTTP CONNECT tunnel connector. Supports Basic proxy authentication.
/// </summary>
public sealed class HttpConnector
{
  private readonly NetworkCredential? _credentials;
  private readonly string             _proxyHost;
  private readonly int                _proxyPort;

  public HttpConnector( string host, int port, NetworkCredential? credentials )
  {
    if ( string.IsNullOrWhiteSpace( host ) )
      throw new ArgumentException( "Proxy host cannot be empty.", nameof( host ) );
    if ( port is < 1 or > ushort.MaxValue )
      throw new ArgumentOutOfRangeException( nameof( port ) );

    _proxyHost   = host;
    _proxyPort   = port;
    _credentials = credentials;
  }

  public async ValueTask<TcpClient> ConnectAsync( DnsEndPoint destination, CancellationToken ct )
  {
    var tcp = new TcpClient { NoDelay = true };
    try
    {
      await tcp.ConnectAsync( _proxyHost, _proxyPort, ct ).ConfigureAwait( false );
      var stream = tcp.GetStream();

      await SendConnectAsync( stream, destination, ct ).ConfigureAwait( false );
      await ReadConnectResponseAsync( stream, ct ).ConfigureAwait( false );

      return tcp;
    }
    catch
    {
      tcp.Dispose();
      throw;
    }
  }

  private async Task SendConnectAsync( NetworkStream stream, DnsEndPoint destination, CancellationToken ct )
  {
    var host = destination.Host;
    if ( IPAddress.TryParse( host, out var ip ) && ip.AddressFamily == AddressFamily.InterNetworkV6 )
      host = $"[{host}]";

    var sb = new StringBuilder( 256 );
    sb.Append( "CONNECT " ).Append( host ).Append( ':' ).Append( destination.Port ).Append( " HTTP/1.1\r\n" );
    sb.Append( "Host: " ).Append( host ).Append( ':' ).Append( destination.Port ).Append( "\r\n" );

    if ( _credentials is not null )
    {
      var raw  = $"{_credentials.UserName}:{_credentials.Password}";
      var auth = Convert.ToBase64String( Encoding.ASCII.GetBytes( raw ) );
      sb.Append( "Proxy-Authorization: Basic " ).Append( auth ).Append( "\r\n" );
    }

    sb.Append( "\r\n" );
    var bytes = Encoding.ASCII.GetBytes( sb.ToString() );
    await stream.WriteAsync( bytes.AsMemory(), ct ).ConfigureAwait( false );
  }

  private static async Task ReadConnectResponseAsync( NetworkStream stream, CancellationToken ct )
  {
    var statusLine = await ReadLineAsync( stream, ct ).ConfigureAwait( false );
    var parts      = statusLine.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
    if ( parts.Length < 2 || !int.TryParse( parts[1], out var code ) )
      throw new HttpProxyException( $"Invalid HTTP proxy response: '{statusLine}'." );

    while ( true )
    {
      var line = await ReadLineAsync( stream, ct ).ConfigureAwait( false );
      if ( line.Length == 0 ) break;
    }

    if ( code != 200 )
      throw new HttpProxyException( $"HTTP proxy CONNECT failed with status {code}: '{statusLine}'." );
  }

  private static async Task<string> ReadLineAsync( NetworkStream stream, CancellationToken ct )
  {
    var buf = new List<byte>( 128 );
    var one = new byte[1];
    while ( true )
    {
      var n = await stream.ReadAsync( one.AsMemory(), ct ).ConfigureAwait( false );
      if ( n == 0 ) throw new HttpProxyException( "Connection closed by proxy." );
      if ( one[0] == (byte)'\n' )
      {
        if ( buf.Count > 0 && buf[^1] == (byte)'\r' ) buf.RemoveAt( buf.Count - 1 );
        return Encoding.ASCII.GetString( buf.ToArray() );
      }

      buf.Add( one[0] );
      if ( buf.Count > 8192 ) throw new HttpProxyException( "Response line too long." );
    }
  }
}