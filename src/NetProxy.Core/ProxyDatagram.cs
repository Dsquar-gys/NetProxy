using System.Net;

namespace NetProxy;

/// <summary>
///   A single UDP datagram received from a destination through the proxy.
/// </summary>
public readonly record struct ProxyDatagram( byte[] Data, DnsEndPoint Source );