namespace NetProxy;

public readonly record struct ProxyProtocol( string Name, int? DefaultPort = null )
{
  public static readonly ProxyProtocol Http   = new( "http", 80 );
  public static readonly ProxyProtocol Socks4 = new( "socks4", 1080 );
  public static readonly ProxyProtocol Socks5 = new( "socks5", 1080 );
  public static readonly ProxyProtocol Shadowsocks2022 = new( "shadowsocks-2022", 8388 );
  public static readonly ProxyProtocol Trojan = new( "trojan", 443 );

  public override string ToString() => Name;

  public int GetEffectivePort() =>
    DefaultPort ??
    throw new
      InvalidOperationException( $"Protocol '{Name}' has no default port. Specify an explicit port in ProxyConfiguration." );
}