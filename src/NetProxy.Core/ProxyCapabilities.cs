namespace NetProxy;

[Flags]
public enum ProxyCapabilities
{
  None       = 0,
  Tcp        = 1 << 0, // ConnectTcpAsync
  Udp        = 1 << 1, // OpenUdpSessionAsync
  Bind       = 1 << 2, // reverse listener (SOCKS5 BIND) — reserved
  TlsToProxy = 1 << 3, // TLS handshake to the proxy itself (HTTPS proxy)
}