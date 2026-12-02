namespace NetProxy;

public class ProxyException : Exception
{
  public ProxyException( string message ) : base( message ) { }
  public ProxyException( string message, Exception innerException ) : base( message, innerException ) { }

  public ProxyException( ProxyProtocol protocol, string message ) : base( message ) => Protocol = protocol;

  public ProxyException( ProxyProtocol protocol, string message, Exception innerException ) :
    base( message, innerException ) =>
    Protocol = protocol;

  public ProxyProtocol? Protocol { get; }
}