namespace NetProxy.Shadowsocks;

/// <summary>Errors from the Shadowsocks 2022 proxy.</summary>
public sealed class ShadowsocksException : ProxyException
{
  public ShadowsocksException( string message ) : base( ProxyProtocol.Shadowsocks2022, message ) { }

  public ShadowsocksException( string message, Exception innerException ) :
    base( ProxyProtocol.Shadowsocks2022, message, innerException ) { }
}
