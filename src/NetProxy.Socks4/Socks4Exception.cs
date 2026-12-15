namespace NetProxy.Socks4;

/// <summary>Errors from the SOCKS4 proxy.</summary>
public sealed class Socks4Exception : ProxyException
{
  public Socks4Exception( string message ) : base( ProxyProtocol.Socks4, message ) { }

  public Socks4Exception( string message, Exception innerException ) : base( ProxyProtocol.Socks4,
                                                                             message,
                                                                             innerException ) { }
}
