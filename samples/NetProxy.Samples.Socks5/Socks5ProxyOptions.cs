namespace NetProxy.Samples.Socks5;

public sealed class Socks5ProxyOptions
{
  public const string SectionName = "Proxy";

  public string  Host      { get; init; } = "127.0.0.1";
  public int?    Port      { get; init; }
  public string? Username  { get; init; }
  public string? Password  { get; init; }
  public string  TargetUrl { get; init; } = "https://httpbin.org/ip";
}