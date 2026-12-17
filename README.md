# NetProxy

A universal .NET library for connecting through proxy servers — **HTTP CONNECT**, **SOCKS4/4a**, **SOCKS5**, **Shadowsocks 2022**, and **Trojan-GFW** — behind one symmetric API for TCP and UDP.

## Features

- **One API for TCP and UDP**, symmetric across protocols.
- **Extensible without reflection** — a new protocol is just a package exposing an `IProxyClientRegistration`; the core never changes.
- **Multi-targets** `net10.0` and `net11.0`.
- **Trim-friendly core** — protocol discovery is a plain dictionary, no scanning and no `Activator`.
- **First-class `TcpClient`** for plain proxies (hand it to WTelegramClient, Npgsql, or any `TcpClient`-based API) and a **`Stream`** for encrypted ones.
- **Streaming UDP** — a `Channel`-backed `IProxyUdpTunnel` for single-peer flows, plus a generic `UdpTunnel<T>` for strongly-typed messages.

## Supported protocols

| Protocol            | Package                 | TCP | UDP | Authentication          |
|---------------------|-------------------------|:---:|:---:|-------------------------|
| HTTP CONNECT        | `NetProxy.Http`         | ✅ | —   | Basic (user / password) |
| SOCKS4 / SOCKS4a    | `NetProxy.Socks4`       | ✅ | —   | user id (ident)         |
| SOCKS5              | `NetProxy.Socks5`       | ✅ | ✅ | user / password (RFC 1929) |
| Shadowsocks 2022    | `NetProxy.Shadowsocks`  | ✅ | ✅ | base64 PSK              |
| Trojan-GFW          | `NetProxy.Trojan`       | ✅ | —   | password                |

The meta-package `NetProxy` references all of them.

## Installation

```bash
dotnet add package NetProxy.All            # everything
# or pick a single protocol
dotnet add package NetProxy.Socks5
dotnet add package NetProxy.Shadowsocks
```

## Quick start

### Fetch through a proxy with `HttpClient`

```csharp
using NetProxy.All;
using NetProxy.Socks5;

var config = new ProxyConfiguration
{
    Protocol    = ProxyProtocol.Socks5,
    Host        = "127.0.0.1",
    Port        = 1080,
    Credentials = new NetworkCredential("user", "pass")
};

var client = new Socks5ProxyClient(config);
using var http = client.CreateHttpClient();

var ip = await http.GetStringAsync("https://httpbin.org/ip");
Console.WriteLine(ip);
```

### Open a raw TCP tunnel

Plain protocols expose a real `TcpClient` (`ITcpProxyClient`):

```csharp
var client = new Socks5ProxyClient(config);
using var tcp = await client.ConnectTcpAsync(new DnsEndPoint("example.com", 80));

// hand tcp to anything that takes a TcpClient, or use the stream directly:
var stream = tcp.GetStream();
```

Encrypted protocols return a `Stream` instead (`IStreamProxyClient`):

```csharp
var client = new Shadowsocks2022ProxyClient(shadowsocksConfig);
await using var stream = await client.ConnectStreamAsync(new DnsEndPoint("example.com", 80));
```

### Send and receive UDP datagrams

```csharp
var client = new Socks5ProxyClient(config);
await using var udp = await client.OpenUdpSessionAsync();

await udp.SendAsync(payload, new DnsEndPoint("8.8.8.8", 53));
var datagram = await udp.ReceiveAsync();

Console.WriteLine($"reply from {datagram.Source}: {datagram.Data.Length} bytes");
```

### UDP tunnel to a single target

For the common case of talking to one peer, bind the tunnel to a destination so you don't repeat the address on every call:

```csharp
var client = new Socks5ProxyClient(config);
await using var tunnel = await client.OpenUdpTunnelAsync(new DnsEndPoint("8.8.8.8", 53));

await tunnel.SendAsync(payload);                       // no destination parameter

await foreach (var datagram in tunnel.Incoming.ReadAllAsync())
    Console.WriteLine($"{datagram.Length} bytes");
```

`IProxyUdpTunnel` is backed by a `System.Threading.Channel`, so incoming datagrams are buffered by a background pump and streamed to you (`await foreach`), even while your code is busy.

### Strongly-typed messages

The wire is bytes, so a typed layer serializes on top. Provide an `IUdpMessageCodec<T>` and get `SendAsync(T)` / `ReadAllAsync()`:

```csharp
sealed class JsonCodec<T> : IUdpMessageCodec<T>
{
    public byte[] Encode(T m) => JsonSerializer.SerializeToUtf8Bytes(m);
    public T Decode(ReadOnlyMemory<byte> p) => JsonSerializer.Deserialize<T>(p.Span)!;
}

var tunnel = await client.OpenUdpTunnelAsync(target, new JsonCodec<Person>());

await tunnel.SendAsync(new Person("Alice", 30));

await foreach (var person in tunnel.ReadAllAsync())
    Console.WriteLine($"{person.Name} is {person.Age}");
```

`IUdpMessageCodec<T>` is the serializer boundary — any serializer (System.Text.Json, MessagePack, protobuf, a hand-rolled format) plugs in as a codec.

