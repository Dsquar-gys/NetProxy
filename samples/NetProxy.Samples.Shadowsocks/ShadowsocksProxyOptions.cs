namespace NetProxy.Samples.Shadowsocks;

public sealed class ShadowsocksProxyOptions
{
  public const string SectionName = "Proxy";

  public string Host      { get; init; } = "127.0.0.1";
  public int?   Port      { get; init; }
  public string Method    { get; init; } = "2022-blake3-aes-256-gcm";
  public string Psk       { get; init; } = "";
  public string TargetUrl { get; init; } = "https://httpbin.org/ip";
}