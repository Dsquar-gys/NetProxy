namespace NetProxy;

public sealed record ProxyHttpClientOptions
{
  /// <summary>TCP connect timeout for a single tunnel.</summary>
  public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds( 30 );

  /// <summary>How long a pooled tunnel lives before being recycled.</summary>
  public TimeSpan PooledConnectionLifetime { get; init; } = TimeSpan.FromMinutes( 2 );

  /// <summary>How long an idle tunnel is kept before being dropped.</summary>
  public TimeSpan PooledConnectionIdleTimeout { get; init; } = TimeSpan.FromMinutes( 1 );

  /// <summary>Optional hook to further configure the <see cref="SocketsHttpHandler" />.</summary>
  public Action<SocketsHttpHandler>? ConfigureHandler { get; init; }
}