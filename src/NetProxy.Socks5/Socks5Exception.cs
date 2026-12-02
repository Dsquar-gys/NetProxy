namespace NetProxy.Socks5;

/// <summary>Errors from the SOCKS5 proxy.</summary>
public sealed class Socks5Exception : ProxyException
{
  public Socks5Exception( string message ) : base( ProxyProtocol.Socks5, message ) { }

  public Socks5Exception( string message, Exception innerException ) : base( ProxyProtocol.Socks5,
                                                                             message,
                                                                             innerException ) { }
}