## Configuration

`ProxyConfiguration` is an immutable record:

| Member        | Type                                      | Description                                      |
|---------------|-------------------------------------------|--------------------------------------------------|
| `Protocol`    | `ProxyProtocol`                           | the protocol (`ProxyProtocol.Socks5`, …)         |
| `Host`        | `string`                                  | proxy server host                                |
| `Port`        | `int?`                                    | proxy port (defaults to the protocol's default)  |
| `Credentials` | `NetworkCredential?`                      | credentials, interpreted per protocol            |
| `Extensions`  | `IReadOnlyDictionary<string, object?>`    | protocol-specific settings                       |

Credentials are interpreted differently per protocol:

- **HTTP CONNECT** — `UserName` / `Password` (Basic).
- **SOCKS5** — `UserName` / `Password` (RFC 1929).
- **SOCKS4/4a** — `UserName` is the ident user id; there is no password.
- **Shadowsocks 2022** — `Password` is the base64 PSK; `Extensions["ss-method"]` selects the cipher (default `2022-blake3-aes-256-gcm`).
- **Trojan** — `Password` is the plain password.

Use `Extensions` for anything protocol-specific:

```csharp
new ProxyConfiguration
{
    Protocol    = ProxyProtocol.Shadowsocks2022,
    Host        = "my.server",
    Port        = 8388,
    Credentials = new NetworkCredential("psk", "<base64-psk>"),
    Extensions  = new Dictionary<string, object?> { ["ss-method"] = "2022-blake3-aes-256-gcm" }
};
```

## Dependency injection

Each protocol package ships an `AddXxx()` extension, and the core provides the factory:

```csharp
using Microsoft.Extensions.DependencyInjection;
using NetProxy.All;
using NetProxy.Abstractions;
using NetProxy.DependencyInjection;

var services = new ServiceCollection();
services.AddNetProxy();          // HTTP + SOCKS4 + SOCKS5 + Shadowsocks 2022 + Trojan
// or register individually:
// services.AddSocks5Proxy();

var provider = services.BuildServiceProvider();
var factory  = provider.GetRequiredService<IProxyClientFactory>();

var config = new ProxyConfiguration { Protocol = ProxyProtocol.Socks5, Host = "…", Port = 1080 };
var client = (IStreamProxyClient)factory.CreateClient(config);
using var http = client.CreateHttpClient();
```

The factory (`IProxyClientFactory`) exposes `CreateClient`, `IsProtocolSupported`, `GetCapabilities`, and `GetSupportedProtocols`.

## Architecture

The core defines a small, capability-based interface hierarchy:

```
IProxyClient                  Configuration, Capabilities
├── IStreamProxyClient        ConnectStreamAsync  → Stream
│   │                         CreateHttpClient    → HttpClient
│   └── ITcpProxyClient       ConnectTcpAsync     → TcpClient    (plain protocols)
└── IUdpProxyClient           OpenUdpSessionAsync → IProxyUdpSession
```

- **`IStreamProxyClient`** — any protocol that can produce a stream tunnel (every TCP protocol); this is what can build an `HttpClient`.
- **`ITcpProxyClient`** — plain protocols that can also hand out a raw `TcpClient` (HTTP, SOCKS4, SOCKS5).
- **`IUdpProxyClient`** — protocols with UDP support (SOCKS5, Shadowsocks 2022).

Two convenience layers sit on top of the UDP session:

- **`IProxyUdpTunnel`** — a UDP session bound to a single target: `SendAsync(data)` (no address) plus a `ChannelReader<byte[]>` of incoming payloads.
- **`UdpTunnel<T>`** + **`IUdpMessageCodec<T>`** — a strongly-typed wrapper that encodes/decodes `T` ↔ `byte[]`, giving `SendAsync(T)` and `await foreach (T msg in …)`.

## Adding a protocol

A protocol is a package that registers itself with the factory — no reflection, no changes to the core:

```csharp
public sealed class MyProtocolRegistration : IProxyClientRegistration
{
    public ProxyProtocol     Protocol     => new("my-proto", 1234);
    public ProxyCapabilities Capabilities => ProxyCapabilities.Tcp;

    public IProxyClient Create(IServiceProvider sp, ProxyConfiguration config) =>
        new MyProtocolClient(config);
}

// the package's DI extension:
public static IServiceCollection AddMyProtocol(this IServiceCollection services) =>
    services.AddProxyProtocol<MyProtocolRegistration>();
```

See `NetProxy.Http`, `NetProxy.Socks4`, `NetProxy.Socks5`, `NetProxy.Shadowsocks`, and `NetProxy.Trojan` for complete implementations.

## Samples

Runnable console samples, each driven by `appsettings.json` (and optionally env vars or command line):

- [`samples/NetProxy.Samples.Http`](samples/NetProxy.Samples.Http)
- [`samples/NetProxy.Samples.Socks5`](samples/NetProxy.Samples.Socks5)
- [`samples/NetProxy.Samples.Shadowsocks`](samples/NetProxy.Samples.Shadowsocks)

## License

[MIT](LICENSE) — Copyright (c) 2026 Dsquar-gys.
