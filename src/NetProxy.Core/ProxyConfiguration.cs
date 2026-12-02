using System.Net;

namespace NetProxy;

public sealed record ProxyConfiguration
{
  private static readonly IReadOnlyDictionary<string, object?> EmptyExtensions
    = new Dictionary<string, object?>();

  public required ProxyProtocol      Protocol    { get; init; }
  public required string             Host        { get; init; }
  public          int?               Port        { get; init; }
  public          NetworkCredential? Credentials { get; init; }

  public IReadOnlyDictionary<string, object?> Extensions { get; init; }
    = EmptyExtensions;

  public int EffectivePort => Port ?? Protocol.GetEffectivePort();

  public T? GetExtension<T>( string key ) where T : class => Extensions.TryGetValue( key, out var v ) ? v as T : null;

  public ProxyConfiguration WithExtension( string key, object? value )
  {
    var dict = new Dictionary<string, object?>( Extensions ) { [key] = value };
    return this with { Extensions = dict };
  }

  public string BuildServerString( bool maskCredentials = true )
  {
    string? userInfo = null;
    if ( Credentials != null )
      userInfo = maskCredentials
                   ? $"{Credentials.UserName}:***@"
                   : $"{Credentials.UserName}:{Credentials.Password}@";
    return $"{Protocol}://{userInfo}{Host}:{EffectivePort}";
  }

  public void Validate()
  {
    if ( string.IsNullOrWhiteSpace( Host ) )
      throw new InvalidOperationException( "Proxy host cannot be empty." );

    if ( Port is < 1 or > ushort.MaxValue )
      throw new InvalidOperationException( $"Proxy port must be in range 1..65535, got {Port}." );

    if ( Credentials != null && string.IsNullOrWhiteSpace( Credentials.UserName ) )
      throw new InvalidOperationException( "Username is required when credentials are provided." );
  }
}