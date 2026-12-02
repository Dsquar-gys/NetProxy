namespace NetProxy.Http;

/// <summary>Errors from the HTTP CONNECT proxy.</summary>
public sealed class HttpProxyException : ProxyException
{
  public HttpProxyException( string message ) : base( ProxyProtocol.Http, message ) { }

  public HttpProxyException( string message, Exception innerException ) : base( ProxyProtocol.Http,
                                                                                 message,
                                                                                 innerException ) { }
}