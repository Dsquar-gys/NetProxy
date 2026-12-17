namespace NetProxy.Trojan;

/// <summary>Errors from the Trojan proxy.</summary>
public sealed class TrojanException : ProxyException
{
  public TrojanException( string message ) : base( ProxyProtocol.Trojan, message ) { }

  public TrojanException( string message, Exception innerException ) : base( ProxyProtocol.Trojan,
                                                                             message,
                                                                             innerException ) { }
}
