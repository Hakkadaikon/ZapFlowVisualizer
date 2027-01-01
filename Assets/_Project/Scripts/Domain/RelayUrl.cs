using System;
using System.Net;
using System.Net.Sockets;

namespace ZapFlow.Domain;

/// <summary>つないでよいリレーの URL。イベントに書かれた URL は他人が自由に書けるので、必ずここを通す。</summary>
public static class RelayUrl
{
    /// <summary>wss だけを受け付ける。直接書かれたローカルやプライベートのアドレスは断る。名前の解決先までは調べられない。</summary>
    public static bool TryParse(string? text, out Uri? url)
    {
        url = null;
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var parsed)) return false;
        if (parsed.Scheme != "wss" || parsed.UserInfo.Length > 0 || IsLocal(parsed)) return false;
        url = parsed;
        return true;
    }

    /// <summary>直接書かれたローカルやプライベートのアドレスか。</summary>
    internal static bool IsLocal(Uri url)
    {
        var host = url.DnsSafeHost.TrimEnd('.').ToLowerInvariant();
        if (IPAddress.TryParse(host, out var address)) return IsLocal(address);
        return !host.Contains('.') || host.EndsWith(".localhost") || host.EndsWith(".local") || host.EndsWith(".internal");
    }

    static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var b = address.GetAddressBytes();
        if (address.AddressFamily is AddressFamily.InterNetworkV6)
            return IPAddress.IsLoopback(address) || address.Equals(IPAddress.IPv6Any) || address.IsIPv6LinkLocal || address.IsIPv6Multicast || (b[0] & 0xFE) == 0xFC;
        return b[0] is 0 or 10 or 127 or >= 224
            || (b[0] == 100 && b[1] is >= 64 and < 128)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 172 && b[1] is >= 16 and < 32)
            || (b[0] == 192 && b[1] == 168);
    }
}
