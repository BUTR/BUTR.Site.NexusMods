using System.Net;
using System.Net.Sockets;

namespace BUTR.Site.NexusMods.Application.Eventing;

/// <summary>
/// Webhook targets must be ordinary public unicast addresses. IPv6 forms that embed an IPv4 address are unwrapped and
/// judged by the IPv4 they reach.
/// </summary>
public static class PrivateNetworkGuard
{
    public static bool IsBlocked(IPAddress address)
    {
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return IsBlockedV4(address.GetAddressBytes());
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return true;

        var b = address.GetAddressBytes();
        if (EmbeddedV4(b) is { } v4)
            return IsBlockedV4(v4);

        return b[0] == 0xFF                                                     // ff00::/8 multicast
               || (b[0] & 0xFE) == 0xFC                                         // fc00::/7 unique local
               || (b[0] == 0xFE && (b[1] & 0x80) == 0x80)                       // fe80::/10 link-local, fec0::/10 site-local
               || (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && b[3] == 0x00) // 2001::/32 Teredo (obfuscated IPv4)
               || (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8) // 2001:db8::/32 documentation
               || (b[0] == 0x01 && b[1] == 0x00 && IsZero(b, 2, 8))              // 100::/64 discard
               || (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B && b[4] == 0x00 && b[5] == 0x01); // 64:ff9b:1::/48 local NAT64
    }

    private static byte[]? EmbeddedV4(byte[] b)
    {
        // ::/96 IPv4-compatible (also :: and ::1), ::ffff:0:0/96 IPv4-mapped
        if (IsZero(b, 0, 10) && ((b[10] == 0x00 && b[11] == 0x00) || (b[10] == 0xFF && b[11] == 0xFF)))
            return b[12..16];
        // ::ffff:0:0:0/96 IPv4-translated
        if (IsZero(b, 0, 8) && b[8] == 0xFF && b[9] == 0xFF && b[10] == 0x00 && b[11] == 0x00)
            return b[12..16];
        // 64:ff9b::/96 NAT64
        if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B && IsZero(b, 4, 12))
            return b[12..16];
        // 2002::/16 6to4
        if (b[0] == 0x20 && b[1] == 0x02)
            return b[2..6];
        return null;
    }

    private static bool IsBlockedV4(byte[] b) =>
        b[0] is 0 or 10 or 127                                // 0.0.0.0/8 "this network", 10/8, loopback
        || b[0] >= 224                                        // 224/4 multicast, 240/4 reserved, 255.255.255.255 broadcast
        || (b[0] == 100 && (b[1] & 0xC0) == 64)               // 100.64.0.0/10 CGNAT
        || (b[0] == 169 && b[1] == 254)                       // link-local, incl. 169.254.169.254
        || (b[0] == 172 && (b[1] & 0xF0) == 16)               // 172.16.0.0/12
        || (b[0] == 192 && b[1] == 0 && b[2] is 0 or 2)       // 192.0.0.0/24 IETF, 192.0.2.0/24 documentation
        || (b[0] == 192 && b[1] == 88 && b[2] == 99)          // 192.88.99.0/24 6to4 relay
        || (b[0] == 192 && b[1] == 168)                       // 192.168.0.0/16
        || (b[0] == 198 && (b[1] & 0xFE) == 18)               // 198.18.0.0/15 benchmarking
        || (b[0] == 198 && b[1] == 51 && b[2] == 100)         // 198.51.100.0/24 documentation
        || (b[0] == 203 && b[1] == 0 && b[2] == 113);         // 203.0.113.0/24 documentation

    private static bool IsZero(byte[] b, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (b[i] != 0)
                return false;
        }
        return true;
    }
}
